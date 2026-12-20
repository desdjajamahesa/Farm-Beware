using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared visual base for percentage-based vital bars (hunger, thirst) with low-threshold warning pulse.
/// Keeps concrete subclass serialized fields and GUIDs intact for scene/prefab compatibility.
/// </summary>
public abstract class PlayerVitalBarUIBase : MonoBehaviour
{
    [Header("Core References")]
    [SerializeField] protected PlayerStats playerStats;
    [SerializeField] protected Image fillImage;
    [SerializeField] protected Image iconImage;
    [SerializeField] protected GameObject warningIndicator;

    [Header("Color & Styling")]
    [SerializeField] protected Color normalColor = Color.white;
    [SerializeField] protected Color warningColor = new Color(0.95f, 0.15f, 0.15f, 1f);
    [SerializeField] [Range(0.05f, 0.3f)] protected float warningThresholdPercent = 0.15f;

    private Coroutine warningCoroutine;
    private Graphic cachedWarningGraphic;

    protected abstract Slider VitalSlider { get; set; }
    protected abstract TMP_Text VitalText { get; set; }
    protected abstract void Subscribe(PlayerStats stats);
    protected abstract void Unsubscribe(PlayerStats stats);
    protected abstract (float current, float max) ReadValue(PlayerStats stats);

    private void Awake()
    {
        if (VitalSlider == null)
        {
            Slider slider = GetComponent<Slider>();
            VitalSlider = slider != null ? slider : GetComponentInChildren<Slider>();
        }

        if (VitalText == null)
            VitalText = GetComponentInChildren<TMP_Text>(true);

        if (fillImage == null && VitalSlider != null && VitalSlider.fillRect != null)
            fillImage = VitalSlider.fillRect.GetComponent<Image>();

        if (warningIndicator == null)
        {
            Transform warnTf = transform.Find("WarningIndicator");
            if (warnTf == null) warnTf = transform.Find("WarningIcon");
            if (warnTf != null) warningIndicator = warnTf.gameObject;
        }

        if (warningIndicator != null)
            cachedWarningGraphic = warningIndicator.GetComponent<Graphic>();
    }

    private void Start()
    {
        EnsurePlayerStatsBound();
        RefreshFromStats();
    }

    private void OnEnable()
    {
        EnsurePlayerStatsBound();
        if (playerStats != null)
        {
            Subscribe(playerStats);
            RefreshFromStats();
        }
    }

    private void OnDisable()
    {
        if (playerStats != null) Unsubscribe(playerStats);
        StopWarningPulse();
    }

    private void EnsurePlayerStatsBound()
    {
        if (playerStats == null)
            playerStats = FindFirstObjectByType<PlayerStats>();
    }

    private void RefreshFromStats()
    {
        if (playerStats == null) return;
        var (current, max) = ReadValue(playerStats);
        UpdateVitalVisual(current, max);
    }

    protected void UpdateVitalVisual(float current, float max)
    {
        if (VitalSlider != null)
        {
            VitalSlider.maxValue = max;
            VitalSlider.value = current;
        }

        float pct = max > 0f ? (current / max) : 0f;
        if (VitalText != null)
            VitalText.text = $"{Mathf.RoundToInt(pct * 100f)}%";

        bool isCritical = current <= 0.01f;
        if (pct <= warningThresholdPercent || isCritical)
        {
            if (warningIndicator != null) warningIndicator.SetActive(true);
            if (warningCoroutine == null && isActiveAndEnabled)
                warningCoroutine = StartCoroutine(WarningPulseRoutine());
        }
        else
        {
            if (warningIndicator != null) warningIndicator.SetActive(false);
            StopWarningPulse();
            if (fillImage != null) fillImage.color = normalColor;
        }
    }

    private void StopWarningPulse()
    {
        if (warningCoroutine == null) return;
        StopCoroutine(warningCoroutine);
        warningCoroutine = null;
    }

    private IEnumerator WarningPulseRoutine()
    {
        while (true)
        {
            float pingPong = Mathf.PingPong(Time.time * 4f, 1f);
            if (fillImage != null)
                fillImage.color = Color.Lerp(normalColor, warningColor, pingPong);
            if (cachedWarningGraphic != null)
                cachedWarningGraphic.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.3f, 1f, pingPong));
            yield return null;
        }
    }
}
