using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Interactive slider bar glow breathing and tactile handle scaling.
/// </summary>
public class SettingsBarAnimator : UIInteractiveButtonAnimator
{
    [Header("Slider References")]
    [SerializeField] private Slider targetSlider;
    [SerializeField] private Image fillImage;
    [SerializeField] private RectTransform handleRect;

    [Header("Bar Glow Breathing")]
    [SerializeField] private bool enableGlowBreathing = true;
    [SerializeField] private float glowSpeed = 2.2f;
    [SerializeField] private float glowMin = 0.88f;
    [SerializeField] private float glowMax = 1.12f;

    private Color originalFillColor = Color.white;

    public SettingsBarAnimator()
    {
        hoverScale = 1.20f;
        pressScale = 1.30f;
        animSpeed = 12f;
    }

    protected override Transform ScaledTarget => handleRect;
    protected override bool RequireLeftButton => false;

    private void Awake()
    {
        if (targetSlider == null) targetSlider = GetComponent<Slider>();
        if (fillImage == null && targetSlider != null && targetSlider.fillRect != null)
            fillImage = targetSlider.fillRect.GetComponent<Image>();
        if (handleRect == null && targetSlider != null && targetSlider.handleRect != null)
            handleRect = targetSlider.handleRect;
        CacheBaseScale();
        if (fillImage != null) originalFillColor = fillImage.color;
    }

    private void Update()
    {
        TickScaleLerp(Time.unscaledDeltaTime);
        if (!enableGlowBreathing || fillImage == null) return;

        float pulse = Mathf.Lerp(glowMin, glowMax, (Mathf.Sin(Time.unscaledTime * glowSpeed * Mathf.PI * 2f) + 1f) * 0.5f);
        if (isHovered || isPressed) pulse *= 1.15f;
        fillImage.color = new Color(
            Mathf.Clamp01(originalFillColor.r * pulse),
            Mathf.Clamp01(originalFillColor.g * pulse),
            Mathf.Clamp01(originalFillColor.b * pulse),
            originalFillColor.a);
    }

    public void TriggerKnobPunch() => StartScalePunch(0.18f, 1.28f, useDecay: false);
}
