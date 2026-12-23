using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;
using Outback.Api.Features.WorkOrders;

namespace Outback.Api.Features.Hse;

public record IncidentInput(Guid FieldId, Guid? WellId, IncidentType Type, IncidentSeverity Severity, string Title, string Description,
    DateTimeOffset OccurredAt, bool LostTime, bool Recordable, double? SpillVolumeKl);
public record IncidentRow(Guid Id, string Reference, string Title, IncidentType Type, IncidentSeverity Severity, IncidentStatus Status,
    string FieldCode, string? WellCode, DateTimeOffset OccurredAt, bool LostTime, bool Recordable, string ReportedBy, string? Investigator);
public record IncidentDetail(IncidentRow Incident, string Description, double? SpillVolumeKl, string? RootCause, string? Actions, HistoryView[] History, ActionView[] ActionsAllowed);
public record MonthCount(DateOnly Month, int Incidents, int NearMisses, int Recordables);
public record HseSummary(int DaysSinceLostTime, double Trifr, double Ltifr, int OpenIncidents, int NearMisses12m, double SpilledKl12m,
    Dictionary<IncidentType, int> ByType, MonthCount[] Months);

public static class HseEndpoints
{
    public static string Ref(int number) => $"INC-{number:D4}";

    public static readonly Step<IncidentStatus>[] Steps =
    [
        new("investigate", "Investigate", [IncidentStatus.Reported], IncidentStatus.Investigating, [Permission.InvestigateIncident]),
        new("close", "Close with findings", [IncidentStatus.Investigating], IncidentStatus.Closed, [Permission.InvestigateIncident], Tone: "success"),
    ];

    public static async Task<HseSummary> SummaryAsync(AppDb db)
    {
        var now = DateTimeOffset.UtcNow;
        var yearAgo = now.AddMonths(-12);
        var year = await db.Incidents.Where(i => i.OccurredAt >= yearAgo).ToListAsync();
        var hours = await db.Fields.SumAsync(f => f.MonthlyWorkHours) * 12;
        var lastLti = await db.Incidents.Where(i => i.LostTime).MaxAsync(i => (DateTimeOffset?)i.OccurredAt);
        var firstMonth = new DateOnly(now.Year, now.Month, 1).AddMonths(-11);
        var months = Enumerable.Range(0, 12).Select(i => firstMonth.AddMonths(i)).Select(m =>
        {
            var inMonth = year.Where(x => x.OccurredAt.Year == m.Year && x.OccurredAt.Month == m.Month).ToList();
            return new MonthCount(m, inMonth.Count(x => x.Type != IncidentType.NearMiss), inMonth.Count(x => x.Type == IncidentType.NearMiss), inMonth.Count(x => x.Recordable));
        }).ToArray();

        // Frequency rates are per million hours worked, the Australian industry convention.
        return new HseSummary(
            lastLti is null ? 365 : (int)(now - lastLti.Value).TotalDays,
            hours == 0 ? 0 : Math.Round(year.Count(i => i.Recordable) * 1_000_000 / hours, 2),
            hours == 0 ? 0 : Math.Round(year.Count(i => i.LostTime) * 1_000_000 / hours, 2),
            await db.Incidents.CountAsync(i => i.Status != IncidentStatus.Closed),
            year.Count(i => i.Type == IncidentType.NearMiss),
            Math.Round(year.Sum(i => i.SpillVolumeKl ?? 0), 2),
            Enum.GetValues<IncidentType>().ToDictionary(t => t, t => year.Count(i => i.Type == t)),
            months);
    }

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/hse").WithTags("HSE").RequireAuthorization(Permission.ViewOperations);

        g.MapGet("/summary", SummaryAsync);

        g.MapGet("/incidents", async (AppDb db, IncidentStatus? status) =>
        {
            var q = db.Incidents.AsQueryable();
            if (status is not null) q = q.Where(i => i.Status == status);
            return await Rows(q.OrderByDescending(i => i.OccurredAt));
        }).ProducesProblem(400);

        g.MapGet("/incidents/{id:guid}", async (Guid id, AppDb db, CurrentUser me) => await Detail(db, me, id)).ProducesProblem(404);

        g.MapPost("/incidents", async (IncidentInput input, AppDb db, CurrentUser me) =>
        {
            if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 140) throw AppException.Invalid("Give the incident a short title.");
            if (string.IsNullOrWhiteSpace(input.Description)) throw AppException.Invalid("Describe what happened.");
            if (input.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(5)) throw AppException.Invalid("The incident cannot be in the future.");
            if (!await db.Fields.AnyAsync(f => f.Id == input.FieldId)) throw AppException.NotFound("The field");
            if (input.WellId is { } wellId && !await db.Wells.AnyAsync(w => w.Id == wellId && w.FieldId == input.FieldId))
                throw AppException.Invalid("That well is on a different field.");
            if (input.Type == IncidentType.Spill && input.SpillVolumeKl is not > 0) throw AppException.Invalid("Enter the spilled volume in kilolitres.");

            var user = await me.GetAsync();
            var incident = new Incident
            {
                FieldId = input.FieldId, WellId = input.WellId, Type = input.Type, Severity = input.Severity, Title = input.Title.Trim(),
                Description = input.Description.Trim(), OccurredAt = input.OccurredAt, LostTime = input.LostTime,
                Recordable = input.Recordable || input.LostTime, SpillVolumeKl = input.Type == IncidentType.Spill ? input.SpillVolumeKl : null,
                ReportedById = user.Id, Status = IncidentStatus.Reported,
            };
            db.Incidents.Add(incident);
            db.Activities.Add(Workflow.Record("Incident", incident.Id, "reported", user, null));
            await db.SaveChangesAsync();
            return TypedResults.Created($"/api/hse/incidents/{incident.Id}", await Detail(db, me, incident.Id));
        }).RequireAuthorization(Permission.ReportIncident).ProducesProblem(404);

        g.MapPost("/incidents/{id:guid}/{action}", async (Guid id, string action, ActionInput input, AppDb db, CurrentUser me) =>
        {
            var incident = await db.Incidents.FindAsync(id) ?? throw AppException.NotFound("The incident");
            // The reporter may investigate their own report, so no submitter check here.
            var step = Workflow.Resolve(Steps, action, incident.Status, me, Guid.Empty, "incident", input);
            var user = await me.GetAsync();
            if (step.Action == "investigate") incident.InvestigatorId = user.Id;
            if (step.Action == "close")
            {
                if (string.IsNullOrWhiteSpace(input.RootCause) || string.IsNullOrWhiteSpace(input.Actions))
                    throw AppException.Invalid("Record the root cause and the actions taken before closing.");
                incident.RootCause = input.RootCause.Trim();
                incident.Actions = input.Actions.Trim();
            }
            incident.Status = step.To;
            incident.UpdatedAt = DateTimeOffset.UtcNow;
            db.Activities.Add(Workflow.Record("Incident", incident.Id, Workflow.Words(step.To.ToString()), user, input.Note));
            await db.SaveChangesAsync();
            return await Detail(db, me, id);
        }).WithSteps(Steps).ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<IncidentRow[]> Rows(IQueryable<Incident> q) =>
        (await q.Select(i => new
            {
                i.Id, i.Number, i.Title, i.Type, i.Severity, i.Status, FieldCode = i.Field.Code, WellCode = i.Well == null ? null : i.Well.Code,
                i.OccurredAt, i.LostTime, i.Recordable, ReportedBy = i.ReportedBy.Name, Investigator = i.Investigator == null ? null : i.Investigator.Name,
            }).ToListAsync())
            .Select(i => new IncidentRow(i.Id, Ref(i.Number), i.Title, i.Type, i.Severity, i.Status, i.FieldCode, i.WellCode, i.OccurredAt,
                i.LostTime, i.Recordable, i.ReportedBy, i.Investigator)).ToArray();

    private static async Task<IncidentDetail> Detail(AppDb db, CurrentUser me, Guid id)
    {
        var i = await db.Incidents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppException.NotFound("The incident");
        var row = (await Rows(db.Incidents.Where(x => x.Id == id))).Single();
        return new IncidentDetail(row, i.Description, i.SpillVolumeKl, i.RootCause, i.Actions,
            await WorkOrderEndpoints.History(db, "Incident", id), Workflow.Allowed(Steps, i.Status, me, Guid.Empty));
    }
}
