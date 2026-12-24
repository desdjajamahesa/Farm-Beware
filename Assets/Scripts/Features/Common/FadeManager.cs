using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace FeaturesCommon
{
    public class FadeManager : FarmBeware.Core.Runtime.SingletonBehaviour<FadeManager>, FarmBeware.Core.Runtime.IFadeService
    {
        public static FadeManager Instance
        {
            get => RawInstance;
            private set => RawInstance = value;
        }

        [Header("Fade Settings")]
        [SerializeField] private Image fadeImage;
        [SerializeField] private float defaultFadeDuration = 0.5f;
        [SerializeField] private Color fadeColor = Color.black;

        private Coroutine currentFadeCoroutine;

        private void Awake()
        {
            if (!ClaimSingleton(persistAcrossScenes: false, destroyGameObjectOnDuplicate: true)) return;
            FarmBeware.Core.Runtime.ServiceLocator.Register<FarmBeware.Core.Runtime.IFadeService>(this);

            if (fadeImage != null)
            {
                fadeImage.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);
                fadeImage.raycastTarget = false;
            }
        }

        private void OnDisable()
        {
            if (currentFadeCoroutine != null)
            {
                StopCoroutine(currentFadeCoroutine);
                currentFadeCoroutine = null;
            }
            if (fadeImage != null)
            {
                fadeImage.raycastTarget = false;
            }
        }

        protected override void OnDestroy()
        {
            if (Instance == this)
                FarmBeware.Core.Runtime.ServiceLocator.Unregister<FarmBeware.Core.Runtime.IFadeService>();
            base.OnDestroy();
        }

        public Coroutine FadeIn(float duration = -1f, System.Action onComplete = null)
        {
            return StartFade(0f, 1f, duration > 0 ? duration : defaultFadeDuration, onComplete);
        }

        public Coroutine FadeOut(float duration = -1f, System.Action onComplete = null)
        {
            return StartFade(1f, 0f, duration > 0 ? duration : defaultFadeDuration, onComplete);
        }

        public Coroutine FadeTo(float targetAlpha, float duration = -1f, System.Action onComplete = null)
        {
            if (fadeImage == null) return null;
            float startAlpha = fadeImage.color.a;
            return StartFade(startAlpha, targetAlpha, duration > 0 ? duration : defaultFadeDuration, onComplete);
        }

        private Coroutine StartFade(float fromAlpha, float toAlpha, float duration, System.Action onComplete)
        {
            if (fadeImage == null) return null;

            if (currentFadeCoroutine != null)
            {
                StopCoroutine(currentFadeCoroutine);
            }

            fadeImage.raycastTarget = toAlpha > 0.05f;

            currentFadeCoroutine = StartCoroutine(FadeCoroutine(fromAlpha, toAlpha, duration, onComplete));
            return currentFadeCoroutine;
        }

        private IEnumerator FadeCoroutine(float fromAlpha, float toAlpha, float duration, System.Action onComplete)
        {
            try
            {
                if (fadeImage == null) yield break;

                float elapsed = 0f;
                Color color = fadeImage.color;

                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
                    color.a = alpha;
                    fadeImage.color = color;
                    yield return null;
                }

                color.a = toAlpha;
                fadeImage.color = color;
                fadeImage.raycastTarget = toAlpha > 0.05f;
            }
            finally
            {
                currentFadeCoroutine = null;
                if (fadeImage != null && fadeImage.color.a <= 0.05f)
                {
                    fadeImage.raycastTarget = false;
                }
            }

            onComplete?.Invoke();
        }

        public void SetFadeInstant(float alpha)
        {
            if (currentFadeCoroutine != null)
            {
                StopCoroutine(currentFadeCoroutine);
                currentFadeCoroutine = null;
            }
            if (fadeImage != null)
            {
                Color c = fadeImage.color;
                c.a = alpha;
                fadeImage.color = c;
                fadeImage.raycastTarget = alpha > 0.05f;
            }
        }

        public bool IsFading => currentFadeCoroutine != null;

        void FarmBeware.Core.Runtime.IFadeService.FadeIn(float duration, System.Action onComplete)
        {
            FadeIn(duration, onComplete);
        }

        void FarmBeware.Core.Runtime.IFadeService.FadeOut(float duration, System.Action onComplete)
        {
            FadeOut(duration, onComplete);
        }
    }
}