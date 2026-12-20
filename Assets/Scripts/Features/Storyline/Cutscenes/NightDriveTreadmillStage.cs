using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using FarmBeware.Core.Runtime;
using FeaturesCamera;
using FeaturesStoryline.Core;
using FeaturesTime.Atmosphere;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Thin 3D stage adapter for the Day 0 Night-Drive Vignette.
    /// Runs an isolated modulo-wrapped road, midground forest, and foreground silhouette
    /// treadmill around a stationary truck anchor at (250, 0, 250) with Cinemachine 3.1.7 cameras.
    /// Zero Editor-only asset API calls, zero runtime Instantiate/Destroy, zero collider overhead on props.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NightDriveTreadmillStage : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(250f, 0f, 250f);
        public static readonly Vector3 TruckStageRotationEuler = new Vector3(0f, 90f, 0f);
        private const float LoopSpanMeters = OpeningNightDriveBeatModel.DefaultLoopSpanMeters;
        private const float WheelRadiusMeters = 0.36f;

        private struct PooledProp
        {
            public Transform Transform;
            public float BaseOffsetX;
            public float LocalY;
            public float LocalZ;
        }

        private GameObject _stageRoot;
        private CinemachineCamera _wideVcam;
        private CinemachineCamera _closeVcam;
        private CinemachineBrain _cinemachineBrain;
        private bool _addedBrain;
        private bool _prevBrainEnabled;
        private bool _prevBrainIgnoreTimeScale;
        private CinemachineBrain.UpdateMethods _prevBrainUpdateMethod;
        private CinemachineBrain.BrainUpdateMethods _prevBrainBlendUpdateMethod;
        private CinemachineBlendDefinition _prevBrainDefaultBlend;

        private readonly List<PooledProp> _pooledProps = new List<PooledProp>(36);
        private Material _fallbackLitMat;
        private Material _dustParticleMat;
        private MaterialPropertyBlock _propBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private const float FlickerDurationSeconds = 0.08f;
        private const float CabinGlowMaxIntensity = 0.35f;

        private readonly Light[] _headlights = new Light[4];
        private readonly float[] _headlightBaseIntensities = new float[4];
        private readonly float[] _headlightStageIntensities = new float[4];
        private readonly float[] _headlightBaseRanges = new float[4];
        private readonly float[] _headlightBaseSpotAngles = new float[4];
        private readonly Quaternion[] _headlightBaseLocalRots = new Quaternion[4];
        private int _headlightCount;
        private Light _fallbackHeadlightLeft;
        private Light _fallbackHeadlightRight;
        private Light _cabinGlowLight;
        private float _cabinGlowIntensity;
        private float _flickerTimer;
        private ParticleSystem _dustMotesPs;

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

        private Behaviour _isoCamBehaviour;
        private bool _prevIsoCamEnabled;
        private bool _hasIsoCamSnapshot;

        private Transform _visualBodyRoot;
        private Vector3 _bodyBaseLocalPos;
        private Quaternion _bodyBaseLocalRot;
        private bool _hasBodyBase;
        private readonly Transform[] _wheels = new Transform[4];
        private readonly Quaternion[] _wheelBaseRots = new Quaternion[4];
        private float _wheelSpinAngle;
        private float _rigTime;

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
        private Color _prevDirLightColor;
        private float _prevDirLightIntensity;
        private Quaternion _prevDirLightRot;
        private bool _prevDirLightEnabled;
        private DayNightLightingController _dayNightLighting;
        private Features.Time.Atmosphere.LightingAndAtmosphereDirector _atmosphereDirector;
        private Camera _atmosphereCamera;
        private Color _prevCamBgColor;
        private bool _hasCamBgSnapshot;

        private Vector3 _wideCamBaseLocalPos;
        private Quaternion _wideCamBaseLocalRot;
        private Vector3 _closeCamBaseLocalPos;
        private Quaternion _closeCamBaseLocalRot;
        private bool _isStageActive;

        public bool IsStageActive => _isStageActive;
        public GameObject StageRoot => _stageRoot;
        public bool IsCinemachineBrainEnabled => _cinemachineBrain != null && _cinemachineBrain.enabled;

        public void BeginStage(GameObject playerObj)
        {
            EnsureStageBuilt();
            _wheelSpinAngle = 0f;
            _rigTime = 0f;
            _flickerTimer = 0f;
            _cabinGlowIntensity = 0f;

            if (_stageRoot != null)
            {
                _stageRoot.SetActive(true);
            }

            if (_cabinGlowLight != null)
            {
                _cabinGlowLight.intensity = 0f;
                _cabinGlowLight.enabled = false;
            }

            if (_dustMotesPs != null)
            {
                _dustMotesPs.Clear(true);
                _dustMotesPs.Play(true);
            }

            SnapshotAndApplyNightAtmosphere();
            PrepareTruckForStage(playerObj);
            ConfigureCamerasAndBrain(useCloseCamera: false);
            UpdateTreadmillTransforms(0f);
            _isStageActive = true;
        }

        public void TriggerHeadlightFlicker()
        {
            _flickerTimer = FlickerDurationSeconds;
        }

        public void TickStage(float wrappedPhase, float currentSpeedMps, bool useCloseCamera, float unscaledDt, int currentBeatIndex = 0)
        {
            if (!_isStageActive) return;

            Camera mainCam = CameraCacheUtility.Main;
            if (mainCam != null && mainCam.orthographic)
            {
                mainCam.orthographic = false;
            }

            UpdateTreadmillTransforms(wrappedPhase);

            if (unscaledDt > 0f)
            {
                _rigTime += unscaledDt;
                UpdateHeadlightFlickerAndCabinGlow(unscaledDt, currentBeatIndex);

                if (currentSpeedMps > 0.05f)
                {
                    float deltaAngle = (currentSpeedMps / WheelRadiusMeters) * Mathf.Rad2Deg * unscaledDt;
                    _wheelSpinAngle = (_wheelSpinAngle + deltaAngle) % 360f;
                }

                for (int i = 0; i < _wheels.Length; i++)
                {
                    if (_wheels[i] != null)
                    {
                        _wheels[i].localRotation = _wheelBaseRots[i] * Quaternion.Euler(_wheelSpinAngle, 0f, 0f);
                    }
                }

                float roadFactor = Mathf.Clamp01(currentSpeedMps / OpeningNightDriveBeatModel.DefaultCruiseSpeedMps);
                if (_hasBodyBase && _visualBodyRoot != null)
                {
                    float heave = Mathf.Sin(_rigTime * 11.5f) * 0.005f * roadFactor;
                    float roll = Mathf.Sin(_rigTime * 5.2f) * 0.30f * roadFactor;
                    _visualBodyRoot.localPosition = _bodyBaseLocalPos + new Vector3(0f, heave, 0f);
                    _visualBodyRoot.localRotation = _bodyBaseLocalRot * Quaternion.Euler(0f, 0f, roll);
                }

                float swayX = Mathf.Sin(_rigTime * 0.7f) * 0.04f;
                float swayY = Mathf.Sin(_rigTime * 1.1f) * 0.025f * (0.3f + 0.7f * roadFactor);
                if (_wideVcam != null)
                {
                    _wideVcam.transform.localPosition = _wideCamBaseLocalPos + new Vector3(swayX, swayY, 0f);
                    _wideVcam.transform.localRotation = _wideCamBaseLocalRot;
                }
                if (_closeVcam != null)
                {
                    _closeVcam.transform.localPosition = _closeCamBaseLocalPos + new Vector3(swayX * 0.5f, swayY * 0.6f, 0f);
                    _closeVcam.transform.localRotation = _closeCamBaseLocalRot;
                }
            }

            if (_wideVcam != null && _closeVcam != null)
            {
                _wideVcam.Priority.Value = 20;
                _closeVcam.Priority.Value = useCloseCamera ? 25 : 10;
            }
        }

        public void TeardownStage()
        {
            _isStageActive = false;
            _flickerTimer = 0f;
            _cabinGlowIntensity = 0f;

            RestoreHeadlightIntensities();
            if (_cabinGlowLight != null)
            {
                _cabinGlowLight.intensity = 0f;
                _cabinGlowLight.enabled = false;
            }
            if (_dustMotesPs != null)
            {
                _dustMotesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (_wideVcam != null) _wideVcam.gameObject.SetActive(false);
            if (_closeVcam != null) _closeVcam.gameObject.SetActive(false);

            if (_cinemachineBrain != null)
            {
                _cinemachineBrain.enabled = _prevBrainEnabled;
                _cinemachineBrain.IgnoreTimeScale = _prevBrainIgnoreTimeScale;
                _cinemachineBrain.UpdateMethod = _prevBrainUpdateMethod;
                _cinemachineBrain.BlendUpdateMethod = _prevBrainBlendUpdateMethod;
                _cinemachineBrain.DefaultBlend = _prevBrainDefaultBlend;
                if (_addedBrain)
                {
                    _cinemachineBrain.enabled = false;
                }
            }

            if (_hasIsoCamSnapshot && _isoCamBehaviour != null)
            {
                _isoCamBehaviour.enabled = _prevIsoCamEnabled;
            }
            _hasIsoCamSnapshot = false;
            _isoCamBehaviour = null;

            if (_stageRoot != null)
            {
                _stageRoot.SetActive(false);
            }

            RestoreTruckVisualsAndPhysics();
            RestoreNightAtmosphere();
        }

        public static void ParkTruckAndDismount(Vector3 gateStopPosition, Vector3 roadRotationEuler)
        {
            GameObject truckObj = GameObject.Find("OldFarmPickup_Truck");
            if (truckObj != null && truckObj.TryGetComponent<IVehicleActor>(out var vehicleCtrl))
            {
                vehicleCtrl.Teleport(gateStopPosition, Quaternion.Euler(roadRotationEuler));
                if (vehicleCtrl.IsDriverOccupied)
                {
                    vehicleCtrl.ExitVehicle();
                }
                vehicleCtrl.SetHeadlights(true);
            }
        }

        public static void PurgePlayerDay0Inventory(GameObject playerObj)
        {
            if (playerObj == null) return;

            if (playerObj.TryGetComponent<InventoryComponent>(out var inv) && inv.slots != null)
            {
                for (int i = 0; i < inv.slots.Count; i++)
                {
                    inv.slots[i] = new InventorySlot();
                }
                inv.selectedHotbarIndex = 0;
                inv.OnInventoryChanged?.Invoke();
            }

            Component equip = playerObj.GetComponent("PlayerEquipment");
            if (equip != null)
            {
                equip.GetType().GetMethod("DestroyCurrentWeapon")?.Invoke(equip, null);
                equip.GetType().GetMethod("UpdateEquipmentVisual")?.Invoke(equip, new object[] { 0 });
            }

            if (playerObj.TryGetComponent<IStarterKitProvider>(out var starterKit))
            {
                starterKit.EnsureStarterKit(0);
            }
        }

        private void OnDisable()
        {
            if (_isStageActive)
            {
                TeardownStage();
            }
        }

        private void OnDestroy()
        {
            if (_isStageActive)
            {
                TeardownStage();
            }

            if (_stageRoot != null)
            {
                if (Application.isPlaying) Destroy(_stageRoot);
                else DestroyImmediate(_stageRoot);
                _stageRoot = null;
            }

            if (_fallbackLitMat != null)
            {
                if (Application.isPlaying) Destroy(_fallbackLitMat);
                else DestroyImmediate(_fallbackLitMat);
                _fallbackLitMat = null;
            }

            if (_dustParticleMat != null)
            {
                if (Application.isPlaying) Destroy(_dustParticleMat);
                else DestroyImmediate(_dustParticleMat);
                _dustParticleMat = null;
            }
        }

        private void EnsureStageBuilt()
        {
            if (_stageRoot != null) return;

            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();

            _stageRoot = new GameObject("_CUTSCENE_NIGHT_DRIVE_STAGE");
            _stageRoot.transform.position = StageOrigin;
            _stageRoot.transform.rotation = Quaternion.identity;

            // Ground plane well below road strip to avoid URP Deferred+ SSAO Z-fighting
            GameObject ground = CreateFallbackBox(
                "NightGroundBed",
                _stageRoot.transform,
                new Vector3(0f, -0.25f, 0f),
                new Vector3(LoopSpanMeters + 16f, 0.30f, 44f),
                new Color(0.14f, 0.16f, 0.13f, 1f));
            ground.isStatic = false;

            // Road surface strip cleanly separated above ground plane (bottom -0.05, top +0.01)
            CreateFallbackBox(
                "NightRoadStrip",
                _stageRoot.transform,
                new Vector3(0f, -0.02f, 0f),
                new Vector3(LoopSpanMeters + 16f, 0.06f, 5.4f),
                new Color(0.30f, 0.26f, 0.22f, 1f));

            // Discover scene foliage templates (zero Editor-only API usage)
            GameObject pineTemplate = null;
            GameObject oakTemplate = null;
            GameObject bushTemplate = null;
            FindSceneFoliageTemplates(ref pineTemplate, ref oakTemplate, ref bushTemplate);

            _pooledProps.Clear();

            // Layer A: 6 road marker/guardrail modules spaced every 12m (72m loop)
            const int roadModuleCount = 6;
            const float segmentLen = LoopSpanMeters / roadModuleCount;
            for (int i = 0; i < roadModuleCount; i++)
            {
                float offset = i * segmentLen;
                CreateGuardrailPostPair(offset, 3.2f);
                CreateGuardrailPostPair(offset, -3.2f);
            }

            // Layer B: 16 midground pines/oaks/bushes on the far side of the road (never clipping camera behind Z < 0)
            const int midgroundCount = 16;
            for (int i = 0; i < midgroundCount; i++)
            {
                float offset = (i + 0.35f) * (LoopSpanMeters / midgroundCount);
                float z = 5.8f + (i % 4) * 2.1f;
                float scale = 0.85f + (i % 4) * 0.14f;

                GameObject template = (i % 3 == 0 && oakTemplate != null)
                    ? oakTemplate
                    : (pineTemplate != null ? pineTemplate : bushTemplate);

                GameObject tree = SpawnPooledFoliage($"MidTree_{i}", template, scale, new Color(0.05f, 0.08f, 0.06f, 1f), isForegroundSilhouette: false);
                _pooledProps.Add(new PooledProp
                {
                    Transform = tree.transform,
                    BaseOffsetX = offset,
                    LocalY = 0f,
                    LocalZ = z
                });
            }

            // Layer C: 5 slim foreground silhouette trunks passing between wide camera (-8.2) and road (-4.85)
            const int foregroundCount = 5;
            for (int i = 0; i < foregroundCount; i++)
            {
                float offset = (i + 0.15f) * (LoopSpanMeters / foregroundCount);
                float trunkWidth = 0.30f + (i % 3) * 0.04f;
                GameObject fg = CreateForegroundTrunkSilhouette($"ForegroundSilhouette_{i}", trunkWidth, 9.5f, new Color(0.015f, 0.02f, 0.03f, 1f));
                _pooledProps.Add(new PooledProp
                {
                    Transform = fg.transform,
                    BaseOffsetX = offset,
                    LocalY = 0f,
                    LocalZ = -4.85f - (i % 2) * 0.35f
                });
            }

            // Two Cinemachine 3.1.7 cameras framed so the pickup sits left-center and headlight beams sweep right
            _wideCamBaseLocalPos = new Vector3(3.80f, 2.25f, -8.20f);
            _wideCamBaseLocalRot = Quaternion.LookRotation(new Vector3(2.80f, 0.95f, 0.20f) - _wideCamBaseLocalPos, Vector3.up);
            _wideVcam = CreateVcam("VCam_WideSideTracking", _wideCamBaseLocalPos, _wideCamBaseLocalRot, 42f, 20);

            _closeCamBaseLocalPos = new Vector3(1.85f, 1.62f, -3.15f);
            _closeCamBaseLocalRot = Quaternion.LookRotation(new Vector3(-0.20f, 1.08f, 0.05f) - _closeCamBaseLocalPos, Vector3.up);
            _closeVcam = CreateVcam("VCam_CabinThreeQuarterClose", _closeCamBaseLocalPos, _closeCamBaseLocalRot, 34f, 10);

            BuildStageLightingAndDustMotes();

            _stageRoot.SetActive(false);
        }

        private void BuildStageLightingAndDustMotes()
        {
            var cabinGlowObj = new GameObject("CabinAmberGlow");
            cabinGlowObj.transform.SetParent(_stageRoot.transform, false);
            cabinGlowObj.transform.localPosition = new Vector3(0.15f, 1.35f, 0f);
            _cabinGlowLight = cabinGlowObj.AddComponent<Light>();
            _cabinGlowLight.type = LightType.Point;
            _cabinGlowLight.color = new Color(1.0f, 0.72f, 0.36f, 1f);
            _cabinGlowLight.range = 3.2f;
            _cabinGlowLight.intensity = 0f;
            _cabinGlowLight.shadows = LightShadows.None;
            _cabinGlowLight.enabled = false;

            _fallbackHeadlightLeft = CreateFallbackHeadlight("FallbackHeadlight_L", new Vector3(2.25f, 0.78f, 0.72f));
            _fallbackHeadlightRight = CreateFallbackHeadlight("FallbackHeadlight_R", new Vector3(2.25f, 0.78f, -0.72f));

            var dustObj = new GameObject("HeadlightDustMotes");
            dustObj.transform.SetParent(_stageRoot.transform, false);
            dustObj.transform.localPosition = new Vector3(2.4f, 0.75f, 0f);
            dustObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            _dustMotesPs = dustObj.AddComponent<ParticleSystem>();
            var main = _dustMotesPs.main;
            main.useUnscaledTime = true;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 48;
            main.startLifetime = 1.6f;
            main.startSpeed = 4.5f;
            main.startSize = 0.045f;
            main.startColor = new Color(0.95f, 0.90f, 0.72f, 0.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = _dustMotesPs.emission;
            emission.enabled = true;
            emission.rateOverTime = 16f;

            var shape = _dustMotesPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.55f;

            if (dustObj.TryGetComponent<ParticleSystemRenderer>(out var psRenderer))
            {
                psRenderer.sharedMaterial = GetOrCreateDustParticleMaterial();
                psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psRenderer.receiveShadows = false;
            }
        }

        private Light CreateFallbackHeadlight(string objName, Vector3 localPos)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(11f, 90f, 0f);

            var spot = go.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1.0f, 0.94f, 0.80f, 1f);
            spot.range = 38f;
            spot.spotAngle = 60f;
            spot.intensity = 34f;
            spot.shadows = LightShadows.None;
            spot.enabled = false;
            return spot;
        }

        private Material GetOrCreateDustParticleMaterial()
        {
            if (_dustParticleMat != null) return _dustParticleMat;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _dustParticleMat = new Material(shader);
            _dustParticleMat.name = "NightDriveDust_SharedParticleMat";
            if (_dustParticleMat.HasProperty(BaseColorId))
            {
                _dustParticleMat.SetColor(BaseColorId, new Color(0.95f, 0.90f, 0.74f, 0.30f));
            }
            return _dustParticleMat;
        }

        private void UpdateHeadlightFlickerAndCabinGlow(float unscaledDt, int currentBeatIndex)
        {
            if (_cabinGlowLight != null)
            {
                float targetGlow = (currentBeatIndex >= 3 && currentBeatIndex <= 5) ? CabinGlowMaxIntensity : 0f;
                _cabinGlowIntensity = Mathf.MoveTowards(_cabinGlowIntensity, targetGlow, unscaledDt * 0.9f);
                _cabinGlowLight.intensity = _cabinGlowIntensity;
                _cabinGlowLight.enabled = _cabinGlowIntensity > 0.002f;
            }

            if (_flickerTimer > 0f)
            {
                _flickerTimer -= unscaledDt;
                float u = _flickerTimer > 0f ? 1f - (_flickerTimer / FlickerDurationSeconds) : 1f;
                float multiplier = _flickerTimer > 0f ? (1f - (1.5f / 4.5f) * Mathf.Sin(u * Mathf.PI)) : 1f;
                for (int i = 0; i < _headlightCount; i++)
                {
                    if (_headlights[i] != null)
                    {
                        _headlights[i].intensity = _headlightStageIntensities[i] * multiplier;
                    }
                }
            }
        }

        private void RestoreHeadlightIntensities()
        {
            for (int i = 0; i < _headlightCount; i++)
            {
                if (_headlights[i] != null)
                {
                    _headlights[i].intensity = _headlightBaseIntensities[i];
                    _headlights[i].range = _headlightBaseRanges[i];
                    _headlights[i].spotAngle = _headlightBaseSpotAngles[i];
                    _headlights[i].transform.localRotation = _headlightBaseLocalRots[i];
                    if (_headlights[i] == _fallbackHeadlightLeft || _headlights[i] == _fallbackHeadlightRight)
                    {
                        _headlights[i].enabled = false;
                    }
                }
                _headlights[i] = null;
                _headlightBaseIntensities[i] = 0f;
                _headlightStageIntensities[i] = 0f;
                _headlightBaseRanges[i] = 0f;
                _headlightBaseSpotAngles[i] = 0f;
                _headlightBaseLocalRots[i] = Quaternion.identity;
            }
            _headlightCount = 0;
        }

        private CinemachineCamera CreateVcam(string camName, Vector3 localPos, Quaternion localRot, float fov, int priority)
        {
            var go = new GameObject(camName);
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var vcam = go.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = fov;
            lens.NearClipPlane = 0.2f;
            lens.FarClipPlane = 120f;
            vcam.Lens = lens;

            var prio = vcam.Priority;
            prio.Enabled = true;
            prio.Value = priority;
            vcam.Priority = prio;

            return vcam;
        }

        private void CreateGuardrailPostPair(float offsetX, float z)
        {
            var post = CreateFallbackBox(
                "RoadsidePost",
                _stageRoot.transform,
                new Vector3(0f, 0.46f, z),
                new Vector3(0.22f, 0.90f, 0.22f),
                new Color(0.32f, 0.25f, 0.18f, 1f));

            _pooledProps.Add(new PooledProp
            {
                Transform = post.transform,
                BaseOffsetX = offsetX,
                LocalY = 0.46f,
                LocalZ = z
            });
        }

        private GameObject CreateForegroundTrunkSilhouette(string propName, float width, float height, Color tint)
        {
            var root = new GameObject(propName);
            root.transform.SetParent(_stageRoot.transform, false);
            CreateFallbackBox(
                "Trunk",
                root.transform,
                new Vector3(0f, height * 0.5f, 0f),
                new Vector3(width, height, width),
                tint);
            return root;
        }

        private GameObject SpawnPooledFoliage(string propName, GameObject template, float scale, Color tint, bool isForegroundSilhouette)
        {
            GameObject instance;
            if (template != null)
            {
                instance = Instantiate(template, _stageRoot.transform);
                instance.name = propName;
                StripNonVisualComponents(instance);
                instance.transform.localScale = Vector3.one * scale;
            }
            else
            {
                instance = new GameObject(propName);
                instance.transform.SetParent(_stageRoot.transform, false);
                CreateFallbackBox(
                    "Trunk",
                    instance.transform,
                    new Vector3(0f, 2.2f * scale, 0f),
                    new Vector3(0.55f * scale, 4.4f * scale, 0.55f * scale),
                    tint);
                if (!isForegroundSilhouette)
                {
                    CreateFallbackBox(
                        "Canopy",
                        instance.transform,
                        new Vector3(0f, 4.2f * scale, 0f),
                        new Vector3(2.8f * scale, 2.4f * scale, 2.8f * scale),
                        tint);
                }
            }

            if (isForegroundSilhouette || template == null)
            {
                ApplyTintPropertyBlock(instance, tint);
            }

            return instance;
        }

        private GameObject CreateFallbackBox(string objName, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            if (go.TryGetComponent<Collider>(out var col) && col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            if (go.TryGetComponent<MeshRenderer>(out var mr) && mr != null)
            {
                mr.sharedMaterial = GetOrCreateFallbackMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ApplyTintToRenderer(mr, color);
            }

            return go;
        }

        private Material GetOrCreateFallbackMaterial()
        {
            if (_fallbackLitMat != null) return _fallbackLitMat;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            _fallbackLitMat = new Material(shader);
            _fallbackLitMat.name = "NightDriveStage_SharedFallback";
            if (_fallbackLitMat.HasProperty("_Smoothness"))
            {
                _fallbackLitMat.SetFloat("_Smoothness", 0.16f);
            }
            return _fallbackLitMat;
        }

        private void ApplyTintPropertyBlock(GameObject target, Color color)
        {
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                ApplyTintToRenderer(renderers[i], color);
            }
        }

        private void ApplyTintToRenderer(Renderer mr, Color color)
        {
            if (mr == null || _propBlock == null) return;
            mr.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, color);
            _propBlock.SetColor(ColorId, color);
            mr.SetPropertyBlock(_propBlock);
        }

        private static void StripNonVisualComponents(GameObject go)
        {
            var colliders = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].enabled = false;
                }
            }

            var obstacles = go.GetComponentsInChildren<NavMeshObstacle>(true);
            for (int i = 0; i < obstacles.Length; i++)
            {
                if (obstacles[i] != null)
                {
                    obstacles[i].enabled = false;
                }
            }

            var rbs = go.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] != null)
                {
                    if (Application.isPlaying) Destroy(rbs[i]);
                    else DestroyImmediate(rbs[i]);
                }
            }
        }

        private static void FindSceneFoliageTemplates(ref GameObject pine, ref GameObject oak, ref GameObject bush)
        {
            GameObject foliageRoot = GameObject.Find("Roadside_EnvironmentFoliage");
            if (foliageRoot == null) return;

            for (int i = 0; i < foliageRoot.transform.childCount; i++)
            {
                Transform child = foliageRoot.transform.GetChild(i);
                if (child == null) continue;
                string lower = child.name.ToLowerInvariant();
                if (pine == null && lower.Contains("pine")) pine = child.gameObject;
                else if (oak == null && lower.Contains("oak")) oak = child.gameObject;
                else if (bush == null && lower.Contains("bush")) bush = child.gameObject;
            }
        }

        private void UpdateTreadmillTransforms(float wrappedPhase)
        {
            for (int i = 0; i < _pooledProps.Count; i++)
            {
                PooledProp prop = _pooledProps[i];
                if (prop.Transform == null) continue;

                float x = OpeningNightDriveBeatModel.ComputeWrappedLocalX(prop.BaseOffsetX, wrappedPhase, LoopSpanMeters);
                prop.Transform.localPosition = new Vector3(x, prop.LocalY, prop.LocalZ);
            }
        }

        private void ConfigureCamerasAndBrain(bool useCloseCamera)
        {
            Camera mainCam = CameraCacheUtility.Main;
            if (mainCam != null)
            {
                mainCam.orthographic = false;

                IsometricCameraController isoCam = null;
                if (!mainCam.TryGetComponent(out isoCam))
                {
                    isoCam = FindFirstObjectByType<IsometricCameraController>(FindObjectsInactive.Exclude);
                }
                if (isoCam != null)
                {
                    _isoCamBehaviour = isoCam;
                    _prevIsoCamEnabled = isoCam.enabled;
                    _hasIsoCamSnapshot = true;
                    isoCam.enabled = false;
                }

                if (!mainCam.TryGetComponent(out _cinemachineBrain))
                {
                    _cinemachineBrain = mainCam.gameObject.AddComponent<CinemachineBrain>();
                    _addedBrain = true;
                }
                else
                {
                    _addedBrain = false;
                }

                _prevBrainEnabled = _cinemachineBrain.enabled;
                _prevBrainIgnoreTimeScale = _cinemachineBrain.IgnoreTimeScale;
                _prevBrainUpdateMethod = _cinemachineBrain.UpdateMethod;
                _prevBrainBlendUpdateMethod = _cinemachineBrain.BlendUpdateMethod;
                _prevBrainDefaultBlend = _cinemachineBrain.DefaultBlend;

                _cinemachineBrain.IgnoreTimeScale = true;
                _cinemachineBrain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
                _cinemachineBrain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
                _cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.1f);
                _cinemachineBrain.enabled = true;
            }

            if (_wideVcam != null)
            {
                _wideVcam.gameObject.SetActive(true);
                _wideVcam.Priority.Value = 20;
            }
            if (_closeVcam != null)
            {
                _closeVcam.gameObject.SetActive(true);
                _closeVcam.Priority.Value = useCloseCamera ? 25 : 10;
            }
        }

        private void PrepareTruckForStage(GameObject playerObj)
        {
            _truckObj = GameObject.Find("OldFarmPickup_Truck");
            _truckVehicle = null;
            _truckVehicleBehaviour = null;
            _hasVehicleBehaviourSnapshot = false;
            _truckRb = null;
            _truckNavObstacle = null;
            _hasTruckPhysicsSnapshot = false;
            _hasBodyBase = false;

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

            Quaternion stageRot = Quaternion.Euler(TruckStageRotationEuler);
            Vector3 stageTruckPos = StageOrigin + new Vector3(0f, 0.04f, 0f);
            if (_truckVehicle != null)
            {
                _truckVehicle.Teleport(stageTruckPos, stageRot);
                if (playerObj != null && !_truckVehicle.IsDriverOccupied)
                {
                    _truckVehicle.EnterVehicle(playerObj);
                }
                _truckVehicle.SetHeadlights(true);
            }
            else
            {
                _truckObj.transform.SetPositionAndRotation(stageTruckPos, stageRot);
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
                    Transform w = wheelsGroup.Find(wheelNames[i]);
                    _wheels[i] = w;
                    if (w != null) _wheelBaseRots[i] = w.localRotation;
                }
            }

            CacheStageHeadlights();
        }

        private void CacheStageHeadlights()
        {
            RestoreHeadlightIntensities();

            if (_truckObj != null)
            {
                Light[] truckLights = _truckObj.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < truckLights.Length && _headlightCount < _headlights.Length; i++)
                {
                    Light l = truckLights[i];
                    if (l != null && l.type == LightType.Spot)
                    {
                        _headlights[_headlightCount] = l;
                        _headlightBaseIntensities[_headlightCount] = l.intensity;
                        _headlightBaseRanges[_headlightCount] = l.range;
                        _headlightBaseSpotAngles[_headlightCount] = l.spotAngle;
                        _headlightBaseLocalRots[_headlightCount] = l.transform.localRotation;

                        Vector3 baseEuler = l.transform.localRotation.eulerAngles;
                        l.intensity = 34f;
                        l.range = 38f;
                        l.spotAngle = 60f;
                        l.transform.localRotation = Quaternion.Euler(11f, baseEuler.y, 0f);
                        _headlightStageIntensities[_headlightCount] = 34f;
                        _headlightCount++;
                    }
                }
            }

            if (_headlightCount == 0)
            {
                if (_fallbackHeadlightLeft != null)
                {
                    _fallbackHeadlightLeft.enabled = true;
                    _fallbackHeadlightLeft.intensity = 34f;
                    _headlights[_headlightCount] = _fallbackHeadlightLeft;
                    _headlightBaseIntensities[_headlightCount] = 34f;
                    _headlightStageIntensities[_headlightCount] = 34f;
                    _headlightBaseRanges[_headlightCount] = _fallbackHeadlightLeft.range;
                    _headlightBaseSpotAngles[_headlightCount] = _fallbackHeadlightLeft.spotAngle;
                    _headlightBaseLocalRots[_headlightCount] = _fallbackHeadlightLeft.transform.localRotation;
                    _headlightCount++;
                }
                if (_fallbackHeadlightRight != null)
                {
                    _fallbackHeadlightRight.enabled = true;
                    _fallbackHeadlightRight.intensity = 34f;
                    _headlights[_headlightCount] = _fallbackHeadlightRight;
                    _headlightBaseIntensities[_headlightCount] = 34f;
                    _headlightStageIntensities[_headlightCount] = 34f;
                    _headlightBaseRanges[_headlightCount] = _fallbackHeadlightRight.range;
                    _headlightBaseSpotAngles[_headlightCount] = _fallbackHeadlightRight.spotAngle;
                    _headlightBaseLocalRots[_headlightCount] = _fallbackHeadlightRight.transform.localRotation;
                    _headlightCount++;
                }
            }
        }

        private void RestoreTruckVisualsAndPhysics()
        {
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

            if (_truckNavObstacle != null)
            {
                _truckNavObstacle.enabled = _prevTruckNavEnabled;
                _truckNavObstacle.carving = _prevTruckNavCarving;
            }
        }

        private void SnapshotAndApplyNightAtmosphere()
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
                        _prevDirLightColor = _directionalLight.color;
                        _prevDirLightIntensity = _directionalLight.intensity;
                        _prevDirLightRot = _directionalLight.transform.rotation;
                        _prevDirLightEnabled = _directionalLight.enabled;
                        break;
                    }
                }
                _hasAtmosphereSnapshot = true;
            }

            _dayNightLighting = FindFirstObjectByType<DayNightLightingController>(FindObjectsInactive.Exclude);
            if (_dayNightLighting != null)
            {
                _dayNightLighting.SetCutsceneAtmosphereOverride(true);
            }

            _atmosphereDirector = FindFirstObjectByType<Features.Time.Atmosphere.LightingAndAtmosphereDirector>(FindObjectsInactive.Exclude);
            if (_atmosphereDirector != null)
            {
                _atmosphereDirector.SetCutsceneAtmosphereOverride(true);
            }

            Camera mainCam = CameraCacheUtility.Main;
            if (mainCam != null)
            {
                _atmosphereCamera = mainCam;
                _prevCamBgColor = mainCam.backgroundColor;
                _hasCamBgSnapshot = true;
                mainCam.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.09f, 0.12f, 0.20f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.05f, 0.07f, 0.12f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.04f, 0.06f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.03f, 0.05f, 0.09f, 1f);
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 56f;

            if (_directionalLight != null)
            {
                _directionalLight.color = new Color(0.45f, 0.62f, 0.94f, 1f);
                _directionalLight.intensity = 0.20f;
            }
        }

        private void RestoreNightAtmosphere()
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
                _directionalLight.color = _prevDirLightColor;
                _directionalLight.intensity = _prevDirLightIntensity;
                _directionalLight.transform.rotation = _prevDirLightRot;
                _directionalLight.enabled = _prevDirLightEnabled;
            }

            if (_hasCamBgSnapshot && _atmosphereCamera != null)
            {
                _atmosphereCamera.backgroundColor = _prevCamBgColor;
            }
            _hasCamBgSnapshot = false;
            _atmosphereCamera = null;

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
    }
}
