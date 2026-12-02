using System;
using Fireline.Missions;
using Game.Runtime;
using UnityEngine;

/// <summary>
/// Works out how intense the mission is right now, as a level: 0 = calm, 1 = pressure,
/// 2 = critical. Anything can listen to Changed (MissionMusic picks the music track from it).
///
/// It goes up straight away when things get worse, but only comes back down after things
/// have stayed calmer for Calm Down Delay, so the music doesn't flip-flop.
/// Put it on the mission object (next to FireRescueMission) in a level scene.
/// </summary>
public class MissionIntensity : MonoBehaviour
{
    [Header("Pressure (Intensity 2) when any of these is true")]
    [Tooltip("A player is down or dead.")]
    [SerializeField] private bool playerDownedIsPressure = true;
    [Tooltip("At least this many enemies are around one player.")]
    [SerializeField, Min(1)] private int enemiesNearForPressure = 8;
    [Tooltip("The team is escorting civilians back to EVAC.")]
    [SerializeField] private bool evacuationIsPressure = true;

    [Header("Critical (Intensity 3) when any of these is true")]
    [Tooltip("More than this fraction of the team is down. 0.5 = more than half: 3 of 4, 2 of 3, 2 of 2.")]
    [SerializeField, Range(0f, 1f)] private float downedFractionForCritical = 0.5f;
    [Tooltip("At least this many enemies are around one player.")]
    [SerializeField, Min(1)] private int enemiesNearForCritical = 20;

    [Header("Tuning")]
    [Tooltip("\"Around a player\" means within this many world units.")]
    [SerializeField, Min(0.5f)] private float nearRadius = 7f;
    [Tooltip("Seconds things must stay calmer before the level drops.")]
    [SerializeField, Min(0f)] private float calmDownDelay = 6f;
    [Tooltip("Seconds between checks.")]
    [SerializeField, Min(0.02f)] private float checkInterval = 0.25f;

    public const int Calm = 0, Pressure = 1, Critical = 2;

    /// <summary>The current level: 0 calm, 1 pressure, 2 critical.</summary>
    public int Level { get; private set; }

    /// <summary>Fired with the new level whenever it changes.</summary>
    public event Action<int> Changed;

    private FireRescueMission _mission;
    private float _nextCheck;
    private float _calmerSince = -1f;

    private void Awake() => _mission = GetComponent<FireRescueMission>();

    private void Update()
    {
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + checkInterval;

        int raw = Measure();
        if (raw > Level)
        {
            _calmerSince = -1f;
            SetLevel(raw);
        }
        else if (raw < Level)
        {
            if (_calmerSince < 0f) _calmerSince = Time.time;
            if (Time.time - _calmerSince >= calmDownDelay)
            {
                _calmerSince = -1f;
                SetLevel(raw);
            }
        }
        else
        {
            _calmerSince = -1f;
        }
    }

    /// <summary>The level the situation calls for right now, before smoothing.</summary>
    public int Measure()
    {
        int players = 0, downed = 0, mostEnemiesNear = 0;
        HordeManager horde = HordeManager.Instance;
        foreach (var player in PlayerHealth.ActivePlayers)
        {
            if (player == null || !player.isActiveAndEnabled) continue;
            players++;
            if (player.IsDowned) downed++;
            if (horde != null)
                mostEnemiesNear = Mathf.Max(mostEnemiesNear, horde.CountEnemiesWithin(player.transform.position, nearRadius));
        }

        bool critical = (players > 0 && downed > players * downedFractionForCritical)
                        || mostEnemiesNear >= enemiesNearForCritical;
        if (critical) return Critical;

        bool pressure = (playerDownedIsPressure && downed > 0)
                        || mostEnemiesNear >= enemiesNearForPressure
                        || (evacuationIsPressure && _mission != null && _mission.State == FireRescueMission.Phase.Evacuate);
        return pressure ? Pressure : Calm;
    }

    private void SetLevel(int level)
    {
        if (level == Level) return;
        Level = level;
        Changed?.Invoke(level);
    }
}
