using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Application.Compliance.Registers;

public static class StatutoryRegisterTrigger
{
    public static bool RequiresEntry(
        RegulatoryScheduleType scheduleType,
        ControlledSubstanceType controlledSubstanceType)
        => scheduleType is RegulatoryScheduleType.ScheduleH1 or RegulatoryScheduleType.ScheduleX
            || controlledSubstanceType == ControlledSubstanceType.NdpsControlled;
}
