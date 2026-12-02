using UnityEngine;

/// <summary>
/// Plays a level's adaptive music and follows MissionIntensity: calm, pressure and critical
/// pick the first, second and third track of the AdaptiveMusic. Only listens; the intensity
/// rules live in MissionIntensity and the stitching rules on the AdaptiveMusic asset.
/// Put it next to MissionIntensity on the mission object.
/// </summary>
[RequireComponent(typeof(MissionIntensity))]
public class MissionMusic : MonoBehaviour
{
    [SerializeField] private AdaptiveMusic music;

    private MissionIntensity _intensity;

    private void Awake() => _intensity = GetComponent<MissionIntensity>();

    private void OnEnable() => _intensity.Changed += OnIntensityChanged;
    private void OnDisable() => _intensity.Changed -= OnIntensityChanged;

    // Same music as before (e.g. after a scene reset) just continues, at this scene's intensity.
    private void Start()
    {
        if (music != null) GameAudio.Service.PlayMusic(music, _intensity.Level);
    }

    private void OnIntensityChanged(int level)
    {
        if (music != null) GameAudio.Service.SetMusicIntensity(level);
    }
}
