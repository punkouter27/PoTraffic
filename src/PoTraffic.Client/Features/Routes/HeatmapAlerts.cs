using PoTraffic.Shared.DTOs.History;

namespace PoTraffic.Client.Features.Routes;

/// <summary>Why a heatmap cell wears the blinking frame.</summary>
[Flags]
public enum HeatmapAlert
{
    None = 0,

    /// <summary>
    /// The next quarter-hour (the block below) is more than 15 minutes faster. Leaving now costs
    /// more than the wait, so leaving 15 minutes later actually arrives sooner.
    /// </summary>
    WaitForNextSlot = 1,

    /// <summary>
    /// The previous quarter-hour (the block above) was more than 15 minutes faster. This slot is
    /// a spike against the one before it — worth asking why.
    /// </summary>
    SlowerThanPreviousSlot = 2,
}

/// <summary>
/// The heatmap's "is it worth waiting?" rule: flag every 15-minute block that runs more than
/// 15 minutes slower than the block directly above or below it on the same weekday.
/// </summary>
public static class HeatmapAlerts
{
    /// <summary>
    /// How much slower than a neighbouring slot a cell must be to be flagged. Strictly more than
    /// the 15-minute wait itself — a smaller gap means waiting costs more time than it saves.
    /// </summary>
    public const double ThresholdSeconds = 15 * 60;

    private const int SlotsPerDay = 96;

    /// <summary>
    /// Returns the flagged cells keyed by day/hour/quarter; empty when none clear the threshold.
    /// A missing neighbour (no samples in that slot, or the day's first or last slot) is not
    /// compared, and neither is the same clock time on another weekday.
    /// </summary>
    public static Dictionary<(string Day, int Hour, int Quarter), HeatmapAlert> Find(IEnumerable<HeatmapCellDto>? cells)
    {
        Dictionary<(string Day, int Hour, int Quarter), HeatmapAlert> alerts = [];
        if (cells is null)
            return alerts;

        Dictionary<(string Day, int Hour, int Quarter), HeatmapCellDto> byKey = cells
            .GroupBy(c => (c.DayOfWeek, c.Hour, c.Quarter))
            .ToDictionary(g => g.Key, g => g.Last());

        foreach (HeatmapCellDto cell in byKey.Values)
        {
            int slot = cell.Hour * 4 + cell.Quarter;
            HeatmapAlert alert = HeatmapAlert.None;

            if (slot + 1 < SlotsPerDay
                && byKey.TryGetValue((cell.DayOfWeek, (slot + 1) / 4, (slot + 1) % 4), out HeatmapCellDto? below)
                && cell.MeanDurationSeconds - below.MeanDurationSeconds > ThresholdSeconds)
            {
                alert |= HeatmapAlert.WaitForNextSlot;
            }

            if (slot > 0
                && byKey.TryGetValue((cell.DayOfWeek, (slot - 1) / 4, (slot - 1) % 4), out HeatmapCellDto? above)
                && cell.MeanDurationSeconds - above.MeanDurationSeconds > ThresholdSeconds)
            {
                alert |= HeatmapAlert.SlowerThanPreviousSlot;
            }

            if (alert != HeatmapAlert.None)
                alerts[(cell.DayOfWeek, cell.Hour, cell.Quarter)] = alert;
        }

        return alerts;
    }
}
