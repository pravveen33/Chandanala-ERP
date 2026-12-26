using Chandanala.ERP.Application.Compliance.Dispensing;
using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Application.Tests.Compliance;

public sealed class MedicineScheduleMapperTests
{
    [Theory]
    [InlineData("H", RegulatoryScheduleType.ScheduleH)]
    [InlineData("Schedule H", RegulatoryScheduleType.ScheduleH)]
    [InlineData("H1", RegulatoryScheduleType.ScheduleH1)]
    [InlineData("Schedule H1", RegulatoryScheduleType.ScheduleH1)]
    [InlineData("X", RegulatoryScheduleType.ScheduleX)]
    [InlineData("G", RegulatoryScheduleType.ScheduleG)]
    [InlineData("C", RegulatoryScheduleType.ScheduleC)]
    [InlineData("C(1)", RegulatoryScheduleType.ScheduleC1)]
    [InlineData("C1", RegulatoryScheduleType.ScheduleC1)]
    [InlineData("K", RegulatoryScheduleType.ScheduleK)]
    [InlineData("OTC", RegulatoryScheduleType.None)]
    [InlineData("", RegulatoryScheduleType.None)]
    [InlineData(null, RegulatoryScheduleType.None)]
    public void Map_MapsKnownSchedulesStrictlyAndDefaultsUnknownToNone(
        string? input,
        RegulatoryScheduleType expected)
    {
        var actual = MedicineScheduleMapper.Map(input);
        Assert.Equal(expected, actual);
    }
}
