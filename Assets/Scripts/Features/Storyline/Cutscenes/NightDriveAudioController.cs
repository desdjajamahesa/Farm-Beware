using UnityEngine;
using FarmBeware.Core.Runtime;
using FeaturesStoryline.Core;
using FeaturesTime.Atmosphere;

namespace FeaturesStoryline.Cutscenes
{
    /// <summary>
    /// Dedicated Zero-GC procedural & diegetic audio adapter for the Day 0 Night-Drive Vignette.
    /// Manages continuous engine/gravel loops, contextual ducking, subtle sub-drone/rumble,
    /// mechanical typewriter clicks, unique Beat 5 keepsake cues, 1.8s ignition-off silence,
    /// native AudioClip lifecycle cleanup, and smooth unscaled crossfade back to DayNightAudioController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NightDriveAudioController : MonoBehaviour
    {
        private static readonly float[] TickPitches = { 0.96f, 1.01f, 0.98f, 1.04f, 0.99f, 1.02f };

        private const int OwnedClipCapacity = 11;
        private const float EngineFadeInSeconds = 2.0f;
        private const float EngineBaseVolume = 0.55f;
        private const float EngineSideQuoteDuckVolume = 0.46f;
        private const float EngineCabinDuckVolume = 0.38f;
        private const float GravelBaseVolume = 0.22f;
        private const float SubDroneTargetVolume = 0.14f;
        private const float TypewriterTickVolume = 0.20f;

        private AudioSource _engineSource;
        private AudioSource _gravelSource;
        private AudioSource _droneSource;
        private AudioSource _sfxSource;

        private readonly AudioClip[] _ownedClips = new AudioClip[OwnedClipCapacity];
        private AudioClip _engineLoopClip;
        private AudioClip _gravelLoopClip;
        private AudioClip _droneClip;
        private AudioClip _typewriterTickClip;
        private AudioClip _paperRustleClip;
        private AudioClip _groundRumbleClip;
        private AudioClip _brassKeyClip;
        private AudioClip _twineStretchClip;
        private AudioClip _confirmClickClip;
        private AudioClip _backClickClip;
        private AudioClip _ignitionOffClip;

        private CachedServiceRef<DayNightAudioController> _dayNightAudioRef;
        private float _fadeInTimer;
        private float _currentDroneVolume;
        private int _nonSpaceCharCounter;
        private int _pitchIndex;
        private bool _sourcesInitialized;
        private bool _clipsInitialized;
        private bool _ignitionCut;
        private bool _suspendedDayNightAmbience;

        public bool AreAllSourcesStopped
        {
            get
            {
                bool enginePlaying = _engineSource != null && _engineSource.isPlaying;
                bool gravelPlaying = _gravelSource != null && _gravelSource.isPlaying;
                bool dronePlaying = _droneSource != null && _droneSource.isPlaying;
                bool sfxPlaying = _sfxSource != null && _sfxSource.isPlaying;
                return !enginePlaying && !gravelPlaying && !dronePlaying && !sfxPlaying;
            }
        }

        public void BeginAudio()
        {
            EnsureSourcesAndClips();

            _fadeInTimer = 0f;
            _currentDroneVolume = 0f;
            _nonSpaceCharCounter = 0;
            _pitchIndex = 0;
            _ignitionCut = false;

            DayNightAudioController dayNight = ResolveDayNightAudio();
            if (dayNight != null)
            {
                dayNight.SuspendAmbienceForCutscene(0.35f);
                _suspendedDayNightAmbience = true;
            }

            if (_engineSource != null && _engineLoopClip != null)
            {
                _engineSource.clip = _engineLoopClip;
                _engineSource.volume = 0f;
                _engineSource.pitch = 1.02f;
                _engineSource.Play();
            }

            if (_gravelSource != null && _gravelLoopClip != null)
            {
                _gravelSource.clip = _gravelLoopClip;
                _gravelSource.volume = 0f;
                _gravelSource.pitch = 1.0f;
                _gravelSource.Play();
            }

            if (_droneSource != null)
            {
                _droneSource.volume = 0f;
                if (_droneSource.isPlaying) _droneSource.Stop();
            }
        }

        public void TickAudio(
            int beatIndex,
            NightDrivePhase phase,
            float currentSpeedMps,
            bool useCloseCabinCamera,
            bool isSideQuoteVisible,
            float unscaledDt)
        {
            if (unscaledDt <= 0f || !_sourcesInitialized) return;

            if (_fadeInTimer < EngineFadeInSeconds)
            {
                _fadeInTimer += unscaledDt;
                if (_fadeInTimer > EngineFadeInSeconds) _fadeInTimer = EngineFadeInSeconds;
            }

            float fadeFactor = _fadeInTimer / EngineFadeInSeconds;
            float speedRatio = Mathf.Clamp01(currentSpeedMps / OpeningNightDriveBeatModel.DefaultCruiseSpeedMps);

            if (!_ignitionCut && phase != NightDrivePhase.EngineOffSilence && phase != NightDrivePhase.Completed)
            {
                float targetEngineVol = useCloseCabinCamera
                    ? EngineCabinDuckVolume
                    : (isSideQuoteVisible ? EngineSideQuoteDuckVolume : EngineBaseVolume);
                targetEngineVol *= fadeFactor;

                float targetPitch = Mathf.Lerp(0.76f, 1.02f, speedRatio);
                if (_engineSource != null)
                {
                    _engineSource.volume = Mathf.MoveTowards(_engineSource.volume, targetEngineVol, unscaledDt * 1.4f);
                    _engineSource.pitch = Mathf.MoveTowards(_engineSource.pitch, targetPitch, unscaledDt * 0.45f);
                }

                float gravelDuck = useCloseCabinCamera ? 0.78f : 1.0f;
                float targetGravelVol = GravelBaseVolume * speedRatio * fadeFactor * gravelDuck;
                if (_gravelSource != null)
                {
                    _gravelSource.volume = Mathf.MoveTowards(_gravelSource.volume, targetGravelVol, unscaledDt * 1.1f);
                    _gravelSource.pitch = Mathf.Lerp(0.84f, 1.04f, speedRatio);
                }
            }

            UpdateSubDrone(beatIndex, phase, unscaledDt);
        }

        public void NotifyTypewriterChar(char ch)
        {
            if (!_sourcesInitialized || _sfxSource == null || _typewriterTickClip == null || char.IsWhiteSpace(ch))
            {
                return;
            }

            _nonSpaceCharCounter++;
            if ((_nonSpaceCharCounter & 1) != 0)
            {
                return;
            }

            _sfxSource.pitch = TickPitches[_pitchIndex];
            _pitchIndex = (_pitchIndex + 1) % TickPitches.Length;
            _sfxSource.PlayOneShot(_typewriterTickClip, TypewriterTickVolume);
        }

        public void PlayPaperRustle()
        {
            PlayOneShotSfx(_paperRustleClip, 0.30f, 1.0f);
        }

        public void PlayGroundRumble()
        {
            PlayOneShotSfx(_groundRumbleClip, 0.18f, 1.0f);
        }

        public void PlayKeepsakeSelectionCue(int choiceId)
        {
            if (choiceId == 1)
            {
                PlayOneShotSfx(_brassKeyClip, 0.38f, 1.0f);
            }
            else if (choiceId == 2)
            {
                PlayOneShotSfx(_paperRustleClip, 0.42f, 0.96f);
            }
            else if (choiceId == 3)
            {
                PlayOneShotSfx(_twineStretchClip, 0.38f, 1.0f);
            }
        }

        public void PlayConfirmCue()
        {
            PlayOneShotSfx(_confirmClickClip, 0.34f, 1.0f);
        }

        public void PlayBackCue()
        {
            PlayOneShotSfx(_backClickClip, 0.26f, 1.0f);
        }

        public void TriggerIgnitionOff()
        {
            if (_ignitionCut) return;
            _ignitionCut = true;

            StopLoopSources();
            PlayOneShotSfx(_ignitionOffClip, 0.42f, 1.0f);
        }

        public void CompleteAndCrossfadeToDayNight(bool isSkipped)
        {
            StopAllSourcesImmediate();
            ResumeDayNightAmbience(isSkipped ? 0.15f : 1.2f);
        }

        public void StopImmediate(bool restoreDayNightAmbience = true)
        {
            StopAllSourcesImmediate();
            if (restoreDayNightAmbience)
            {
                ResumeDayNightAmbience(0.15f);
            }
        }

        private void OnDisable()
        {
            StopImmediate(restoreDayNightAmbience: true);
            _dayNightAudioRef.Clear();
        }

        private void OnDestroy()
        {
            StopImmediate(restoreDayNightAmbience: false);
            ReleaseOwnedClips();
            _dayNightAudioRef.Clear();
        }

        private void UpdateSubDrone(int beatIndex, NightDrivePhase phase, float unscaledDt)
        {
            if (_droneSource == null || _droneClip == null) return;

            bool shouldHoldDrone = !_ignitionCut &&
                                   beatIndex >= 3 &&
                                   beatIndex <= 5 &&
                                   phase != NightDrivePhase.EngineOffSilence &&
                                   phase != NightDrivePhase.Completed;

            float target = shouldHoldDrone ? SubDroneTargetVolume : 0f;
            if (shouldHoldDrone && !_droneSource.isPlaying)
            {
                _droneSource.clip = _droneClip;
                _droneSource.volume = 0f;
                _droneSource.Play();
            }

            float step = shouldHoldDrone ? unscaledDt * 0.16f : unscaledDt * 0.22f;
            _currentDroneVolume = Mathf.MoveTowards(_currentDroneVolume, target, step);
            _droneSource.volume = _currentDroneVolume;

            if (!shouldHoldDrone && _droneSource.isPlaying && _currentDroneVolume <= 0.002f)
            {
                _droneSource.Stop();
            }
        }

        private void PlayOneShotSfx(AudioClip clip, float volume, float pitch)
        {
            if (!_sourcesInitialized || _sfxSource == null || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
        }

        private void StopLoopSources()
        {
            if (_engineSource != null)
            {
                _engineSource.volume = 0f;
                if (_engineSource.isPlaying) _engineSource.Stop();
            }
            if (_gravelSource != null)
            {
                _gravelSource.volume = 0f;
                if (_gravelSource.isPlaying) _gravelSource.Stop();
            }
            if (_droneSource != null)
            {
                _droneSource.volume = 0f;
                if (_droneSource.isPlaying) _droneSource.Stop();
            }
            _currentDroneVolume = 0f;
        }

        private void StopAllSourcesImmediate()
        {
            _ignitionCut = true;
            StopLoopSources();
            if (_sfxSource != null && _sfxSource.isPlaying)
            {
                _sfxSource.Stop();
            }
        }

        private void ResumeDayNightAmbience(float fadeDuration)
        {
            if (!_suspendedDayNightAmbience) return;
            _suspendedDayNightAmbience = false;

            DayNightAudioController dayNight = ResolveDayNightAudio();
            if (dayNight != null)
            {
                dayNight.CrossfadeResumeAmbience(fadeDuration);
            }
        }

        private DayNightAudioController ResolveDayNightAudio()
        {
            return _dayNightAudioRef.ResolveOrFallback(
                () => FindFirstObjectByType<DayNightAudioController>(FindObjectsInactive.Exclude));
        }

        private void EnsureSourcesAndClips()
        {
            if (!_sourcesInitialized)
            {
                _engineSource = Create2DAudioSource(loop: true);
                _gravelSource = Create2DAudioSource(loop: true);
                _droneSource = Create2DAudioSource(loop: true);
                _sfxSource = Create2DAudioSource(loop: false);
                _sourcesInitialized = true;
            }

            if (_clipsInitialized) return;

            int ownedIdx = 0;
            _engineLoopClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreatePickupEngineLoopClip(), ref ownedIdx);
            _gravelLoopClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateGravelTireLoopClip(), ref ownedIdx);
            _typewriterTickClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateTypewriterTickClip(), ref ownedIdx);
            _paperRustleClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreatePaperRustleClip(), ref ownedIdx);
            _groundRumbleClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateGroundRumbleClip(), ref ownedIdx);
            _brassKeyClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateBrassKeyClinkClip(), ref ownedIdx);
            _twineStretchClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateTwineStretchClip(), ref ownedIdx);
            _confirmClickClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateConfirmClickClip(), ref ownedIdx);
            _backClickClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateBackClickClip(), ref ownedIdx);
            _ignitionOffClip = RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateIgnitionOffClip(), ref ownedIdx);

            AudioClip assetDrone = Resources.Load<AudioClip>("Audio/OpeningDawnDrone");
            _droneClip = assetDrone != null
                ? assetDrone
                : RegisterOwnedClip(CutsceneProceduralAudioHelper.CreateDawnDroneClip(), ref ownedIdx);

            _clipsInitialized = true;
        }

        private AudioSource Create2DAudioSource(bool loop)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            return src;
        }

        private AudioClip RegisterOwnedClip(AudioClip clip, ref int idx)
        {
            if (clip != null && idx < _ownedClips.Length)
            {
                _ownedClips[idx] = clip;
                idx++;
            }
            return clip;
        }

        private void ReleaseOwnedClips()
        {
            for (int i = 0; i < _ownedClips.Length; i++)
            {
                AudioClip clip = _ownedClips[i];
                if (clip != null)
                {
                    if (Application.isPlaying) Destroy(clip);
                    else DestroyImmediate(clip);
                    _ownedClips[i] = null;
                }
            }

            _engineLoopClip = null;
            _gravelLoopClip = null;
            _droneClip = null;
            _typewriterTickClip = null;
            _paperRustleClip = null;
            _groundRumbleClip = null;
            _brassKeyClip = null;
            _twineStretchClip = null;
            _confirmClickClip = null;
            _backClickClip = null;
            _ignitionOffClip = null;
            _clipsInitialized = false;
        }
    }
}
