using UnityEngine;

/// <summary>
/// A player's own sounds: a cue on every axe swing, a cue when the axe parries something, and a
/// looping cue while the hose sprays.
///
/// Parrying several shots in one swing plays the parry sound once, not once per shot (stacked
/// copies of the same clip in the same frame just sound loud and phasey). Turn on Accent Multi
/// Parries to make that one sound a little louder and higher when it's a multi-parry.
/// Only decides *when*; how each sound plays (variants, volume, pitch, fades) is on its AudioCue.
/// Listens to AxeSwing and the HoseLoadout; never changes them. Put it on the Player prefab.
/// </summary>
public class PlayerAudio : MonoBehaviour
{
    [SerializeField] private AudioCue axeSwing;
    [Tooltip("Played on a successful parry. Once per swing, however many shots it parries.")]
    [SerializeField] private AudioCue parry;
    [Tooltip("Each extra shot parried in the same swing makes the parry sound a bit louder (up to the cue's full volume) and higher.")]
    [SerializeField] private bool accentMultiParries = true;
    [Tooltip("Pitch added per extra shot parried in one swing.")]
    [SerializeField, Range(0f, 0.3f)] private float pitchPerExtraParry = 0.06f;
    [Tooltip("A looping cue, played while the hose sprays.")]
    [SerializeField] private AudioCue hoseSpray;

    private AxeSwing _axe;
    private HoseLoadout _hoses;
    private AudioHandle _hose;
    private AudioHandle _parry;
    private int _parriesThisSwing;

    private void Awake()
    {
        _axe = GetComponent<AxeSwing>();
        _hoses = GetComponent<HoseLoadout>();
    }

    private void OnEnable()
    {
        if (_axe != null)
        {
            _axe.SwingStarted += OnSwing;
            _axe.Parried += OnParried;
        }
    }

    private void OnDisable()
    {
        if (_axe != null)
        {
            _axe.SwingStarted -= OnSwing;
            _axe.Parried -= OnParried;
        }
        _hose?.Stop();
        _hose = null;
    }

    private void OnSwing()
    {
        _parriesThisSwing = 0;
        _parry = null;
        GameAudio.Play(axeSwing, transform.position);
    }

    private void OnParried(AxeHit hit, IAxeHittable target)
    {
        _parriesThisSwing++;
        if (_parriesThisSwing == 1)
        {
            _parry = GameAudio.Play(parry, hit.Point);
            if (_parry != null && accentMultiParries) _parry.SetVolume(0.8f); // headroom for the accent
            return;
        }
        // Already playing this swing's parry: accent it instead of stacking another copy.
        if (!accentMultiParries || _parry == null || !_parry.IsPlaying) return;
        _parry.SetVolume(Mathf.Min(1f, 0.8f + 0.1f * (_parriesThisSwing - 1)));
        _parry.AddPitch(pitchPerExtraParry);
    }

    private void Update()
    {
        bool spraying = _hoses != null && _hoses.Current != null && _hoses.Current.IsStreamActive;
        bool playing = _hose != null && _hose.IsPlaying;
        if (spraying && !playing) _hose = GameAudio.PlayAttached(hoseSpray, transform);
        else if (!spraying && playing) { _hose.Stop(); _hose = null; }
    }
}