using UnityEngine;

/// <summary>
/// Everything the game can ask of the audio system. Gameplay talks to this (through GameAudio),
/// never to AudioManager directly, so tests can swap in a silent version and the manager can
/// change without touching gameplay code.
/// </summary>
public interface IAudioService
{
    /// <summary>Plays a cue at a spot on the ground (or unpositioned, for null). Returns a handle for loops, or null if it didn't play.</summary>
    AudioHandle Play(AudioCue cue, Vector2? position = null);

    /// <summary>Plays a cue that follows a transform, e.g. a fire's crackle or a player's hose. Stops on its own if the transform is destroyed.</summary>
    AudioHandle PlayAttached(AudioCue cue, Transform follow);

    /// <summary>Starts adaptive music at an intensity (0 = the first track). Same music again just changes intensity.</summary>
    void PlayMusic(AdaptiveMusic music, int intensity = 0);

    /// <summary>Moves the music to another intensity, switching on the next beat or bar.</summary>
    void SetMusicIntensity(int intensity);

    void StopMusic(float fadeSeconds = 1f);

    /// <summary>The current music intensity, or -1 if no music is playing.</summary>
    int MusicIntensity { get; }

    /// <summary>Player-facing volume sliders, 0 to 1. Saved between sessions.</summary>
    float SfxVolume { get; set; }
    float MusicVolume { get; set; }
}
