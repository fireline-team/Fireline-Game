using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// A piece of adaptive music: one track per intensity level, plus the rules for stitching
/// them together so a switch sounds intentional. Element 0 is Intensity 1 (calmest).
/// Create > Fireline > Audio > Adaptive Music.
///
/// Switches wait for the next beat or bar (set BPM and Beats Per Bar to match the tracks),
/// then the new track comes in at the right spot:
///  - Same Position: at the same time it would be at if it had been playing all along.
///    Best when all tracks share one tempo and length (the usual way to write layered music).
///  - Next Entry Point: at the first of the track's Entry Points after that time.
///    For tracks that only line up at certain moments.
///  - Beginning: from the top.
/// </summary>
[CreateAssetMenu(fileName = "AdaptiveMusic", menuName = "Fireline/Audio/Adaptive Music")]
public class AdaptiveMusic : ScriptableObject
{
    public enum SwitchTiming { Immediately, NextBeat, NextBar }
    public enum StartPoint { SamePosition, NextEntryPoint, Beginning }

    [System.Serializable]
    public class Track
    {
        public AudioClip clip;
        [Tooltip("Seconds into this track where it's safe to come in (used by Next Entry Point). Sorted, earliest first.")]
        public float[] entryPoints = new float[0];
        [Range(0f, 1f)] public float volume = 1f;
    }

    [Tooltip("Element 0 = Intensity 1 (calm), element 1 = Intensity 2, ... Empty slots fall back to the nearest calmer track.")]
    [SerializeField] private Track[] intensities = new Track[3];

    [Header("Timing")]
    [SerializeField, Min(1f)] private float bpm = 120f;
    [SerializeField, Min(1)] private int beatsPerBar = 4;
    [Tooltip("Seconds of lead-in before the first beat (silence or pickup at the start of the files).")]
    [SerializeField, Min(0f)] private float firstBeatOffset = 0f;
    [SerializeField] private SwitchTiming switchOn = SwitchTiming.NextBar;
    [SerializeField] private StartPoint startFrom = StartPoint.SamePosition;
    [Tooltip("Seconds the old and new tracks overlap at a switch. 0 = a hard cut exactly on the beat.")]
    [SerializeField, Min(0f)] private float crossfade = 0.1f;

    [Header("Mix")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
    [SerializeField] private AudioMixerGroup mixerGroup;

    public int LevelCount => intensities != null ? intensities.Length : 0;
    public float Bpm => bpm;
    public int BeatsPerBar => beatsPerBar;
    public float FirstBeatOffset => firstBeatOffset;
    public SwitchTiming SwitchOn => switchOn;
    public StartPoint StartFrom => startFrom;
    public float Crossfade => crossfade;
    public float Volume => volume;
    public AudioMixerGroup MixerGroup => mixerGroup;

    /// <summary>The track for an intensity, falling back to the nearest calmer one with a clip (then any).</summary>
    public Track TrackFor(int intensity)
    {
        if (LevelCount == 0) return null;
        for (int i = Mathf.Clamp(intensity, 0, LevelCount - 1); i >= 0; i--)
            if (intensities[i] != null && intensities[i].clip != null) return intensities[i];
        foreach (var track in intensities)
            if (track != null && track.clip != null) return track;
        return null;
    }
}
