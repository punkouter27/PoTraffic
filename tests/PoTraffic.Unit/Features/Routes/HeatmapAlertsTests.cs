using FluentAssertions;
using PoTraffic.Client.Features.Routes;
using PoTraffic.Shared.DTOs.History;
using Xunit;

namespace PoTraffic.Unit.Features.Routes;

/// <summary>The heatmap's wait-15-minutes rule: flag a slot >15 min slower than the slot above or below it.</summary>
public sealed class HeatmapAlertsTests
{
    private static HeatmapCellDto Cell(int hour, int quarter, double minutes, string day = "Monday") =>
        new(day, hour, quarter, minutes * 60, 0, 5);

    [Fact]
    public void Find_FlagsSlotMoreThan15MinutesSlowerThanTheNextSlot()
    {
        // 17:00 takes 88 min, 17:15 takes 70: waiting a quarter-hour arrives 3 min sooner.
        HeatmapCellDto[] cells = [Cell(17, 0, 88), Cell(17, 1, 70)];

        var alerts = HeatmapAlerts.Find(cells);

        alerts.Should().ContainSingle();
        alerts[("Monday", 17, 0)].Should().Be(HeatmapAlert.WaitForNextSlot);
    }

    [Fact]
    public void Find_FlagsSlotMoreThan15MinutesSlowerThanThePreviousSlot()
    {
        // 16:45 takes 60 min, 17:00 takes 80: the hour spiked over the quarter before it.
        HeatmapCellDto[] cells = [Cell(16, 3, 60), Cell(17, 0, 80)];

        var alerts = HeatmapAlerts.Find(cells);

        alerts.Should().ContainSingle();
        alerts[("Monday", 17, 0)].Should().Be(HeatmapAlert.SlowerThanPreviousSlot);
    }

    [Fact]
    public void Find_IgnoresDeltasAtOrUnder15MinutesMissingNeighboursAndDayBoundaries()
    {
        HeatmapCellDto[] cells =
        [
            // Exactly 15 minutes slower: waiting 15 minutes only breaks even, so not flagged.
            Cell(8, 0, 60), Cell(8, 1, 45),
            // A bump of only 5 minutes over both neighbours is under the threshold.
            Cell(9, 0, 50), Cell(9, 1, 55), Cell(9, 2, 50),
            // 00:00 has no block above it and must not compare with Monday's 23:45.
            Cell(0, 0, 80), Cell(23, 3, 40), Cell(0, 1, 60, "Tuesday"),
            // 23:45 has no block below it and must not compare with Thursday's 00:00.
            Cell(23, 3, 80, "Wednesday"), Cell(0, 0, 40, "Thursday"),
        ];

        HeatmapAlerts.Find(cells).Should().BeEmpty();
    }
}
