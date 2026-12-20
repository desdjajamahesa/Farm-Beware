using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Visual listener for the player's hunger indicator.
/// </summary>
public class PlayerHungerUI : PlayerVitalBarUIBase
{
    [SerializeField] private Slider hungerSlider;
    [SerializeField] private TMP_Text hungerText;

    protected override Slider VitalSlider { get => hungerSlider; set => hungerSlider = value; }
    protected override TMP_Text VitalText { get => hungerText; set => hungerText = value; }

    private void Reset()
    {
        normalColor = new Color(0.92f, 0.42f, 0.05f, 1f);
    }

    protected override void Subscribe(PlayerStats stats) => stats.OnHungerChanged += UpdateVitalVisual;
    protected override void Unsubscribe(PlayerStats stats) => stats.OnHungerChanged -= UpdateVitalVisual;
    protected override (float current, float max) ReadValue(PlayerStats stats) => (stats.currentHunger, stats.maxHunger);
}
