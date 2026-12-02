using UnityEngine;

/// <summary>
/// Plays an AdaptiveMusic and switches between its intensity tracks without breaking the beat.
/// Owned by AudioManager; gameplay asks for intensity changes through GameAudio.Service.
///
/// How a switch works: it measures where the current track is, finds the next beat or bar
/// (MusicTiming), works out where the new track should start (same position / entry point /
/// beginning), and schedules the new track on Unity's audio clock (AudioSettings.dspTime) so it
/// starts on that exact sample, then crossfades the old one out (or stops it on the next frame
/// when Crossfade is 0, which overlaps by at most a frame rather than leaving a gap).
/// </summary>
internal sealed class AdaptiveMusicPlayer
{
    // Scheduling needs a little lead time so the audio thread can start the track on the beat.
    private const double MinLead = 0.08;

    private readonly AudioSource[] _sources;
    private int _active;
    private AdaptiveMusic _music;
    private AdaptiveMusic.Track _track;
    private int _intensity = -1;

    // A switch that has been scheduled but not finished yet.
    private bool _pending;
    private double _switchAt;
    private AdaptiveMusic.Track _pendingTrack;

    private bool _stopping;
    private float _stopRate;
    private float _masterFade = 1f;

    public int Intensity => _music != null ? _intensity : -1;

    private AudioSource Current => _sources[_active];
    private AudioSource Next => _sources[1 - _active];

    public AdaptiveMusicPlayer(AudioSource a, AudioSource b)
    {
        _sources = new[] { a, b };
        foreach (var s in _sources) s.loop = true;
    }

    public void Play(AdaptiveMusic music, int intensity, float volumeSetting)
    {
        if (music == null) return;
        if (music == _music && !_stopping && Current.isPlaying)
        {
            SetIntensity(intensity);
            return;
        }
        StopNow();
        _music = music;
        _intensity = Mathf.Max(0, intensity);
        _track = music.TrackFor(_intensity);
        if (_track == null) return;

        AudioSource source = Current;
        Configure(source, _track);
        source.time = 0f;
        source.volume = Volume(_track, volumeSetting);
        source.Play();
        _masterFade = 1f;
        _stopping = false;
    }

    public void SetIntensity(int intensity)
    {
        if (_music == null || _stopping) return;
        intensity = Mathf.Max(0, intensity);
        AdaptiveMusic.Track target = _music.TrackFor(intensity);
        _intensity = intensity;
        if (target == null) return;

        // Already there (or already on the way there): nothing to do.
        if (_pending ? target == _pendingTrack : target == _track)
            return;
        if (_pending) CancelPending();
        if (target == _track) return; // changed our mind back before the switch happened

        AudioSource current = Current;
        if (!current.isPlaying || current.clip == null)
        {
            _track = target;
            Configure(current, target);
            current.time = 0f;
            current.Play();
            return;
        }

        double position = (double)current.timeSamples / current.clip.frequency;
        double wait = MusicTiming.TimeUntilSwitch(position, _music.Bpm, _music.BeatsPerBar, _music.FirstBeatOffset,
                                                  _music.SwitchOn, MinLead);
        double switchPosition = (position + wait) % current.clip.length; // where the old track will be
        double start = MusicTiming.StartOffset(switchPosition, target.clip.length, target.entryPoints, _music.StartFrom);

        AudioSource next = Next;
        Configure(next, target);
        next.timeSamples = Mathf.Clamp((int)(start * target.clip.frequency), 0, target.clip.samples - 1);
        next.volume = _music.Crossfade > 0f ? 0f : current.volume;
        _switchAt = AudioSettings.dspTime + wait;
        next.PlayScheduled(_switchAt); // starts on the exact sample of the beat

        _pending = true;
        _pendingTrack = target;
    }

    public void Stop(float fadeSeconds)
    {
        if (_music == null) return;
        if (_pending) CancelPending();
        _stopping = true;
        _stopRate = fadeSeconds > 0f ? 1f / fadeSeconds : float.PositiveInfinity;
    }

    public void Update(float volumeSetting, float dt)
    {
        if (_music == null) return;

        if (_stopping)
        {
            _masterFade = float.IsPositiveInfinity(_stopRate) ? 0f : Mathf.MoveTowards(_masterFade, 0f, _stopRate * dt);
            if (_masterFade <= 0f)
            {
                StopNow();
                return;
            }
        }

        float currentVolume = Volume(_track, volumeSetting);
        if (_pending && AudioSettings.dspTime >= _switchAt)
        {
            float targetVolume = Volume(_pendingTrack, volumeSetting);
            float t = _music.Crossfade > 0f ? (float)((AudioSettings.dspTime - _switchAt) / _music.Crossfade) : 1f;
            if (t >= 1f)
            {
                // Switch complete: the new track becomes current.
                Current.Stop();
                _active = 1 - _active;
                _track = _pendingTrack;
                _pending = false;
                _pendingTrack = null;
                Current.volume = targetVolume;
            }
            else
            {
                Next.volume = targetVolume * t;
                Current.volume = currentVolume * (1f - t);
            }
            return;
        }
        Current.volume = currentVolume;
    }

    private float Volume(AdaptiveMusic.Track track, float volumeSetting) =>
        (track != null ? track.volume : 1f) * _music.Volume * volumeSetting * _masterFade;

    private void Configure(AudioSource source, AdaptiveMusic.Track track)
    {
        source.clip = track.clip;
        source.loop = true;
        source.outputAudioMixerGroup = _music.MixerGroup;
    }

    private void CancelPending()
    {
        Next.Stop();
        _pending = false;
        _pendingTrack = null;
    }

    private void StopNow()
    {
        foreach (var s in _sources) s.Stop();
        _pending = false;
        _pendingTrack = null;
        _stopping = false;
        _music = null;
        _track = null;
        _intensity = -1;
        _masterFade = 1f;
    }
}
