using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;

/// <summary>
/// Fluid tactile animations for the Fullscreen toggle switch.
/// </summary>
public class FullscreenToggleAnimator : UIInteractiveButtonAnimator, IPointerClickHandler
{
    [Header("Toggle Components")]
    [SerializeField] private Toggle targetToggle;
    [SerializeField] private RectTransform knobRect;
    [SerializeField] private Image slotImage;

    [Header("Knob Positions")]
    [SerializeField] private float offPositionX = -20f;
    [SerializeField] private float onPositionX = 20f;
    [SerializeField] private float slideDuration = 0.24f;

    [Header("Colors")]
    [SerializeField] private Color offColor = new Color(0.18f, 0.12f, 0.08f, 0.95f);
    [SerializeField] private Color onColor = new Color(0.24f, 0.78f, 0.38f, 1.0f);
    [SerializeField] private Color hoverGlowAdd = new Color(0.15f, 0.15f, 0.15f, 0f);

    [Header("Knob Dynamics")]
    [SerializeField] private float punchScale = 1.25f;

    private Coroutine slideCoroutine;
    private static AudioClip toggleOnClip;
    private static AudioClip toggleOffClip;

    public FullscreenToggleAnimator()
    {
        hoverScale = 1.14f;
        pressScale = 0.92f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticClips() { toggleOnClip = null; toggleOffClip = null; }

    protected override Transform ScaledTarget => knobRect;

    private void Awake()
    {
        if (targetToggle == null) targetToggle = GetComponent<Toggle>();
        if (knobRect == null) knobRect = transform.Find("Knob") as RectTransform;
        if (slotImage == null)
        {
            Transform bgTrans = transform.Find("Background");
            slotImage = bgTrans != null ? bgTrans.GetComponent<Image>() : GetComponent<Image>();
        }
        CacheBaseScale();
        if (targetToggle != null)
        {
            targetToggle.onValueChanged.AddListener(OnToggleStateChanged);
            ApplyInstantState(targetToggle.isOn);
        }
    }

    private void OnEnable()
    {
        if (targetToggle != null) ApplyInstantState(targetToggle.isOn);
    }

    private void OnDestroy()
    {
        if (targetToggle != null) targetToggle.onValueChanged.RemoveListener(OnToggleStateChanged);
    }

    private void Update() => TickScaleLerp(Time.unscaledDeltaTime);

    public void ApplyInstantState(bool isOn)
    {
        if (slideCoroutine != null) { StopCoroutine(slideCoroutine); slideCoroutine = null; }
        if (knobRect != null)
        {
            Vector2 pos = knobRect.anchoredPosition;
            pos.x = isOn ? onPositionX : offPositionX;
            knobRect.anchoredPosition = pos;
        }
        if (slotImage != null) slotImage.color = isOn ? onColor : offColor;
    }

    private void OnToggleStateChanged(bool isOn)
    {
        if (slideCoroutine != null) StopCoroutine(slideCoroutine);
        slideCoroutine = StartCoroutine(SlideKnobRoutine(isOn));
        PlayToggleSound(isOn);
        TriggerKnobPunch();
    }

    public void OnPointerClick(PointerEventData eventData) { }

    protected override void OnHoverVisualChanged(bool hovered)
    {
        if (slotImage == null || targetToggle == null) return;
        Color baseCol = targetToggle.isOn ? onColor : offColor;
        slotImage.color = hovered ? (baseCol + hoverGlowAdd) : baseCol;
    }

    public void TriggerKnobPunch() => StartScalePunch(0.20f, punchScale, useDecay: true);

    private IEnumerator SlideKnobRoutine(bool targetState)
    {
        if (knobRect == null) yield break;
        float startX = knobRect.anchoredPosition.x;
        float endX = targetState ? onPositionX : offPositionX;
        Color startCol = slotImage != null ? slotImage.color : offColor;
        Color endCol = targetState ? onColor : offColor;

        float elapsed = 0f;
        while (elapsed < slideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            Vector2 pos = knobRect.anchoredPosition;
            pos.x = Mathf.LerpUnclamped(startX, endX, EaseOutBack(t));
            knobRect.anchoredPosition = pos;
            if (slotImage != null) slotImage.color = Color.Lerp(startCol, endCol, t);
            yield return null;
        }

        Vector2 finalPos = knobRect.anchoredPosition;
        finalPos.x = endX;
        knobRect.anchoredPosition = finalPos;
        if (slotImage != null) slotImage.color = endCol;
        slideCoroutine = null;
    }

    private void PlayToggleSound(bool isOn)
    {
        AudioSource src = RuntimeUnityHelpers.EnsureAudioSource(gameObject);
        if (isOn)
        {
            if (toggleOnClip == null) toggleOnClip = CreateTone(520f, 784f, 0.16f);
            src.PlayOneShot(toggleOnClip, 0.7f);
        }
        else
        {
            if (toggleOffClip == null) toggleOffClip = CreateTone(680f, 440f, 0.14f);
            src.PlayOneShot(toggleOffClip, 0.6f);
        }
    }

    private static AudioClip CreateTone(float fStart, float fEnd, float dur)
    {
        int sampleRate = 44100;
        int count = (int)(sampleRate * dur);
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / sampleRate;
            float freq = Mathf.Lerp(fStart, fEnd, t / dur);
            samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 14f) * 0.45f;
        }
        var clip = AudioClip.Create("Toggle_" + fStart, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
