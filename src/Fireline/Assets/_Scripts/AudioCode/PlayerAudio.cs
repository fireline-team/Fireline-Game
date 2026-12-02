using UnityEngine;

/// <summary>
/// A player's own sounds: a cue on every axe swing, and a looping cue while the hose sprays.
/// Only decides *when*; how each sound plays (variants, volume, pitch, fades) is on its AudioCue.
/// Listens to AxeSwing and the HoseLoadout; never changes them. Put it on the Player prefab.
/// </summary>
public class PlayerAudio : MonoBehaviour
{
    [SerializeField] private AudioCue axeSwing;
    [Tooltip("A looping cue, played while the hose sprays.")]
    [SerializeField] private AudioCue hoseSpray;

    private AxeSwing _axe;
    private HoseLoadout _hoses;
    private AudioHandle _hose;

    private void Awake()
    {
        _axe = GetComponent<AxeSwing>();
        _hoses = GetComponent<HoseLoadout>();
    }

    private void OnEnable()
    {
        if (_axe != null) _axe.SwingStarted += OnSwing;
    }

    private void OnDisable()
    {
        if (_axe != null) _axe.SwingStarted -= OnSwing;
        _hose?.Stop();
        _hose = null;
    }

    private void OnSwing() => GameAudio.Play(axeSwing, transform.position);

    private void Update()
    {
        bool spraying = _hoses != null && _hoses.Current != null && _hoses.Current.IsStreamActive;
        bool playing = _hose != null && _hose.IsPlaying;
        if (spraying && !playing) _hose = GameAudio.PlayAttached(hoseSpray, transform);
        else if (!spraying && playing) { _hose.Stop(); _hose = null; }
    }
}
