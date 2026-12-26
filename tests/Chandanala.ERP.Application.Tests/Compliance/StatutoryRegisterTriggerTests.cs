using Chandanala.ERP.Application.Compliance.Registers;
using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Application.Tests.Compliance;

public sealed class StatutoryRegisterTriggerTests
{
    [Theory]
    [InlineData(RegulatoryScheduleType.ScheduleH1, ControlledSubstanceType.None, true)]
    [InlineData(RegulatoryScheduleType.ScheduleX, ControlledSubstanceType.None, true)]
    [InlineData(RegulatoryScheduleType.None, ControlledSubstanceType.NdpsControlled, true)]
    [InlineData(RegulatoryScheduleType.ScheduleH, ControlledSubstanceType.NdpsControlled, true)]
    [InlineData(RegulatoryScheduleType.None, ControlledSubstanceType.None, false)]
    [InlineData(RegulatoryScheduleType.ScheduleG, ControlledSubstanceType.None, false)]
    [InlineData(RegulatoryScheduleType.ScheduleH, ControlledSubstanceType.None, false)]
    [InlineData(RegulatoryScheduleType.ScheduleC, ControlledSubstanceType.None, false)]
    [InlineData(RegulatoryScheduleType.ScheduleC1, ControlledSubstanceType.None, false)]
    [InlineData(RegulatoryScheduleType.ScheduleK, ControlledSubstanceType.None, false)]
    public void RequiresEntry_ReturnsExpectedResult(
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledSubstanceType,
        bool expected)
    {
        var actual = StatutoryRegisterTrigger.RequiresEntry(scheduleType, controlledSubstanceType);

        Assert.Equal(expected, actual);
    }
}
