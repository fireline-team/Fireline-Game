using Game.Runtime;
using UnityEngine;

/// <summary>
/// The crackle of a fire. Picks a looping cue that suits the fire's size, gets quieter as the
/// fire is put out, and fades away once it's extinguished. Comes back if the fire is lit again.
/// Distance fading and "only the nearest fires play" are handled by the audio system.
///
/// Put it on fire prefabs (FireZone, FireZoneLarge). Fires spawned from them, such as the ones
/// fire-starter enemies drop, get it automatically.
/// </summary>
[RequireComponent(typeof(FireZone))]
public class FireZoneAudio : MonoBehaviour
{
    [Header("Loops by size")]
    [Tooltip("Fires smaller than Small Below (largest side, in world units).")]
    [SerializeField] private AudioCue smallFire;
    [SerializeField] private AudioCue mediumFire;
    [Tooltip("Fires at least Large From across.")]
    [SerializeField] private AudioCue largeFire;
    [SerializeField, Min(0f)] private float smallBelow = 1.5f;
    [SerializeField, Min(0f)] private float largeFrom = 4f;

    [Tooltip("Volume when the fire is nearly out, as a fraction of full.")]
    [SerializeField, Range(0f, 1f)] private float quietestWhenWeak = 0.35f;

    private FireZone _fire;
    private AudioCue _cue;
    private AudioHandle _loop;

    private void Awake() => _fire = GetComponent<FireZone>();

    private void Start()
    {
        // Size is read in Start so runtime scaling (e.g. small dropped fires) is included.
        var area = GetComponent<Collider2D>();
        float size = area != null ? Mathf.Max(area.bounds.size.x, area.bounds.size.y) : transform.lossyScale.x;
        _cue = size < smallBelow ? Pick(smallFire, mediumFire, largeFire)
             : size >= largeFrom ? Pick(largeFire, mediumFire, smallFire)
             : Pick(mediumFire, smallFire, largeFire);
    }

    private void Update()
    {
        bool playing = _loop != null && _loop.IsPlaying;
        if (_fire.IsBurning)
        {
            if (!playing) _loop = GameAudio.PlayAttached(_cue, transform);
            _loop?.SetVolume(Mathf.Lerp(quietestWhenWeak, 1f, _fire.Intensity));
        }
        else if (playing)
        {
            _loop.Stop();
            _loop = null;
        }
    }

    private void OnDisable()
    {
        _loop?.Stop();
        _loop = null;
    }

    private static AudioCue Pick(AudioCue first, AudioCue second, AudioCue third) =>
        first != null ? first : second != null ? second : third;
}
