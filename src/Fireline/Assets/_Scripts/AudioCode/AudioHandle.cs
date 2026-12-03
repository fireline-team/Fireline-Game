/// <summary>
/// Controls one playing sound, mainly loops: fade it, change its volume, stop it.
/// Safe to keep after the sound ends; calls on a finished sound do nothing.
/// </summary>
public sealed class AudioHandle
{
    private readonly AudioManager.Voice _voice;
    private readonly int _generation;

    internal AudioHandle(AudioManager.Voice voice)
    {
        _voice = voice;
        _generation = voice.Generation;
    }

    /// <summary>Still playing (or fading out)?</summary>
    public bool IsPlaying => _voice != null && _voice.Generation == _generation && _voice.Active;

    /// <summary>Extra volume multiplier on top of the cue's, 0 to 1 (e.g. a dying fire gets quieter).</summary>
    public void SetVolume(float multiplier)
    {
        if (IsPlaying) _voice.Multiplier = UnityEngine.Mathf.Clamp01(multiplier);
    }

    /// <summary>Raises (or lowers, if negative) the pitch of the playing sound.</summary>
    public void AddPitch(float amount)
    {
        if (IsPlaying) _voice.Source.pitch = UnityEngine.Mathf.Clamp(_voice.Source.pitch + amount, 0.1f, 3f);
    }

    /// <summary>Stops the sound, fading out over the cue's Fade Out (or the given seconds).</summary>
    public void Stop(float? fadeSeconds = null)
    {
        if (IsPlaying) _voice.BeginStop(fadeSeconds ?? _voice.Cue.FadeOut);
    }
}