/// <summary>
/// The arithmetic behind adaptive music switches, kept separate (and Unity-free) so it can be
/// unit tested: when the next beat/bar is, and where the new track should start.
/// All times are in seconds on the track's own timeline.
/// </summary>
public static class MusicTiming
{
    /// <summary>
    /// How long from now until the switch should happen, given where the playing track is.
    /// Never sooner than <paramref name="minLead"/> (time needed to schedule the new track).
    /// </summary>
    public static double TimeUntilSwitch(double position, double bpm, int beatsPerBar, double firstBeatOffset,
                                         AdaptiveMusic.SwitchTiming timing, double minLead)
    {
        if (timing == AdaptiveMusic.SwitchTiming.Immediately || bpm <= 0) return minLead;
        double step = 60.0 / bpm * (timing == AdaptiveMusic.SwitchTiming.NextBar ? System.Math.Max(1, beatsPerBar) : 1);
        double sinceFirst = position - firstBeatOffset;
        double next = sinceFirst < 0
            ? firstBeatOffset
            : firstBeatOffset + System.Math.Ceiling(sinceFirst / step - 1e-9) * step;
        while (next - position < minLead) next += step; // too close to schedule: take the following one
        return next - position;
    }

    /// <summary>Where in the new track to start, given the time (on the old track) the switch happens.</summary>
    public static double StartOffset(double switchPosition, double newLength, float[] entryPoints, AdaptiveMusic.StartPoint mode)
    {
        if (newLength <= 0) return 0;
        double within = switchPosition % newLength;
        switch (mode)
        {
            case AdaptiveMusic.StartPoint.Beginning:
                return 0;
            case AdaptiveMusic.StartPoint.NextEntryPoint:
                if (entryPoints == null || entryPoints.Length == 0) return within;
                foreach (float entry in entryPoints)
                    if (entry >= within - 1e-6 && entry < newLength) return entry;
                return entryPoints[0] < newLength ? entryPoints[0] : 0; // wrap to the first entry
            default:
                return within;
        }
    }
}
