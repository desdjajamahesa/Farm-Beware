using FarmBeware.Core.Runtime;
using UnityEngine;

/// <summary>
/// Lightweight audio feedback for kitchen stations (Sink / Stove).
/// Purely visual/audio: subscribes to OnProcessCompleted -> procedural "pop" sound
/// (AudioClip.Create, asset-free). Cooldown prevents double sound when 2 slots
/// finish nearly simultaneously. Reusable by future features as well.
/// </summary>
public class KitchenStationSoundFx : MonoBehaviour
{
    [Tooltip("Stasiun yang dipantau (Sink / Kompor). Jika kosong, memakai komponen sendiri.")]
    [SerializeField] private KitchenStation station;

    [Tooltip("Volume suara selesai.")]
    [SerializeField] private float soundVolume = 0.8f;

    [Tooltip("Jeda minimum antar bunyi agar 2 slot yang selesai bersamaan tidak dobel.")]
    [SerializeField] private float soundCooldown = 0.5f;

    private AudioSource audioSource;
    private AudioClip generatedPop;
    private float lastSoundTime = -100f;

    private void OnEnable()
    {
        if (station == null)
            station = GetComponent<KitchenStation>();

        if (station == null)
            return;

        station.OnProcessCompleted += OnProcessCompleted;
    }

    private void OnDisable()
    {
        if (station == null)
            return;

        station.OnProcessCompleted -= OnProcessCompleted;
    }

    private void OnProcessCompleted(int slotIndex)
    {
        if (Time.time - lastSoundTime < soundCooldown || soundVolume <= 0f)
            return;

        lastSoundTime = Time.time;

        Debug.Log("[KitchenStationSoundFx] " + gameObject.name + ": slot " + slotIndex + " selesai, bunyi diputar.");

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }

        if (generatedPop == null)
            generatedPop = CreatePopClip();
        if (generatedPop != null)
            audioSource.PlayOneShot(generatedPop, soundVolume);
    }

    private static AudioClip CreatePopClip() =>
        ProceduralAudioSynth.CreatePitchSweepTone("ProgressPop", 1400f, 400f, 0.14f, 28f, 0.5f);
}