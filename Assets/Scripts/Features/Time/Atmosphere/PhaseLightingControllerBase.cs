using System.Collections;
using UnityEngine;
using FeaturesRendering.Lighting;

namespace FeaturesTime.Atmosphere
{
    /// <summary>
    /// Shared Day/Night phase subscription, smooth transition runner, and flicker lifecycle base
    /// for interior and outdoor lighting controllers.
    /// </summary>
    public abstract class PhaseLightingControllerBase : MonoBehaviour
    {
        [Header("Transition Settings")]
        [SerializeField] protected float transitionDuration = 2.0f;

        protected Coroutine transitionCoroutine;
        protected Coroutine flickerCoroutine;

        protected abstract void OnTransitionPrepare(bool isNight);
        protected abstract void OnTransitionStep(bool isNight, float easedT);
        protected abstract void OnTransitionFinalize(bool isNight);
        protected abstract bool ShouldRunFlicker(bool isNight);
        protected abstract IEnumerator FlickerRoutine();

        protected virtual void Start()
        {
            EnsureSubscriptions();
            if (Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance != null)
                return;
            bool isNight = ResolveIsNight();
            ApplyInstant(isNight ? TimeManager.DayPhase.Night : TimeManager.DayPhase.Day);
        }

        protected virtual void OnEnable() => EnsureSubscriptions();

        protected virtual void OnDisable()
        {
            UnsubscribeTimeEvents();
            StopActiveCoroutines();
        }

        protected static bool ResolveIsNight()
        {
            if (DayNightTimeManager.Instance != null)
                return DayNightTimeManager.Instance.CurrentPhase == EnvironmentPhase.Night;
            return TimeManager.Instance != null && TimeManager.Instance.currentPhase == TimeManager.DayPhase.Night;
        }

        protected void EnsureSubscriptions()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
                TimeManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            }
            if (DayNightTimeManager.Instance != null)
            {
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleEnvironmentPhaseChanged;
                DayNightTimeManager.Instance.OnTimePhaseChanged += HandleEnvironmentPhaseChanged;
            }
        }

        protected void UnsubscribeTimeEvents()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
            if (DayNightTimeManager.Instance != null)
                DayNightTimeManager.Instance.OnTimePhaseChanged -= HandleEnvironmentPhaseChanged;
        }

        protected void StopActiveCoroutines()
        {
            if (transitionCoroutine != null) { StopCoroutine(transitionCoroutine); transitionCoroutine = null; }
            if (flickerCoroutine != null) { StopCoroutine(flickerCoroutine); flickerCoroutine = null; }
        }

        private void HandleEnvironmentPhaseChanged(EnvironmentPhase envPhase) =>
            HandlePhaseChanged(envPhase == EnvironmentPhase.Night ? TimeManager.DayPhase.Night : TimeManager.DayPhase.Day);

        private void HandlePhaseChanged(TimeManager.DayPhase newPhase)
        {
            if (Features.Time.Atmosphere.LightingAndAtmosphereDirector.Instance != null)
                return;
            if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
            transitionCoroutine = StartCoroutine(TransitionRoutine(newPhase));
        }

        private IEnumerator TransitionRoutine(TimeManager.DayPhase targetPhase)
        {
            bool isNight = targetPhase == TimeManager.DayPhase.Night;
            if (flickerCoroutine != null) { StopCoroutine(flickerCoroutine); flickerCoroutine = null; }

            OnTransitionPrepare(isNight);

            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / transitionDuration));
                OnTransitionStep(isNight, t);
                yield return null;
            }

            OnTransitionFinalize(isNight);
            transitionCoroutine = null;

            if (ShouldRunFlicker(isNight))
                flickerCoroutine = StartCoroutine(FlickerRoutine());
        }

        public void ApplyInstant(TimeManager.DayPhase phase)
        {
            bool isNight = phase == TimeManager.DayPhase.Night;
            StopActiveCoroutines();
            OnTransitionFinalize(isNight);
            if (ShouldRunFlicker(isNight))
                flickerCoroutine = StartCoroutine(FlickerRoutine());
        }
    }
}
