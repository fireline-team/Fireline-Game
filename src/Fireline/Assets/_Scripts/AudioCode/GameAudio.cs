using UnityEngine;

/// <summary>
/// The one entry point gameplay uses for sound: GameAudio.Play(cue, position).
/// Creates the AudioManager the first time it's needed, so no scene has to contain one.
/// Tests (or a future custom manager) can replace it by setting Service.
/// </summary>
public static class GameAudio
{
    private static IAudioService _service;

    public static IAudioService Service
    {
        get
        {
            // A destroyed manager is a "fake null" Unity object, which ?? wouldn't catch.
            if (_service == null || (_service is Object unityObject && unityObject == null))
                _service = AudioManager.Create();
            return _service;
        }
        set => _service = value;
    }

    public static AudioHandle Play(AudioCue cue, Vector2? position = null) =>
        cue != null ? Service.Play(cue, position) : null;

    public static AudioHandle PlayAttached(AudioCue cue, Transform follow) =>
        cue != null && follow != null ? Service.PlayAttached(cue, follow) : null;

    // Reset between Play Mode sessions when domain reload is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetService() => _service = null;
}
