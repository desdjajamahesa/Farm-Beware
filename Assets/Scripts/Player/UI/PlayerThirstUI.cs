using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Visual listener for the player's thirst indicator.
/// </summary>
public class PlayerThirstUI : PlayerVitalBarUIBase
{
    [SerializeField] private Slider thirstSlider;
    [SerializeField] private TMP_Text thirstText;

    protected override Slider VitalSlider { get => thirstSlider; set => thirstSlider = value; }
    protected override TMP_Text VitalText { get => thirstText; set => thirstText = value; }

    private void Reset()
    {
        normalColor = new Color(0.05f, 0.55f, 0.88f, 1f);
    }

    protected override void Subscribe(PlayerStats stats) => stats.OnThirstChanged += UpdateVitalVisual;
    protected override void Unsubscribe(PlayerStats stats) => stats.OnThirstChanged -= UpdateVitalVisual;
    protected override (float current, float max) ReadValue(PlayerStats stats) => (stats.currentThirst, stats.maxThirst);
}
