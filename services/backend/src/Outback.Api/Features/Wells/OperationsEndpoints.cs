using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;
using Outback.Api.Features.Telemetry;

namespace Outback.Api.Features.Wells;

public record FieldView(Guid Id, string Code, string Name, string Basin, string State, double Lat, double Lng, int Wells);
public record WellRow(
    Guid Id, string Code, string Name, string FieldCode, string FieldName, string Basin, WellType Type, LiftType Lift, WellStatus Status,
    PumpCondition Condition, double Lat, double Lng, int DepthM, double StrokesPerMin, double OilBbl, double GasGj, double WaterKl, double WaterCutPercent);
public record ProductionPoint(DateOnly Date, double OilBbl, double GasGj, double WaterKl, double HoursOn);
public record AlarmView(Guid Id, Guid WellId, string WellCode, string FieldCode, AlarmSeverity Severity, string Message, DateTimeOffset RaisedAt, string? AcknowledgedBy, DateTimeOffset? AcknowledgedAt);
public record LinkView(Guid Id, string Reference, string Title, string Status);
public record WellDetail(WellRow Well, double StrokeLengthM, DateOnly SpudDate, ProductionPoint[] Production, AlarmView[] Alarms, LinkView[] WorkOrders, LinkView[] Permits, Diagnosis? Diagnosis);

public record Kpi(double Value, double Previous);
public record FieldSeries(string FieldCode, string FieldName, double[] OilBbl, double[] GasTj);
public record DashboardView(
    DateOnly AsOf, Kpi OilBbl, Kpi GasTj, Kpi WaterKl, Kpi WaterCutPercent, Kpi UptimePercent, double DeferredBbl,
    Dictionary<WellStatus, int> WellsByStatus, int OpenAlarms, int OpenWorkOrders, int ActivePermits, int DaysSinceLostTime,
    DateOnly[] Dates, FieldSeries[] Trend, AlarmView[] Alarms, WellRow[] Wells);

public static class OperationsEndpoints
{
    /// <summary>Enums are stored as text, which would sort "Medium" before "Critical". This ranks them in SQL.</summary>
    private static readonly Expression<Func<Alarm, int>> SeverityRank = a =>
        a.Severity == AlarmSeverity.Critical ? 3 : a.Severity == AlarmSeverity.High ? 2 : a.Severity == AlarmSeverity.Medium ? 1 : 0;

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("Operations").RequireAuthorization(Permission.ViewOperations);

        g.MapGet("/fields", async (AppDb db) =>
            await db.Fields.OrderBy(f => f.Code)
                .Select(f => new FieldView(f.Id, f.Code, f.Name, f.Basin, f.State, f.Lat, f.Lng, f.Wells.Count)).ToListAsync());

        g.MapGet("/wells", async (AppDb db) => await WellRows(db));

        g.MapGet("/wells/{id:guid}", async (Guid id, AppDb db) =>
        {
            var well = await db.Wells.Include(w => w.Field).FirstOrDefaultAsync(w => w.Id == id) ?? throw AppException.NotFound("The well");
            var row = (await WellRows(db, id)).Single();
            var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60));
            var production = await db.Production.Where(p => p.WellId == id && p.Date >= since).OrderBy(p => p.Date)
                .Select(p => new ProductionPoint(p.Date, p.OilBbl, p.GasGj, p.WaterKl, p.HoursOn)).ToArrayAsync();
            var alarms = await AlarmViews(db.Alarms.Where(a => a.WellId == id).OrderByDescending(a => a.RaisedAt).Take(10));
            var workOrders = await db.WorkOrders.Where(w => w.WellId == id).OrderByDescending(w => w.CreatedAt).Take(10)
                .Select(w => new { w.Id, w.Number, w.Title, w.Status }).ToListAsync();
            var permits = await db.Permits.Where(p => p.WellId == id).OrderByDescending(p => p.CreatedAt).Take(10)
                .Select(p => new { p.Id, p.Number, p.Type, p.Status }).ToListAsync();
            return new WellDetail(row, well.StrokeLengthM, well.SpudDate, production, alarms,
                workOrders.Select(w => new LinkView(w.Id, WorkOrders.WorkOrderEndpoints.Ref(w.Number), w.Title, w.Status.ToString())).ToArray(),
                permits.Select(p => new LinkView(p.Id, Permits.PermitEndpoints.Ref(p.Number), Workflow.Words(p.Type.ToString()), p.Status.ToString())).ToArray(),
                well.Lift == LiftType.RodPump ? DynaCard.Diagnose(well) : null);
        }).ProducesProblem(404);

        g.MapGet("/wells/{id:guid}/dynacard", async (Guid id, AppDb db) =>
        {
            var well = await db.Wells.FindAsync(id) ?? throw AppException.NotFound("The well");
            if (well.Lift != LiftType.RodPump) throw AppException.Invalid("Only rod pump wells have a dynamometer card.");
            return DynaCard.For(well);
        }).ProducesProblem(400).ProducesProblem(404);

        g.MapGet("/telemetry", (TelemetryState state) => state.Latest.Values.OrderBy(r => r.Code));

        g.MapGet("/alarms", async (AppDb db, bool? open) =>
        {
            var q = db.Alarms.AsQueryable();
            if (open == true) q = q.Where(a => a.AcknowledgedAt == null);
            return await AlarmViews(q.OrderBy(a => a.AcknowledgedAt != null).ThenByDescending(SeverityRank).ThenByDescending(a => a.RaisedAt).Take(100));
        }).ProducesProblem(400);

        g.MapPost("/alarms/{id:guid}/acknowledge", async (Guid id, AppDb db, CurrentUser me) =>
        {
            var alarm = await db.Alarms.FindAsync(id) ?? throw AppException.NotFound("The alarm");
            if (alarm.AcknowledgedAt is not null) throw AppException.Conflict("Someone has already acknowledged this alarm.");
            var user = await me.GetAsync();
            alarm.AcknowledgedById = user.Id;
            alarm.AcknowledgedAt = DateTimeOffset.UtcNow;
            db.Activities.Add(Workflow.Record("Alarm", alarm.Id, "acknowledged", user, alarm.Message));
            await db.SaveChangesAsync();
            return (await AlarmViews(db.Alarms.Where(a => a.Id == id))).Single();
        }).RequireAuthorization(Permission.AcknowledgeAlarms).ProducesProblem(404).ProducesProblem(409);

        g.MapGet("/dashboard", DashboardAsync);
    }

    public static async Task<DashboardView> DashboardAsync(AppDb db)
    {
        var asOf = await db.Production.MaxAsync(p => (DateOnly?)p.Date) ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var from = asOf.AddDays(-29);
        var rows = await db.Production.Where(p => p.Date >= from)
            .Select(p => new Row(p.Date, p.OilBbl, p.GasGj, p.WaterKl, p.HoursOn, p.Well.Field.Code, p.Well.Field.Name))
            .ToListAsync();
        var dates = Enumerable.Range(0, 30).Select(i => from.AddDays(i)).ToArray();

        Kpi Daily(Func<IEnumerable<Row>, double> measure)
        {
            var today = measure(rows.Where(r => r.Date == asOf));
            var week = rows.Where(r => r.Date < asOf && r.Date >= asOf.AddDays(-7)).GroupBy(r => r.Date).Select(g => measure(g)).DefaultIfEmpty(0).Average();
            return new(Math.Round(today, 1), Math.Round(week, 1));
        }

        var oil = Daily(r => r.Sum(x => x.OilBbl));
        var water = Daily(r => r.Sum(x => x.WaterKl));
        var gas = Daily(r => r.Sum(x => x.GasGj) / 1000);
        // Water cut uses kilolitres for both: one barrel is 0.159 kL.
        double Cut(IEnumerable<Row> r) { var o = r.Sum(x => x.OilBbl) * 0.159; var w = r.Sum(x => x.WaterKl); return o + w == 0 ? 0 : w / (o + w) * 100; }
        var uptime = Daily(r => r.Any() ? r.Average(x => x.HoursOn) / 24 * 100 : 0);

        var deferred = await DeferredAsync(db, asOf);

        var trend = rows.GroupBy(r => (r.Code, r.FieldName)).OrderBy(g => g.Key.Code).Select(g =>
        {
            var byDate = g.GroupBy(x => x.Date).ToDictionary(d => d.Key, d => (Oil: d.Sum(x => x.OilBbl), Gas: d.Sum(x => x.GasGj) / 1000));
            return new FieldSeries(g.Key.Code, g.Key.FieldName,
                dates.Select(d => Math.Round(byDate.GetValueOrDefault(d).Oil, 0)).ToArray(),
                dates.Select(d => Math.Round(byDate.GetValueOrDefault(d).Gas, 2)).ToArray());
        }).ToArray();

        var wells = await WellRows(db);
        var lastLti = await db.Incidents.Where(i => i.LostTime).MaxAsync(i => (DateTimeOffset?)i.OccurredAt);

        return new DashboardView(asOf, oil, gas, water,
            new(Math.Round(Cut(rows.Where(r => r.Date == asOf)), 1), Math.Round(Cut(rows.Where(r => r.Date < asOf && r.Date >= asOf.AddDays(-7))), 1)),
            uptime, Math.Round(deferred, 0),
            Enum.GetValues<WellStatus>().ToDictionary(s => s, s => wells.Count(w => w.Status == s)),
            await db.Alarms.CountAsync(a => a.AcknowledgedAt == null),
            await db.WorkOrders.CountAsync(w => w.Status != WorkOrderStatus.Completed && w.Status != WorkOrderStatus.Rejected),
            await db.Permits.CountAsync(p => p.Status == PermitStatus.Active),
            lastLti is null ? 365 : (int)(DateTimeOffset.UtcNow - lastLti.Value).TotalDays,
            dates, trend,
            await AlarmViews(db.Alarms.Where(a => a.AcknowledgedAt == null).OrderByDescending(SeverityRank).ThenByDescending(a => a.RaisedAt).Take(8)),
            wells.ToArray());
    }

    private record Row(DateOnly Date, double OilBbl, double GasGj, double WaterKl, double HoursOn, string Code, string FieldName);

    /// <summary>Oil not produced on the last day, against what each well managed on a good day this month.</summary>
    private static async Task<double> DeferredAsync(AppDb db, DateOnly asOf)
    {
        var from = asOf.AddDays(-29);
        var stats = await db.Production.Where(p => p.Date >= from)
            .GroupBy(p => p.WellId)
            .Select(g => new { Best = g.Max(p => p.OilBbl), Last = g.Where(p => p.Date == asOf).Sum(p => p.OilBbl) })
            .ToListAsync();
        return stats.Sum(s => Math.Max(0, s.Best * 0.92 - s.Last));
    }

    public static async Task<List<WellRow>> WellRows(AppDb db, Guid? only = null)
    {
        var asOf = await db.Production.MaxAsync(p => (DateOnly?)p.Date);
        var q = db.Wells.AsQueryable();
        if (only is not null) q = q.Where(w => w.Id == only);
        var wells = await q.OrderBy(w => w.Code).Select(w => new
        {
            w.Id, w.Code, w.Name, FieldCode = w.Field.Code, FieldName = w.Field.Name, w.Field.Basin, w.Type, w.Lift, w.Status, w.Condition,
            w.Lat, w.Lng, w.DepthM, w.StrokesPerMin,
            Last = db.Production.Where(p => p.WellId == w.Id && p.Date == asOf).Select(p => new { p.OilBbl, p.GasGj, p.WaterKl }).FirstOrDefault(),
        }).ToListAsync();
        return wells.Select(w =>
        {
            double oil = w.Last?.OilBbl ?? 0, gas = w.Last?.GasGj ?? 0, water = w.Last?.WaterKl ?? 0;
            var cut = oil * 0.159 + water == 0 ? 0 : water / (oil * 0.159 + water) * 100;
            return new WellRow(w.Id, w.Code, w.Name, w.FieldCode, w.FieldName, w.Basin, w.Type, w.Lift, w.Status, w.Condition, w.Lat, w.Lng,
                w.DepthM, w.StrokesPerMin, Math.Round(oil, 1), Math.Round(gas, 1), Math.Round(water, 1), Math.Round(cut, 1));
        }).ToList();
    }

    public static async Task<AlarmView[]> AlarmViews(IQueryable<Alarm> q) =>
        await q.Select(a => new AlarmView(a.Id, a.WellId, a.Well.Code, a.Well.Field.Code, a.Severity, a.Message, a.RaisedAt,
            a.AcknowledgedBy == null ? null : a.AcknowledgedBy.Name, a.AcknowledgedAt)).ToArrayAsync();
}
