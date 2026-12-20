using FarmBeware.Core.Runtime;
using FeaturesCamera;
using FeaturesCommon;
using FeaturesStoryline.Core;
using FeaturesTime.Atmosphere;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;

namespace FeaturesStoryline.Cutscenes
{
    public enum TruckArrivalPhase : byte
    {
        Inactive = 0,
        CrossfadeOut = 1,
        DrivingIn = 2,
        ParkedBeat7 = 3,
        SilenceHold = 4,
        Completed = 5
    }

    /// <summary>
    /// Thin kinematic adapter orchestrating the animated in-world truck arrival after Beat 6:
    /// short FadeManager crossfade from the treadmill stage to the real MainScene approach road
    /// at (-2.00, 0.04, 53.50), ease-out braking to (20.40, 0.04, 53.50), proportional wheel roll,
    /// camera tracking toward MainEntranceGate, Beat 7 presentation, and clean idempotent teardown.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OpeningTruckArrivalSequence : MonoBehaviour
    {
        public const float CrossfadeOutDuration = 0.45f;
        public const float CrossfadeInDuration = 0.45f;
        public const float DriveInDuration = 3.80f;
        public const float WheelRadiusMeters = 0.36f;

        public static readonly Vector3 DefaultRoadStartPosition = new Vector3(-2.00f, 0.04f, 53.50f);
        public static readonly Vector3 DefaultGateStopPosition = new Vector3(20.40f, 0.04f, 53.50f);
        public static readonly Vector3 DefaultRoadRotationEuler = new Vector3(0f, 90f, 0f);

        private static readonly Vector3 CamStartPos = new Vector3(4.0f, 3.8f, 62.5f);
        private static readonly Vector3 CamMidPos = new Vector3(12.0f, 3.5f, 61.2f);
        private static readonly Vector3 CamStopPos = new Vector3(16.5f, 2.8f, 59.5f);
        private static readonly Vector3 CamBeat7HoldPos = new Vector3(18.2f, 2.2f, 57.5f);
        private static readonly Vector3 GateDriverFocusPoint = new Vector3(20.4f, 1.1f, 54.0f);

        private NightDriveTreadmillStage _treadmillStage;
        private OpeningVignetteOverlayUI _overlay;
        private Canvas _targetCanvas;
        private GameObject _playerObj;

        private Vector3 _startPos = DefaultRoadStartPosition;
        private Vector3 _stopPos = DefaultGateStopPosition;
        private Vector3 _roadRotEuler = DefaultRoadRotationEuler;
        private Quaternion _roadRot = Quaternion.Euler(DefaultRoadRotationEuler);

        private float _fadeElapsed;
        private float _driveElapsed;
        private float _wheelSpinAngle;
        private float _rigTime;
        private bool _inWorldRigInitialized;

        private GameObject _truckObj;
        private IVehicleActor _truckVehicle;
        private Behaviour _truckVehicleBehaviour;
        private bool _prevVehicleBehaviourEnabled;
        private bool _hasVehicleBehaviourSnapshot;
        private Rigidbody _truckRb;
        private NavMeshObstacle _truckNavObstacle;
        private bool _hasTruckPhysicsSnapshot;
        private bool _prevTruckKinematic;
        private bool _prevTruckUseGravity;
        private RigidbodyInterpolation _prevTruckInterpolation;
        private bool _prevTruckNavEnabled;
        private bool _prevTruckNavCarving;

        private Transform _visualBodyRoot;
        private Vector3 _bodyBaseLocalPos;
        private Quaternion _bodyBaseLocalRot;
        private bool _hasBodyBase;
        private readonly Transform[] _wheels = new Transform[4];
        private readonly Quaternion[] _wheelBaseRots = new Quaternion[4];

        private readonly Light[] _spotlights = new Light[4];
        private readonly float[] _spotBaseIntensities = new float[4];
        private readonly float[] _spotBaseRanges = new float[4];
        private readonly float[] _spotBaseAngles = new float[4];
        private readonly Quaternion[] _spotBaseLocalRots = new Quaternion[4];
        private int _spotlightCount;

        private Behaviour _isoCamBehaviour;
        private bool _prevIsoCamEnabled;
        private bool _hasIsoCamSnapshot;

        private CinemachineBrain _cinemachineBrain;
        private bool _hasBrainSnapshot;
        private bool _prevBrainEnabled;

        private bool _hasAtmosphereSnapshot;
        private UnityEngine.Rendering.AmbientMode _prevAmbientMode;
        private Color _prevAmbientSky;
        private Color _prevAmbientEquator;
        private Color _prevAmbientGround;
        private Color _prevAmbientLight;
        private bool _prevFog;
        private FogMode _prevFogMode;
        private Color _prevFogColor;
        private float _prevFogStart;
        private float _prevFogEnd;
        private float _prevFogDensity;
        private Light _directionalLight;
        private Color _prevDirColor;
        private float _prevDirIntensity;
        private Quaternion _prevDirRotation;
        private bool _prevDirEnabled;
        private Camera _camSnapshotTarget;
        private Color _prevCamBgColor;
        private bool _hasCamBgSnapshot;
        private DayNightLightingController _dayNightLighting;
        private Features.Time.Atmosphere.LightingAndAtmosphereDirector _atmosphereDirector;

        public TruckArrivalPhase Phase { get; private set; } = TruckArrivalPhase.Inactive;
        public bool IsActive => Phase != TruckArrivalPhase.Inactive && Phase != TruckArrivalPhase.Completed;
        public bool IsHoldingBeat7 => Phase == TruckArrivalPhase.CrossfadeOut || Phase == TruckArrivalPhase.DrivingIn;
        public float CurrentSpeedMps { get; private set; }
        public float DriveNormalizedTime { get; private set; }

        public static float EvaluateEaseOutProgress(float normalizedTime)
        {
            float u = Mathf.Clamp01(normalizedTime);
            float inv = 1f - u;
            return 1f - (inv * inv * inv);
        }

        public static float EvaluateSpeedMetersPerSecond(float normalizedTime, float totalDistanceMeters, float durationSeconds)
        {
            if (totalDistanceMeters <= 0f || durationSeconds <= 0.0001f) return 0f;
            float u = Mathf.Clamp01(normalizedTime);
            float inv = 1f - u;
            return (3f * inv * inv * totalDistanceMeters) / durationSeconds;
        }

        public static Vector3 EvaluateTruckPosition(Vector3 startPos, Vector3 stopPos, float normalizedTime)
        {
            return Vector3.LerpUnclamped(startPos, stopPos, EvaluateEaseOutProgress(normalizedTime));
        }

        public static Vector3 EvaluateArrivalCameraPosition(float normalizedTime)
        {
            float u = Mathf.Clamp01(normalizedTime);
            if (u <= 0.55f)
            {
                float leg1 = Mathf.SmoothStep(0f, 1f, u / 0.55f);
                return Vector3.Lerp(CamStartPos, CamMidPos, leg1);
            }

            float leg2 = EvaluateEaseOutProgress((u - 0.55f) / 0.45f);
            return Vector3.Lerp(CamMidPos, CamStopPos, leg2);
        }

        public void BeginArrival(
            NightDriveTreadmillStage stage,
            OpeningVignetteOverlayUI overlay,
            Canvas targetCanvas,
            GameObject playerObj,
            Vector3 startPos,
            Vector3 stopPos,
            Vector3 roadRotEuler)
        {
            _treadmillStage = stage;
            _overlay = overlay;
            _targetCanvas = targetCanvas;
            _playerObj = playerObj;
            _startPos = startPos;
            _stopPos = stopPos;
            _roadRotEuler = roadRotEuler;
            _roadRot = Quaternion.Euler(roadRotEuler);

            _fadeElapsed = 0f;
            _driveElapsed = 0f;
            _wheelSpinAngle = 0f;
            _rigTime = 0f;
            _inWorldRigInitialized = false;
            CurrentSpeedMps = EvaluateSpeedMetersPerSecond(0f, Vector3.Distance(_startPos, _stopPos), DriveInDuration);
            DriveNormalizedTime = 0f;
            Phase = TruckArrivalPhase.CrossfadeOut;

            if (_overlay != null)
            {
                _overlay.Hide();
            }
        }

        public void TickArrival(float unscaledDt, NightDriveAudioController audioCtrl)
        {
            if (unscaledDt <= 0f || !IsActive) return;

            if (Phase == TruckArrivalPhase.CrossfadeOut)
            {
                TickCrossfadeOut(unscaledDt, audioCtrl);
                return;
            }

            if (Phase == TruckArrivalPhase.DrivingIn)
            {
                TickDrivingIn(unscaledDt, audioCtrl);
                return;
            }

            if (Phase == TruckArrivalPhase.ParkedBeat7 || Phase == TruckArrivalPhase.SilenceHold)
            {
                CurrentSpeedMps = 0f;
                Camera cam = CameraCacheUtility.Main;
                if (cam != null)
                {
                    CutsceneCameraAndHudGuard.StepCameraLookInterpolated(
                        cam.transform,
                        CamBeat7HoldPos,
                        GateDriverFocusPoint,
                        2.5f,
                        4.0f,
                        unscaledDt);
                }

                if (Phase == TruckArrivalPhase.ParkedBeat7 && audioCtrl != null)
                {
                    audioCtrl.TickAudio(6, NightDrivePhase.ArrivalDeceleration, 0.8f, false, false, unscaledDt);
                }
            }
        }

        public void EnterSilenceHold(OpeningVignetteOverlayUI overlay, NightDriveAudioController audioCtrl)
        {
            if (overlay != null) overlay.Hide();
            if (audioCtrl != null) audioCtrl.TriggerIgnitionOff();
            CurrentSpeedMps = 0f;
            Phase = TruckArrivalPhase.SilenceHold;
        }

        public void MarkCompleted()
        {
            Phase = TruckArrivalPhase.Completed;
        }

        public void TeardownArrival()
        {
            CurrentSpeedMps = 0f;
            DriveNormalizedTime = 0f;
            SetFadeAlpha(0f);

            RestoreInWorldRig();

            _treadmillStage = null;
            _overlay = null;
            _targetCanvas = null;
            _playerObj = null;
            _inWorldRigInitialized = false;
            Phase = TruckArrivalPhase.Inactive;
        }

        private void OnDisable()
        {
            if (IsActive || _inWorldRigInitialized)
            {
                TeardownArrival();
            }
        }

        private void TickCrossfadeOut(float unscaledDt, NightDriveAudioController audioCtrl)
        {
            _fadeElapsed += unscaledDt;
            float alpha = Mathf.Clamp01(_fadeElapsed / CrossfadeOutDuration);
            SetFadeAlpha(alpha);

            if (audioCtrl != null)
            {
                audioCtrl.TickAudio(6, NightDrivePhase.ArrivalDeceleration, OpeningNightDriveBeatModel.ArrivalMinRollSpeedMps, false, false, unscaledDt);
            }

            if (_fadeElapsed < CrossfadeOutDuration) return;

            SetFadeAlpha(1f);
            EnterInWorldRoadRig();
            _fadeElapsed = 0f;
            _driveElapsed = 0f;
            Phase = TruckArrivalPhase.DrivingIn;
        }

        private void TickDrivingIn(float unscaledDt, NightDriveAudioController audioCtrl)
        {
            if (_fadeElapsed < CrossfadeInDuration)
            {
                _fadeElapsed += unscaledDt;
                float fadeAlpha = 1f - Mathf.Clamp01(_fadeElapsed / CrossfadeInDuration);
                SetFadeAlpha(fadeAlpha);
                if (_fadeElapsed >= CrossfadeInDuration) SetFadeAlpha(0f);
            }

            _driveElapsed += unscaledDt;
            float u = Mathf.Clamp01(_driveElapsed / DriveInDuration);
            DriveNormalizedTime = u;

            float totalDist = Vector3.Distance(_startPos, _stopPos);
            CurrentSpeedMps = u >= 1f ? 0f : EvaluateSpeedMetersPerSecond(u, totalDist, DriveInDuration);

            Vector3 truckPos = EvaluateTruckPosition(_startPos, _stopPos, u);
            ApplyKinematicTruckPose(truckPos);

            _rigTime += unscaledDt;
            if (CurrentSpeedMps > 0.05f)
            {
                float deltaAngle = (CurrentSpeedMps / WheelRadiusMeters) * Mathf.Rad2Deg * unscaledDt;
                _wheelSpinAngle = (_wheelSpinAngle + deltaAngle) % 360f;
            }
            for (int i = 0; i < _wheels.Length; i++)
            {
                if (_wheels[i] != null)
                {
                    _wheels[i].localRotation = _wheelBaseRots[i] * Quaternion.Euler(_wheelSpinAngle, 0f, 0f);
                }
            }

            if (_hasBodyBase && _visualBodyRoot != null)
            {
                float motionRatio = 1f - u;
                float heave = Mathf.Sin(_rigTime * 11f) * 0.004f * motionRatio;
                float roll = Mathf.Sin(_rigTime * 5f) * 0.25f * motionRatio;
                _visualBodyRoot.localPosition = _bodyBaseLocalPos + new Vector3(0f, heave, 0f);
                _visualBodyRoot.localRotation = _bodyBaseLocalRot * Quaternion.Euler(0f, 0f, roll);
            }

            Camera cam = CameraCacheUtility.Main;
            if (cam != null)
            {
                if (cam.orthographic) cam.orthographic = false;
                Vector3 targetCamPos = EvaluateArrivalCameraPosition(u);
                Vector3 lookTarget = (_truckObj != null ? _truckObj.transform.position : truckPos) + Vector3.up * 1.1f;
                CutsceneCameraAndHudGuard.StepCameraLookInterpolated(cam.transform, targetCamPos, lookTarget, 4.5f, 6.5f, unscaledDt);
            }

            if (audioCtrl != null)
            {
                float audioSpeed = Mathf.Lerp(1.2f, OpeningNightDriveBeatModel.DefaultCruiseSpeedMps * 0.72f, 1f - u);
                audioCtrl.TickAudio(6, NightDrivePhase.ArrivalDeceleration, audioSpeed, false, false, unscaledDt);
            }

            if (u >= 1f)
            {
                SetFadeAlpha(0f);
                CurrentSpeedMps = 0f;
                ApplyKinematicTruckPose(_stopPos);
                if (_hasBodyBase && _visualBodyRoot != null)
                {
                    _visualBodyRoot.localPosition = _bodyBaseLocalPos;
                    _visualBodyRoot.localRotation = _bodyBaseLocalRot;
                }

                Phase = TruckArrivalPhase.ParkedBeat7;
                if (_overlay != null)
                {
                    _overlay.Show(_targetCanvas);
                    _overlay.SyncFromModel();
                }
            }
        }

        private void EnterInWorldRoadRig()
        {
            if (_treadmillStage != null && _treadmillStage.IsStageActive)
            {
                _treadmillStage.TeardownStage();
            }

            SnapshotAndApplyInWorldNightAtmosphere();
            PrepareCameraForArrival();
            PrepareTruckForArrival();
            _inWorldRigInitialized = true;
        }

        private void PrepareCameraForArrival()
        {
            Camera cam = CameraCacheUtility.Main;
            if (cam == null) return;

            if (cam.TryGetComponent(out IsometricCameraController isoCam))
            {
                _isoCamBehaviour = isoCam;
                _prevIsoCamEnabled = isoCam.enabled;
                _hasIsoCamSnapshot = true;
                isoCam.enabled = false;
            }

            if (cam.TryGetComponent(out _cinemachineBrain))
            {
                _prevBrainEnabled = _cinemachineBrain.enabled;
                _hasBrainSnapshot = true;
                _cinemachineBrain.enabled = false;
            }

            cam.orthographic = false;
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 240f;
            cam.transform.position = CamStartPos;
            cam.transform.rotation = Quaternion.LookRotation((_startPos + Vector3.up * 1.1f) - CamStartPos, Vector3.up);
        }

        private void PrepareTruckForArrival()
        {
            _truckObj = GameObject.Find("OldFarmPickup_Truck");
            _truckVehicle = null;
            _truckVehicleBehaviour = null;
            _hasVehicleBehaviourSnapshot = false;
            _truckRb = null;
            _truckNavObstacle = null;
            _hasTruckPhysicsSnapshot = false;
            _hasBodyBase = false;
            _spotlightCount = 0;

            if (_truckObj == null) return;

            _truckObj.TryGetComponent(out _truckVehicle);
            _truckObj.TryGetComponent(out _truckRb);
            _truckObj.TryGetComponent(out _truckNavObstacle);

            if (_truckRb != null)
            {
                _prevTruckKinematic = _truckRb.isKinematic;
                _prevTruckUseGravity = _truckRb.useGravity;
                _prevTruckInterpolation = _truckRb.interpolation;
                if (!_truckRb.isKinematic)
                {
                    _truckRb.linearVelocity = Vector3.zero;
                    _truckRb.angularVelocity = Vector3.zero;
                }
                _truckRb.isKinematic = true;
                _truckRb.useGravity = false;
                _truckRb.interpolation = RigidbodyInterpolation.None;
                _hasTruckPhysicsSnapshot = true;
            }

            if (_truckNavObstacle != null)
            {
                _prevTruckNavEnabled = _truckNavObstacle.enabled;
                _prevTruckNavCarving = _truckNavObstacle.carving;
                _truckNavObstacle.carving = false;
                _truckNavObstacle.enabled = false;
            }

            if (_truckVehicle != null)
            {
                _truckVehicle.Teleport(_startPos, _roadRot);
                if (_playerObj != null && !_truckVehicle.IsDriverOccupied)
                {
                    _truckVehicle.EnterVehicle(_playerObj);
                }
                _truckVehicle.SetHeadlights(true);
            }
            else
            {
                _truckObj.transform.SetPositionAndRotation(_startPos, _roadRot);
            }

            _truckVehicleBehaviour = _truckVehicle as Behaviour;
            if (_truckVehicleBehaviour != null)
            {
                _prevVehicleBehaviourEnabled = _truckVehicleBehaviour.enabled;
                _hasVehicleBehaviourSnapshot = true;
                _truckVehicleBehaviour.enabled = false;
            }

            AudioSource[] truckAudioSources = _truckObj.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < truckAudioSources.Length; i++)
            {
                if (truckAudioSources[i] != null && truckAudioSources[i].isPlaying)
                {
                    truckAudioSources[i].Stop();
                }
            }

            _visualBodyRoot = _truckObj.transform.Find("Cabin_And_Greenhouse");
            if (_visualBodyRoot == null) _visualBodyRoot = _truckObj.transform.Find("Chassis_And_Powertrain");
            if (_visualBodyRoot != null)
            {
                _bodyBaseLocalPos = _visualBodyRoot.localPosition;
                _bodyBaseLocalRot = _visualBodyRoot.localRotation;
                _hasBodyBase = true;
            }

            Transform wheelsGroup = _truckObj.transform.Find("Wheels_Group");
            if (wheelsGroup != null)
            {
                string[] wheelNames = { "Wheel_Front_Left", "Wheel_Front_Right", "Wheel_Rear_Left", "Wheel_Rear_Right" };
                for (int i = 0; i < wheelNames.Length; i++)
                {
                    Transform wheelNode = wheelsGroup.Find(wheelNames[i]);
                    Transform rollPivot = wheelNode != null ? wheelNode.Find("Roll_Pivot") : null;
                    Transform spinTarget = rollPivot != null ? rollPivot : wheelNode;
                    _wheels[i] = spinTarget;
                    if (spinTarget != null) _wheelBaseRots[i] = spinTarget.localRotation;
                }
            }

            Light[] truckLights = _truckObj.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < truckLights.Length && _spotlightCount < _spotlights.Length; i++)
            {
                Light l = truckLights[i];
                if (l != null && l.type == LightType.Spot)
                {
                    _spotlights[_spotlightCount] = l;
                    _spotBaseIntensities[_spotlightCount] = l.intensity;
                    _spotBaseRanges[_spotlightCount] = l.range;
                    _spotBaseAngles[_spotlightCount] = l.spotAngle;
                    _spotBaseLocalRots[_spotlightCount] = l.transform.localRotation;

                    Vector3 baseEuler = l.transform.localRotation.eulerAngles;
                    l.intensity = 28f;
                    l.range = 36f;
                    l.spotAngle = 58f;
                    l.transform.localRotation = Quaternion.Euler(8f, baseEuler.y, 0f);
                    _spotlightCount++;
                }
            }
        }

        private void ApplyKinematicTruckPose(Vector3 worldPos)
        {
            if (_truckObj == null) return;
            _truckObj.transform.SetPositionAndRotation(worldPos, _roadRot);
            if (_truckRb != null)
            {
                _truckRb.position = worldPos;
                _truckRb.rotation = _roadRot;
            }
        }

        private void RestoreInWorldRig()
        {
            for (int i = 0; i < _spotlightCount; i++)
            {
                if (_spotlights[i] != null)
                {
                    _spotlights[i].intensity = _spotBaseIntensities[i];
                    _spotlights[i].range = _spotBaseRanges[i];
                    _spotlights[i].spotAngle = _spotBaseAngles[i];
                    _spotlights[i].transform.localRotation = _spotBaseLocalRots[i];
                }
                _spotlights[i] = null;
            }
            _spotlightCount = 0;

            if (_hasBodyBase && _visualBodyRoot != null)
            {
                _visualBodyRoot.localPosition = _bodyBaseLocalPos;
                _visualBodyRoot.localRotation = _bodyBaseLocalRot;
            }
            _hasBodyBase = false;
            _visualBodyRoot = null;

            for (int i = 0; i < _wheels.Length; i++)
            {
                if (_wheels[i] != null)
                {
                    _wheels[i].localRotation = _wheelBaseRots[i];
                }
                _wheels[i] = null;
            }

            if (_hasVehicleBehaviourSnapshot && _truckVehicleBehaviour != null)
            {
                _truckVehicleBehaviour.enabled = _prevVehicleBehaviourEnabled;
            }
            _hasVehicleBehaviourSnapshot = false;
            _truckVehicleBehaviour = null;

            if (_hasTruckPhysicsSnapshot && _truckRb != null)
            {
                _truckRb.isKinematic = _prevTruckKinematic;
                _truckRb.useGravity = _prevTruckUseGravity;
                _truckRb.interpolation = _prevTruckInterpolation;
                if (!_truckRb.isKinematic)
                {
                    _truckRb.linearVelocity = Vector3.zero;
                    _truckRb.angularVelocity = Vector3.zero;
                }
            }
            _hasTruckPhysicsSnapshot = false;
            _truckRb = null;

            if (_truckNavObstacle != null)
            {
                _truckNavObstacle.enabled = _prevTruckNavEnabled;
                _truckNavObstacle.carving = _prevTruckNavCarving;
                _truckNavObstacle = null;
            }

            if (_hasBrainSnapshot && _cinemachineBrain != null)
            {
                _cinemachineBrain.enabled = _prevBrainEnabled;
            }
            _hasBrainSnapshot = false;
            _cinemachineBrain = null;

            if (_hasIsoCamSnapshot && _isoCamBehaviour != null)
            {
                _isoCamBehaviour.enabled = _prevIsoCamEnabled;
            }
            _hasIsoCamSnapshot = false;
            _isoCamBehaviour = null;

            RestoreInWorldNightAtmosphere();
        }

        private void SnapshotAndApplyInWorldNightAtmosphere()
        {
            if (!_hasAtmosphereSnapshot)
            {
                _prevAmbientMode = RenderSettings.ambientMode;
                _prevAmbientSky = RenderSettings.ambientSkyColor;
                _prevAmbientEquator = RenderSettings.ambientEquatorColor;
                _prevAmbientGround = RenderSettings.ambientGroundColor;
                _prevAmbientLight = RenderSettings.ambientLight;
                _prevFog = RenderSettings.fog;
                _prevFogMode = RenderSettings.fogMode;
                _prevFogColor = RenderSettings.fogColor;
                _prevFogStart = RenderSettings.fogStartDistance;
                _prevFogEnd = RenderSettings.fogEndDistance;
                _prevFogDensity = RenderSettings.fogDensity;

                Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].type == LightType.Directional)
                    {
                        _directionalLight = lights[i];
                        _prevDirColor = _directionalLight.color;
                        _prevDirIntensity = _directionalLight.intensity;
                        _prevDirRotation = _directionalLight.transform.rotation;
                        _prevDirEnabled = _directionalLight.enabled;
                        break;
                    }
                }
                _hasAtmosphereSnapshot = true;
            }

            _dayNightLighting = FindFirstObjectByType<DayNightLightingController>(FindObjectsInactive.Exclude);
            if (_dayNightLighting != null) _dayNightLighting.SetCutsceneAtmosphereOverride(true);

            _atmosphereDirector = FindFirstObjectByType<Features.Time.Atmosphere.LightingAndAtmosphereDirector>(FindObjectsInactive.Exclude);
            if (_atmosphereDirector != null) _atmosphereDirector.SetCutsceneAtmosphereOverride(true);

            Camera cam = CameraCacheUtility.Main;
            if (cam != null)
            {
                _camSnapshotTarget = cam;
                _prevCamBgColor = cam.backgroundColor;
                _hasCamBgSnapshot = true;
                cam.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.14f, 0.22f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.06f, 0.08f, 0.13f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.04f, 0.06f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.03f, 0.05f, 0.09f, 1f);
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 75f;

            if (_directionalLight != null)
            {
                _directionalLight.color = new Color(0.45f, 0.62f, 0.94f, 1f);
                _directionalLight.intensity = 0.22f;
            }
        }

        private void RestoreInWorldNightAtmosphere()
        {
            if (!_hasAtmosphereSnapshot) return;

            RenderSettings.ambientMode = _prevAmbientMode;
            RenderSettings.ambientSkyColor = _prevAmbientSky;
            RenderSettings.ambientEquatorColor = _prevAmbientEquator;
            RenderSettings.ambientGroundColor = _prevAmbientGround;
            RenderSettings.ambientLight = _prevAmbientLight;
            RenderSettings.fog = _prevFog;
            RenderSettings.fogMode = _prevFogMode;
            RenderSettings.fogColor = _prevFogColor;
            RenderSettings.fogStartDistance = _prevFogStart;
            RenderSettings.fogEndDistance = _prevFogEnd;
            RenderSettings.fogDensity = _prevFogDensity;

            if (_directionalLight != null)
            {
                _directionalLight.color = _prevDirColor;
                _directionalLight.intensity = _prevDirIntensity;
                _directionalLight.transform.rotation = _prevDirRotation;
                _directionalLight.enabled = _prevDirEnabled;
                _directionalLight = null;
            }

            if (_hasCamBgSnapshot && _camSnapshotTarget != null)
            {
                _camSnapshotTarget.backgroundColor = _prevCamBgColor;
            }
            _hasCamBgSnapshot = false;
            _camSnapshotTarget = null;

            if (_dayNightLighting != null)
            {
                _dayNightLighting.SetCutsceneAtmosphereOverride(false);
                _dayNightLighting = null;
            }

            if (_atmosphereDirector != null)
            {
                _atmosphereDirector.SetCutsceneAtmosphereOverride(false);
                _atmosphereDirector = null;
            }

            _hasAtmosphereSnapshot = false;
        }

        private static void SetFadeAlpha(float alpha)
        {
            if (ServiceLocator.TryResolve<IFadeService>(out var fadeSvc) && fadeSvc is FadeManager fm && fm != null)
            {
                fm.SetFadeInstant(alpha);
            }
        }
    }
}
