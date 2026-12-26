using Chandanala.ERP.Domain.Compliance.Enums;

namespace Chandanala.ERP.Application.Compliance.Dispensing;

public static class MedicineScheduleMapper
{
    public static RegulatoryScheduleType Map(string? scheduleCodeOrName)
    {
        if (string.IsNullOrWhiteSpace(scheduleCodeOrName))
            return RegulatoryScheduleType.None;

        var normalized = scheduleCodeOrName.Trim().ToUpperInvariant();
        if (normalized.StartsWith("SCHEDULE ", StringComparison.Ordinal))
        {
            normalized = normalized["SCHEDULE ".Length..].Trim();
        }
        else if (normalized.StartsWith("SCH ", StringComparison.Ordinal))
        {
            normalized = normalized["SCH ".Length..].Trim();
        }
        else if (normalized.StartsWith("SCH.", StringComparison.Ordinal))
        {
            normalized = normalized["SCH.".Length..].Trim();
        }

        normalized = normalized
            .Replace("(", string.Empty, StringComparison.Ordinal)
            .Replace(")", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty, StringComparison.Ordinal);

        return normalized switch
        {
            "G" => RegulatoryScheduleType.ScheduleG,
            "H" => RegulatoryScheduleType.ScheduleH,
            "H1" => RegulatoryScheduleType.ScheduleH1,
            "X" => RegulatoryScheduleType.ScheduleX,
            "C" => RegulatoryScheduleType.ScheduleC,
            "C1" => RegulatoryScheduleType.ScheduleC1,
            "K" => RegulatoryScheduleType.ScheduleK,
            _ => RegulatoryScheduleType.None
        };
    }
}
