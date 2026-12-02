using UnityEngine;
using UnityEngine.Audio;

/// <summary>Which volume slider a sound belongs to.</summary>
public enum AudioCategory { Sfx, Music }

/// <summary>
/// One sound, as designers think of it: "axe swing", "big fire". Holds the clip variants and
/// how to play them (volume and pitch ranges, looping, how many can overlap, how far it carries).
/// Gameplay code only says "play this cue"; all tuning happens on the asset.
/// Create > Fireline > Audio > Audio Cue.
/// </summary>
[CreateAssetMenu(fileName = "AudioCue", menuName = "Fireline/Audio/Audio Cue")]
public class AudioCue : ScriptableObject
{
    [Tooltip("Variants. One is picked at random each play, never the same one twice in a row.")]
    [SerializeField] private AudioClip[] clips = new AudioClip[0];

    [Header("Volume & Pitch (randomized per play)")]
    [SerializeField, Range(0f, 1f)] private float volumeMin = 0.9f;
    [SerializeField, Range(0f, 1f)] private float volumeMax = 1f;
    [SerializeField, Range(0.1f, 3f)] private float pitchMin = 0.95f;
    [SerializeField, Range(0.1f, 3f)] private float pitchMax = 1.05f;

    [Header("Looping")]
    [Tooltip("Keeps playing until stopped (hose, fire crackle).")]
    [SerializeField] private bool loop;
    [Tooltip("Loops start at a random point, so several copies don't play in sync.")]
    [SerializeField] private bool randomStartTime = true;
    [Tooltip("Seconds to fade in when started, and out when stopped.")]
    [SerializeField, Min(0f)] private float fadeIn = 0.05f;
    [SerializeField, Min(0f)] private float fadeOut = 0.15f;

    [Header("Limits")]
    [Tooltip("Most copies playing at once. The oldest is cut for a new one. 0 = no limit.")]
    [SerializeField, Min(0)] private int maxVoices = 4;
    [Tooltip("Ignores plays closer together than this, in seconds (stops stacking on the same frame).")]
    [SerializeField, Min(0f)] private float cooldown = 0.03f;
    [Tooltip("Higher wins when the game runs out of voices.")]
    [SerializeField, Range(0, 256)] private int priority = 128;

    [Header("Distance")]
    [Tooltip("Fade with distance from the center of the view. Off = same volume everywhere (UI, music).")]
    [SerializeField] private bool positional = true;
    [Tooltip("Full volume within this many world units of the view center.")]
    [SerializeField, Min(0f)] private float fullVolumeDistance = 6f;
    [Tooltip("Silent beyond this many world units.")]
    [SerializeField, Min(0.1f)] private float silentDistance = 18f;
    [Tooltip("Sideways distance from the view center that counts as fully left or right.")]
    [SerializeField, Min(0.1f)] private float panWidth = 12f;

    [Header("Routing")]
    [SerializeField] private AudioCategory category = AudioCategory.Sfx;
    [Tooltip("Optional AudioMixer group, for effects or ducking later.")]
    [SerializeField] private AudioMixerGroup mixerGroup;

    [System.NonSerialized] private int _lastClip = -1;

    public bool Loop => loop;
    public bool RandomStartTime => randomStartTime;
    public float FadeIn => fadeIn;
    public float FadeOut => fadeOut;
    public int MaxVoices => maxVoices;
    public float Cooldown => cooldown;
    public int Priority => priority;
    public bool Positional => positional;
    public float FullVolumeDistance => fullVolumeDistance;
    public float SilentDistance => silentDistance;
    public float PanWidth => panWidth;
    public AudioCategory Category => category;
    public AudioMixerGroup MixerGroup => mixerGroup;
    public bool HasClips => clips != null && clips.Length > 0;

    /// <summary>A random variant, avoiding an immediate repeat. Null if there are no clips.</summary>
    public AudioClip PickClip()
    {
        if (!HasClips) return null;
        if (clips.Length == 1) return clips[0];
        int index = Random.Range(0, clips.Length - 1);
        if (index >= _lastClip && _lastClip >= 0) index++; // skip the last one played
        _lastClip = index;
        return clips[index];
    }

    public float RandomVolume() => Random.Range(Mathf.Min(volumeMin, volumeMax), Mathf.Max(volumeMin, volumeMax));
    public float RandomPitch() => Random.Range(Mathf.Min(pitchMin, pitchMax), Mathf.Max(pitchMin, pitchMax));
}