using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using FarmBeware.Core.Runtime;

/// <summary>
/// Tactile micro-animations and procedural sound feedback for settings buttons.
/// </summary>
public class SettingsButtonAnimator : UIInteractiveButtonAnimator, IPointerClickHandler
{
    public enum AudioFeedbackType { None, MusicChime, SoundTone, SFXPop, ButtonClick }

    [Header("Audio Feedback")]
    [SerializeField] private AudioFeedbackType soundType = AudioFeedbackType.ButtonClick;

    [Header("Punch Dynamics")]
    [SerializeField] private float punchScale = 1.20f;

    [Header("Active / Muted State")]
    [SerializeField] private Image targetImage;
    [SerializeField] private Color activeColor = Color.white;
    [SerializeField] private Color mutedColor = new Color(0.6f, 0.6f, 0.6f, 0.85f);

    [Header("Hover Highlight Option")]
    [SerializeField] private bool fadeOnHover;
    [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color hoverColor = new Color(1f, 0.95f, 0.7f, 0.85f);

    private Color targetColor = Color.white;
    private bool isMuted;
    private static AudioClip musicClip;
    private static AudioClip soundClip;
    private static AudioClip sfxClip;
    private static AudioClip clickClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticClips() { musicClip = null; soundClip = null; sfxClip = null; clickClip = null; }

    protected override Transform ScaledTarget => transform;

    private void Awake()
    {
        CacheBaseScale();
        if (targetImage == null) targetImage = GetComponent<Image>();
        if (targetImage != null && !fadeOnHover && activeColor == Color.white)
            activeColor = targetImage.color;
        targetColor = fadeOnHover ? idleColor : (isMuted ? mutedColor : activeColor);
        if (fadeOnHover && targetImage != null) targetImage.color = idleColor;
    }

    private void OnEnable()
    {
        transform.localScale = baseScale;
        targetScale = baseScale;
        if (fadeOnHover && targetImage != null)
        {
            targetColor = idleColor;
            targetImage.color = idleColor;
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        TickScaleLerp(dt);
        if (fadeOnHover && targetImage != null)
            targetImage.color = Color.Lerp(targetImage.color, targetColor, dt * animSpeed);
    }

    public void SetFadeOnHover(bool enable, Color idle, Color hover)
    {
        fadeOnHover = enable;
        idleColor = idle;
        hoverColor = hover;
        targetColor = isHovered ? hoverColor : idleColor;
        if (targetImage != null) targetImage.color = targetColor;
    }

    protected override void OnHoverVisualChanged(bool hovered)
    {
        if (fadeOnHover) targetColor = hovered ? hoverColor : idleColor;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        PlayAudioFeedback();
        TriggerPunchBounce();
    }

    public void TriggerPunchBounce() => StartScalePunch(0.22f, punchScale, useDecay: true);

    public void SetMutedState(bool muted)
    {
        isMuted = muted;
        if (targetImage != null) targetImage.color = muted ? mutedColor : activeColor;
    }

    public void SetAudioFeedbackType(AudioFeedbackType type) => soundType = type;

    private void PlayAudioFeedback()
    {
        if (soundType == AudioFeedbackType.None) return;
        AudioSource source = RuntimeUnityHelpers.EnsureAudioSource(gameObject);
        AudioClip clip = GetAudioClip(soundType);
        if (clip != null) source.PlayOneShot(clip, 0.65f);
    }

    private static AudioClip GetAudioClip(AudioFeedbackType type)
    {
        switch (type)
        {
            case AudioFeedbackType.MusicChime:
                return musicClip != null ? musicClip : (musicClip = CreateProceduralTone(587.33f, 880f, 0.25f));
            case AudioFeedbackType.SoundTone:
                return soundClip != null ? soundClip : (soundClip = CreateProceduralTone(523.25f, 659.25f, 0.22f));
            case AudioFeedbackType.SFXPop:
                return sfxClip != null ? sfxClip : (sfxClip = CreateProceduralPop());
            default:
                return clickClip != null ? clickClip : (clickClip = CreateProceduralPop(800f, 0.08f));
        }
    }

    private static AudioClip CreateProceduralTone(float f1, float f2, float dur)
    {
        int sampleRate = 44100;
        int count = (int)(sampleRate * dur);
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / sampleRate;
            samples[i] = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.4f) * Mathf.Exp(-t * 8f) * 0.4f;
        }
        var clip = AudioClip.Create("BtnTone_" + f1, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateProceduralPop(float freq = 650f, float dur = 0.12f)
    {
        int sampleRate = 44100;
        int count = (int)(sampleRate * dur);
        float[] samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / sampleRate;
            float pitch = freq * (1f - t / dur * 0.6f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 18f) * 0.5f;
        }
        var clip = AudioClip.Create("BtnPop_" + freq, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
