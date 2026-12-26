namespace Chandanala.ERP.Application.Compliance.Registers;

public interface IStatutoryRegisterQueryService
{
    Task<IReadOnlyList<ScheduleH1RegisterRow>> GetScheduleH1EntriesAsync(
        StatutoryRegisterFilter filter,
        CancellationToken ct = default);

    Task<IReadOnlyList<ScheduleXRecordRow>> GetScheduleXEntriesAsync(
        StatutoryRegisterFilter filter,
        CancellationToken ct = default);

    string ExportScheduleH1Csv(IReadOnlyList<ScheduleH1RegisterRow> rows);

    string ExportScheduleXCsv(IReadOnlyList<ScheduleXRecordRow> rows);
}
