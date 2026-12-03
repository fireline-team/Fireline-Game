using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays every sound in the game. Gameplay never uses this directly: it calls GameAudio, which
/// creates one of these on first use and keeps it across scene loads.
///
/// What it handles so gameplay code doesn't have to:
///  - a shared pool of AudioSources (no per-object sources to manage),
///  - each cue's limits (max overlapping copies, cooldown) and random variant/volume/pitch,
///  - distance fading on the ground plane (see PlanarAudio) and stereo pan,
///  - only the nearest looping sounds play: with 30 fires on the map, far ones are paused,
///  - the SFX and Music volume settings,
///  - adaptive music (see AdaptiveMusicPlayer).
/// </summary>
[DefaultExecutionOrder(-500)]
public class AudioManager : MonoBehaviour, IAudioService
{
    [Tooltip("Most sounds playing at once. When full, the lowest priority / oldest sound is cut.")]
    [SerializeField, Min(4)] private int maxVoices = 48;
    [Tooltip("Most looping sounds (fires, hoses) audible at once; the nearest ones win.")]
    [SerializeField, Min(1)] private int maxAudibleLoops = 10;

    private const string SfxKey = "Fireline.SfxVolume";
    private const string MusicKey = "Fireline.MusicVolume";

    /// <summary>One pooled AudioSource and what it's currently playing.</summary>
    internal sealed class Voice
    {
        internal AudioSource Source;
        internal AudioCue Cue;
        internal int Generation;           // bumps on reuse, so old handles stop working
        internal bool Active;
        internal Transform Follow;
        internal bool Following;
        internal bool HasPosition;
        internal Vector2 Position;
        internal float BaseVolume;
        internal float Multiplier = 1f;
        internal float Fade;               // 0..1, for fade in/out
        internal float FadeRate;           // per second; negative while fading out
        internal bool Stopping;
        internal float StartedAt;
        internal float Audibility;         // for ranking loops
        internal bool Culled;

        internal void BeginStop(float seconds)
        {
            if (!Active || Stopping) return;
            Stopping = true;
            FadeRate = seconds > 0f ? -1f / seconds : float.NegativeInfinity;
        }
    }

    private readonly List<Voice> _voices = new List<Voice>();
    private readonly Dictionary<AudioCue, float> _lastPlayed = new Dictionary<AudioCue, float>();
    private readonly List<Voice> _loopRanking = new List<Voice>();
    private AdaptiveMusicPlayer _music;
    private float _sfxVolume = 1f;
    private float _musicVolume = 1f;

    /// <summary>Makes the manager. Use GameAudio.Service instead of calling this yourself.</summary>
    public static AudioManager Create()
    {
        var go = new GameObject("Audio Manager");
        DontDestroyOnLoad(go);
        return go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        _sfxVolume = PlayerPrefs.GetFloat(SfxKey, 1f);
        _musicVolume = PlayerPrefs.GetFloat(MusicKey, 1f);
        _music = new AdaptiveMusicPlayer(NewSource(), NewSource());
    }

    // ------------------------------------------------------------------ IAudioService

    public float SfxVolume
    {
        get => _sfxVolume;
        set { _sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, _sfxVolume); }
    }

    public float MusicVolume
    {
        get => _musicVolume;
        set { _musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, _musicVolume); }
    }

    public AudioHandle Play(AudioCue cue, Vector2? position = null) => StartVoice(cue, position, null);

    public AudioHandle PlayAttached(AudioCue cue, Transform follow) =>
        follow != null ? StartVoice(cue, follow.position, follow) : null;

    public void PlayMusic(AdaptiveMusic music, int intensity = 0) => _music.Play(music, intensity, _musicVolume);
    public void SetMusicIntensity(int intensity) => _music.SetIntensity(intensity);
    public void StopMusic(float fadeSeconds = 1f) => _music.Stop(fadeSeconds);
    public int MusicIntensity => _music.Intensity;

    // ------------------------------------------------------------------ starting sounds

    private AudioHandle StartVoice(AudioCue cue, Vector2? position, Transform follow)
    {
        if (cue == null || !cue.HasClips) return null;
        float now = Time.unscaledTime;
        if (cue.Cooldown > 0f && _lastPlayed.TryGetValue(cue, out float last) && now - last < cue.Cooldown) return null;

        // Per-cue limit: cut the oldest copy of this cue.
        if (cue.MaxVoices > 0 && CountPlaying(cue) >= cue.MaxVoices)
            Release(Oldest(v => v.Cue == cue && !v.Stopping));

        Voice voice = FreeVoice(cue.Priority);
        if (voice == null) return null; // everything playing matters more
        AudioClip clip = cue.PickClip();
        if (clip == null) return null;

        AudioSource source = voice.Source;
        source.clip = clip;
        source.loop = cue.Loop;
        source.pitch = cue.RandomPitch();
        source.priority = 256 - cue.Priority; // Unity: lower number = more important
        source.outputAudioMixerGroup = cue.MixerGroup;
        source.panStereo = 0f;
        source.time = cue.Loop && cue.RandomStartTime ? Random.Range(0f, clip.length * 0.9f) : 0f;

        voice.Cue = cue;
        voice.Generation++;
        voice.Active = true;
        voice.Stopping = false;
        voice.Culled = false;
        voice.Follow = follow;
        voice.Following = follow != null;
        voice.HasPosition = position.HasValue;
        voice.Position = position ?? Vector2.zero;
        voice.BaseVolume = cue.RandomVolume();
        voice.Multiplier = 1f;
        voice.Fade = cue.FadeIn > 0f ? 0f : 1f;
        voice.FadeRate = cue.FadeIn > 0f ? 1f / cue.FadeIn : 0f;
        voice.StartedAt = now;
        _lastPlayed[cue] = now;

        UpdateVoice(voice, 0f);
        source.Play();
        return new AudioHandle(voice);
    }

    private int CountPlaying(AudioCue cue)
    {
        int count = 0;
        foreach (var v in _voices) if (v.Active && !v.Stopping && v.Cue == cue) count++;
        return count;
    }

    private Voice FreeVoice(int priority)
    {
        foreach (var v in _voices) if (!v.Active) return v;
        if (_voices.Count < maxVoices)
        {
            var voice = new Voice { Source = NewSource() };
            _voices.Add(voice);
            return voice;
        }
        // Full: steal the least important sound, oldest first. Only from something that matters
        // less, or an equally important one-shot; loops never steal from each other (that would
        // make fires cut each other off every frame).
        Voice victim = null;
        foreach (var v in _voices)
        {
            if (v.Cue.Priority > priority || (v.Cue.Priority == priority && v.Cue.Loop)) continue;
            if (victim == null || v.Cue.Priority < victim.Cue.Priority
                || (v.Cue.Priority == victim.Cue.Priority && v.StartedAt < victim.StartedAt))
                victim = v;
        }
        if (victim == null) return null;
        Release(victim);
        return victim;
    }

    private Voice Oldest(System.Predicate<Voice> match)
    {
        Voice oldest = null;
        foreach (var v in _voices)
            if (v.Active && match(v) && (oldest == null || v.StartedAt < oldest.StartedAt)) oldest = v;
        return oldest;
    }

    private void Release(Voice voice)
    {
        if (voice == null || !voice.Active) return;
        voice.Source.Stop();
        voice.Source.clip = null;
        voice.Active = false;
        voice.Follow = null;
        voice.Generation++;
    }

    private AudioSource NewSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // positioned by PlanarAudio, not Unity's 3D falloff
        return source;
    }

    // ------------------------------------------------------------------ every frame

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _loopRanking.Clear();

        foreach (var voice in _voices)
        {
            if (!voice.Active) continue;
            if (voice.Following && voice.Follow == null) voice.BeginStop(0.1f); // owner destroyed
            if (!voice.Cue.Loop && !voice.Source.isPlaying && !voice.Culled)
            {
                Release(voice); // one-shot finished
                continue;
            }
            UpdateVoice(voice, dt);
            if (!voice.Active) continue;
            if (voice.Cue.Loop) _loopRanking.Add(voice);
        }

        CullDistantLoops();
        _music.Update(_musicVolume, dt);
    }

    private void UpdateVoice(Voice voice, float dt)
    {
        if (voice.Follow != null) voice.Position = voice.Follow.position;

        voice.Fade += voice.FadeRate * dt;
        if (voice.Fade >= 1f && voice.FadeRate > 0f) { voice.Fade = 1f; voice.FadeRate = 0f; }
        if (voice.Stopping && (voice.Fade <= 0f || float.IsNegativeInfinity(voice.FadeRate)))
        {
            Release(voice);
            return;
        }
        voice.Fade = Mathf.Clamp01(voice.Fade);

        AudioCue cue = voice.Cue;
        float distance = 1f, pan = 0f;
        if (cue.Positional && voice.HasPosition)
        {
            distance = PlanarAudio.Falloff(voice.Position, cue.FullVolumeDistance, cue.SilentDistance);
            pan = PlanarAudio.Pan(voice.Position, cue.PanWidth);
        }
        float category = cue.Category == AudioCategory.Music ? _musicVolume : _sfxVolume;
        voice.Audibility = voice.BaseVolume * voice.Multiplier * distance;
        voice.Source.volume = voice.Audibility * voice.Fade * category;
        voice.Source.panStereo = pan;
    }

    // Loops beyond the nearest few (or out of earshot) are paused, not stopped, so they pick up
    // where they were when the player comes back.
    private void CullDistantLoops()
    {
        _loopRanking.Sort((a, b) => b.Audibility.CompareTo(a.Audibility));
        for (int i = 0; i < _loopRanking.Count; i++)
        {
            Voice v = _loopRanking[i];
            bool audible = i < maxAudibleLoops && v.Audibility > 0.001f;
            if (!audible && !v.Culled)
            {
                v.Source.Pause();
                v.Culled = true;
            }
            else if (audible && v.Culled)
            {
                v.Source.UnPause();
                v.Culled = false;
            }
        }
    }
}
