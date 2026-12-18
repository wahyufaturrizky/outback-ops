using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;
using Outback.Api.Features.Emissions;
using Outback.Api.Features.Hse;
using Outback.Api.Features.Permits;
using Outback.Api.Features.Wells;
using Outback.Api.Features.WorkOrders;

namespace Outback.Api.Features.Assistant;

/// <summary>Something the assistant may look up. <c>Label</c> is what the person sees, <c>Description</c> what the model sees.</summary>
public record AssistantTool(string Name, string Label, string Description, bool NeedsReference, string Permission, Func<string, Task<string>> Run)
{
    public JsonNode Definition() => new JsonObject
    {
        ["type"] = "function",
        ["function"] = new JsonObject
        {
            ["name"] = Name,
            ["description"] = Description,
            ["parameters"] = NeedsReference
                ? new JsonObject
                {
                    ["type"] = "object",
                    ["required"] = new JsonArray("reference"),
                    ["properties"] = new JsonObject
                    {
                        ["reference"] = new JsonObject { ["type"] = "string", ["description"] = "A well code such as GDG-02, or WO-0005, PTW-0001 or INC-0008" },
                    },
                }
                : new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() },
        },
    };
}

/// <summary>
/// What the assistant may look up. Every tool reads and none changes anything. Each one runs as the signed-in person
/// and checks their permission, so a model that is tricked into asking for too much still gets only what that person
/// could open themselves. Sorting, totals and wording of figures happen here, because language models are unreliable at them.
/// </summary>
public partial class AssistantTools
{
    private static readonly CultureInfo Au = CultureInfo.GetCultureInfo("en-AU");
    private readonly AppDb _db;
    private readonly CurrentUser _me;
    private readonly List<AssistantTool> _all;

    [GeneratedRegex(@"\b(?:WO|PTW|INC)-\d{4}\b|\b[A-Z]{3}-\d{2}\b", RegexOptions.IgnoreCase)]
    public static partial Regex Reference();

    public AssistantTools(AppDb db, CurrentUser me)
    {
        _db = db;
        _me = me;
        _all =
        [
            new("look_up", "One record", "Everything about one well, work order, permit or incident, by its code or reference.", true, Permission.ViewOperations, LookUpAsync),
            new("get_production", "Today's production", "Oil, gas and water for the last measured day against the 7-day average, uptime, deferred oil and wells by status.", false, Permission.ViewOperations, _ => ProductionAsync()),
            new("list_open_alarms", "Open alarms", "Alarms nobody has acknowledged yet, most severe first.", false, Permission.ViewOperations, _ => AlarmsAsync()),
            new("list_pumps_needing_attention", "Pump diagnoses", "Rod-pumped wells whose pump card shows a problem, with the diagnosis and what to do.", false, Permission.ViewOperations, _ => PumpsAsync()),
            new("list_open_work_orders", "Open work orders", "Work orders that are not completed or rejected, most urgent first.", false, Permission.ViewOperations, _ => WorkOrdersAsync()),
            new("list_open_permits", "Open permits", "Permits to work that are requested, checked, approved or active.", false, Permission.ViewOperations, _ => PermitsAsync()),
            new("list_waiting_for_me", "Waiting for you", "Work orders, permits, incidents and alarms waiting for the person asking to act.", false, Permission.ViewOperations, _ => WaitingAsync()),
            new("get_safety_summary", "Safety figures", "Days since a lost-time injury, TRIFR, LTIFR, open incidents, near misses and spills over 12 months.", false, Permission.ViewOperations, _ => SafetyAsync()),
            new("get_emissions_summary", "Emissions", "Scope 1 emissions over 12 months, intensity, methane share, leaks, and each facility against its Safeguard baseline.", false, Permission.ViewOperations, _ => EmissionsAsync()),
            new("list_people_without_role", "People without a role", "People who are still Viewers and may need a role.", false, Permission.ManageUsers, _ => ViewersAsync()),
        ];
    }

    public IReadOnlyList<AssistantTool> AvailableTo(Role role) => _all.Where(t => Permission.Has(role, t.Permission)).ToList();

    public AssistantTool LookUp => _all[0];

    /// <summary>
    /// Two questions offered as chips for each role. Those with a tool can be answered without any model;
    /// those without one are answered from the guides.
    /// </summary>
    public IReadOnlyList<(string Question, AssistantTool? Tool)> Suggestions(Role role) => role switch
    {
        Role.FieldOperator => [("Which wells have open alarms?", Tool("list_open_alarms")), ("When does a permit need a gas test?", null)],
        Role.ProductionEngineer => [("Which pumps need attention?", Tool("list_pumps_needing_attention")), ("What does fluid pound mean?", null)],
        Role.HseOfficer => [("What is waiting for me?", Tool("list_waiting_for_me")), ("How is TRIFR calculated?", null)],
        Role.OperationsSupervisor => [("What is waiting for my approval?", Tool("list_waiting_for_me")), ("Are we under our Safeguard baselines?", Tool("get_emissions_summary"))],
        Role.Admin => [("Who still needs a role?", Tool("list_people_without_role")), ("Why can't I approve work orders?", null)],
        _ => [("How is production today?", Tool("get_production")), ("How do I get a role?", null)],
    };

    private AssistantTool Tool(string name) => _all.First(t => t.Name == name);

    private static string N(double v, int digits = 0) => v.ToString("N" + digits, Au);
    private static string Day(DateOnly d) => d.ToString("d MMM yyyy", Au);
    private static string Day(DateTimeOffset d) => d.UtcDateTime.ToString("d MMM yyyy", Au);
    private static string Time(DateTimeOffset d) => d.UtcDateTime.ToString("d MMM yyyy, HH:mm", Au) + " UTC";
    private static string W(Enum value) => Workflow.Words(value.ToString());

    private static int Rank(AlarmSeverity s) => (int)s;
    private static int Rank(Priority p) => (int)p;

    private async Task<string> LookUpAsync(string reference)
    {
        var code = reference.Trim().ToUpperInvariant();
        if (code.StartsWith("WO-") && int.TryParse(code[3..], out var wo)) return await WorkOrderAsync(wo, code);
        if (code.StartsWith("PTW-") && int.TryParse(code[4..], out var ptw)) return await PermitAsync(ptw, code);
        if (code.StartsWith("INC-") && int.TryParse(code[4..], out var inc)) return await IncidentAsync(inc, code);
        return await WellAsync(code);
    }

    private static string NotFound(string reference) =>
        $"There is no well, work order, permit or incident called {reference}.";

    private async Task<string> WellAsync(string code)
    {
        var well = await _db.Wells.Include(w => w.Field).FirstOrDefaultAsync(w => w.Code == code);
        if (well is null) return NotFound(code);
        var text = new StringBuilder($"{well.Code} {well.Name}: {W(well.Type).ToLowerInvariant()} well on {W(well.Lift).ToLowerInvariant()} in " +
            $"{well.Field.Name} ({well.Field.Basin}, {well.Field.State}), {N(well.DepthM)} m deep. Status: {W(well.Status)}.\n");

        var day = await _db.Production.Where(p => p.WellId == well.Id).OrderByDescending(p => p.Date).FirstOrDefaultAsync();
        if (day is not null)
            text.Append($"Production on {Day(day.Date)}: {N(day.OilBbl)} bbl oil, {N(day.GasGj)} GJ gas, {N(day.WaterKl)} kL water, {N(day.HoursOn, 1)} hours on.\n");

        if (well.Lift == LiftType.RodPump)
        {
            var d = DynaCard.Diagnose(well);
            text.Append($"Pump card: {d.Label}, pump fillage {N(d.FillagePercent)}%, confidence {N(d.Confidence * 100)}%. {d.Explanation} Recommended: {d.Recommendation}\n");
        }

        var alarms = (await _db.Alarms.Where(a => a.WellId == well.Id && a.AcknowledgedAt == null).ToListAsync()).OrderByDescending(a => Rank(a.Severity)).ToList();
        text.Append(alarms.Count == 0 ? "No open alarms.\n" : "Open alarms: " + string.Join("; ", alarms.Select(a => $"{a.Severity}: {a.Message}")) + ".\n");

        var orders = await _db.WorkOrders.Where(w => w.WellId == well.Id && w.Status != WorkOrderStatus.Completed && w.Status != WorkOrderStatus.Rejected).ToListAsync();
        text.Append(orders.Count == 0 ? "No open work orders.\n" : "Open work orders: " + string.Join("; ", orders.Select(o => $"{WorkOrderEndpoints.Ref(o.Number)} {o.Title} ({W(o.Status)})")) + ".\n");

        var permits = await _db.Permits.Where(p => p.WellId == well.Id && p.Status != PermitStatus.Closed && p.Status != PermitStatus.Rejected).ToListAsync();
        text.Append(permits.Count == 0 ? "No open permits." : "Open permits: " + string.Join("; ", permits.Select(p => $"{PermitEndpoints.Ref(p.Number)} {W(p.Type)} ({W(p.Status)})")) + ".");
        return text.ToString();
    }

    private async Task<string> WorkOrderAsync(int number, string reference)
    {
        var o = await _db.WorkOrders.Include(w => w.Well).Include(w => w.RaisedBy).FirstOrDefaultAsync(w => w.Number == number);
        if (o is null) return NotFound(reference);
        return $"{reference} on {o.Well.Code}: {o.Title}. {W(o.Type)}, {W(o.Priority).ToLowerInvariant()} priority, status {W(o.Status)}. " +
            $"Raised by {o.RaisedBy.Name} on {Day(o.CreatedAt)}" + (o.DueDate is { } due ? $", due {Day(due)}" : "") +
            (o.EstimatedHours is { } h ? $", estimated {N(h)} hours" : "") + $".\nDescription: {o.Description}\n" + await HistoryAsync("WorkOrder", o.Id);
    }

    private async Task<string> PermitAsync(int number, string reference)
    {
        var p = await _db.Permits.Include(x => x.Well).Include(x => x.RequestedBy).FirstOrDefaultAsync(x => x.Number == number);
        if (p is null) return NotFound(reference);
        var gas = !p.GasTestRequired ? "No gas test required."
            : p.GasTestLelPercent is { } lel ? $"Gas test required, read {N(lel, 1)}% LEL." : "Gas test required, not done yet.";
        return $"{reference} on {p.Well.Code}: {W(p.Type)} permit, status {W(p.Status)}. Requested by {p.RequestedBy.Name}. " +
            $"Valid from {Time(p.ValidFrom)} to {Time(p.ValidTo)}. {gas}\nWork: {p.Description}\nHazards: {p.Hazards}\nControls: {p.Controls}\n" +
            await HistoryAsync("Permit", p.Id);
    }

    private async Task<string> IncidentAsync(int number, string reference)
    {
        var i = await _db.Incidents.Include(x => x.Field).Include(x => x.Well).FirstOrDefaultAsync(x => x.Number == number);
        if (i is null) return NotFound(reference);
        return $"{reference}: {i.Title}. {W(i.Type)}, {i.Severity.ToString().ToLowerInvariant()} severity, status {W(i.Status)}, at {i.Field.Name}" +
            (i.Well is null ? "" : $" ({i.Well.Code})") + $" on {Day(i.OccurredAt)}." +
            (i.LostTime ? " Lost time." : i.Recordable ? " Recordable." : "") +
            (i.SpillVolumeKl is { } kl ? $" Spill of {N(kl, 1)} kL." : "") + $"\nWhat happened: {i.Description}" +
            (i.RootCause is null ? "" : $"\nRoot cause: {i.RootCause}") + (i.Actions is null ? "" : $"\nActions: {i.Actions}");
    }

    private async Task<string> HistoryAsync(string type, Guid id)
    {
        var steps = await _db.Activities.Where(a => a.EntityType == type && a.EntityId == id).OrderBy(a => a.At).ToListAsync();
        return "History: " + string.Join("; ", steps.Select(s => $"{s.Action} by {s.ActorName} on {Day(s.At)}" + (s.Note is { Length: > 0 } n ? $" ({n})" : ""))) + ".";
    }

    private async Task<string> ProductionAsync()
    {
        var d = await OperationsEndpoints.DashboardAsync(_db);
        string Kpi(Kpi k, string unit, int digits = 0) => $"{N(k.Value, digits)} {unit} (7-day average {N(k.Previous, digits)})";
        return $"Measured production on {Day(d.AsOf)}: oil {Kpi(d.OilBbl, "bbl")}, gas {Kpi(d.GasTj, "TJ", 1)}, water {Kpi(d.WaterKl, "kL")}, " +
            $"water cut {N(d.WaterCutPercent.Value, 1)}%, uptime {N(d.UptimePercent.Value, 1)}%. Deferred oil: {N(d.DeferredBbl)} bbl below each well's good day.\n" +
            "Wells: " + string.Join(", ", d.WellsByStatus.Select(s => $"{s.Value} {W(s.Key).ToLowerInvariant()}")) + ".\n" +
            $"Open alarms: {d.OpenAlarms}. Open work orders: {d.OpenWorkOrders}. Active permits: {d.ActivePermits}. Days since a lost-time injury: {d.DaysSinceLostTime}.";
    }

    private async Task<string> AlarmsAsync()
    {
        var alarms = (await _db.Alarms.Include(a => a.Well).Where(a => a.AcknowledgedAt == null).ToListAsync())
            .OrderByDescending(a => Rank(a.Severity)).ThenByDescending(a => a.RaisedAt).ToList();
        return alarms.Count == 0 ? "There are no open alarms."
            : $"{alarms.Count} open alarms on {alarms.Select(a => a.WellId).Distinct().Count()} wells, most severe first:\n" +
              string.Join("\n", alarms.Select(a => $"{a.Severity}: {a.Well.Code}, {a.Message} (raised {Time(a.RaisedAt)})"));
    }

    private async Task<string> PumpsAsync()
    {
        var wells = await _db.Wells.Where(w => w.Lift == LiftType.RodPump && w.Condition != PumpCondition.Normal).OrderBy(w => w.Code).ToListAsync();
        if (wells.Count == 0) return "Every rod pump shows a full card. No pump needs attention.";
        var rows = wells.Select(w => (Well: w, D: DynaCard.Diagnose(w))).OrderByDescending(x => Rank(x.D.SuggestedPriority)).ThenBy(x => x.D.FillagePercent);
        return $"{wells.Count} pumps need attention, most urgent first:\n" + string.Join("\n", rows.Select(x =>
            $"{x.Well.Code} {x.Well.Name}: {x.D.Label}, pump fillage {N(x.D.FillagePercent)}%, status {W(x.Well.Status)}. {x.D.Recommendation}"));
    }

    private async Task<string> WorkOrdersAsync()
    {
        var orders = (await _db.WorkOrders.Include(o => o.Well).Include(o => o.RaisedBy)
                .Where(o => o.Status != WorkOrderStatus.Completed && o.Status != WorkOrderStatus.Rejected).ToListAsync())
            .OrderByDescending(o => Rank(o.Priority)).ThenBy(o => o.CreatedAt).ToList();
        return orders.Count == 0 ? "There are no open work orders."
            : $"{orders.Count} open work orders, most urgent first:\n" + string.Join("\n", orders.Select(o =>
                $"{WorkOrderEndpoints.Ref(o.Number)} {o.Well.Code}: {o.Title}. {o.Priority}, {W(o.Status)}, raised by {o.RaisedBy.Name}."));
    }

    private async Task<string> PermitsAsync()
    {
        var permits = await _db.Permits.Include(p => p.Well).Include(p => p.RequestedBy)
            .Where(p => p.Status != PermitStatus.Closed && p.Status != PermitStatus.Rejected).OrderBy(p => p.ValidFrom).ToListAsync();
        return permits.Count == 0 ? "There are no open permits."
            : $"{permits.Count} open permits:\n" + string.Join("\n", permits.Select(p =>
                $"{PermitEndpoints.Ref(p.Number)} {p.Well.Code}: {W(p.Type)}, {W(p.Status)}, requested by {p.RequestedBy.Name}, valid {Time(p.ValidFrom)} to {Time(p.ValidTo)}."));
    }

    /// <summary>The same rules as the workflow steps, so it never lists something the person could not act on.</summary>
    private async Task<string> WaitingAsync()
    {
        var me = _me.Id;
        var lines = new List<string>();
        async Task Orders(string why, WorkOrderStatus status, bool notMine)
        {
            var found = await _db.WorkOrders.Include(o => o.Well).Where(o => o.Status == status && (!notMine || o.RaisedById != me)).OrderBy(o => o.CreatedAt).ToListAsync();
            lines.AddRange(found.Select(o => $"{why}: {WorkOrderEndpoints.Ref(o.Number)} {o.Well.Code}, {o.Title} ({o.Priority})"));
        }
        async Task Permits(string why, PermitStatus status, bool notMine, bool onlyMine = false)
        {
            var found = await _db.Permits.Include(p => p.Well)
                .Where(p => p.Status == status && (!notMine || p.RequestedById != me) && (!onlyMine || p.RequestedById == me)).OrderBy(p => p.ValidFrom).ToListAsync();
            lines.AddRange(found.Select(p => $"{why}: {PermitEndpoints.Ref(p.Number)} {p.Well.Code}, {W(p.Type)}"));
        }

        if (_me.Can(Permission.ReviewWorkOrder)) await Orders("To review", WorkOrderStatus.Raised, false);
        if (_me.Can(Permission.ApproveWorkOrder)) await Orders("To approve", WorkOrderStatus.Reviewed, true);
        if (_me.Can(Permission.ExecuteWorkOrder)) { await Orders("To start", WorkOrderStatus.Approved, false); await Orders("To complete", WorkOrderStatus.InProgress, false); }
        if (_me.Can(Permission.CheckPermit)) await Permits("To HSE check", PermitStatus.Requested, true);
        if (_me.Can(Permission.ApprovePermit)) await Permits("To approve", PermitStatus.HseChecked, true);
        if (_me.Can(Permission.RequestPermit)) { await Permits("To activate", PermitStatus.Approved, false, true); await Permits("To close", PermitStatus.Active, false, true); }
        if (_me.Can(Permission.InvestigateIncident))
        {
            var incidents = await _db.Incidents.Where(i => i.Status != IncidentStatus.Closed).OrderBy(i => i.OccurredAt).ToListAsync();
            lines.AddRange(incidents.Select(i => $"{(i.Status == IncidentStatus.Reported ? "To investigate" : "To close")}: {HseEndpoints.Ref(i.Number)} {i.Title}"));
        }
        if (_me.Can(Permission.AcknowledgeAlarms) && await _db.Alarms.CountAsync(a => a.AcknowledgedAt == null) is > 0 and var open)
            lines.Add($"To acknowledge: {open} open alarms");
        if (_me.Can(Permission.ManageUsers) && await _db.Users.CountAsync(u => u.Role == Role.Viewer) is > 0 and var viewers)
            lines.Add($"To give a role: {viewers} people who are still Viewers");

        return lines.Count == 0 ? "Nothing is waiting for you." : $"{lines.Count} things are waiting for you:\n" + string.Join("\n", lines);
    }

    private async Task<string> SafetyAsync()
    {
        var s = await HseEndpoints.SummaryAsync(_db);
        return $"Over the last 12 months: TRIFR {N(s.Trifr, 2)} and LTIFR {N(s.Ltifr, 2)} per million hours worked, {s.NearMisses12m} near misses, " +
            $"{N(s.SpilledKl12m, 1)} kL spilled. Days since the last lost-time injury: {s.DaysSinceLostTime}. Open incidents: {s.OpenIncidents}.\n" +
            "Incidents by type: " + string.Join(", ", s.ByType.Where(t => t.Value > 0).Select(t => $"{W(t.Key).ToLowerInvariant()} {t.Value}")) + ".";
    }

    private async Task<string> EmissionsAsync()
    {
        var e = await EmissionsEndpoints.SummaryAsync(_db);
        var change = e.Previous12MonthsT == 0 ? 0 : (e.Last12MonthsT - e.Previous12MonthsT) / e.Previous12MonthsT * 100;
        return $"Scope 1 emissions over the last 12 months: {N(e.Last12MonthsT)} t CO2-e, {N(Math.Abs(change), 1)}% {(change <= 0 ? "lower" : "higher")} than the 12 months before " +
            $"({N(e.Previous12MonthsT)} t). Intensity {N(e.IntensityKgPerGj, 2)} kg CO2-e/GJ (before: {N(e.PreviousIntensityKgPerGj, 2)}). " +
            $"Methane share {N(e.MethaneSharePercent, 1)}%. Leaks to repair: {e.OpenLeaks}.\nFacilities:\n" +
            string.Join("\n", e.Facilities.Select(f => f.Covered
                ? $"{f.Name} ({f.State}): {N(f.Last12MonthsT)} t against a Safeguard baseline of {N(f.BaselineT)} t, " +
                  (f.HeadroomT >= 0 ? $"{N(f.HeadroomT)} t under the baseline." : $"{N(-f.HeadroomT)} t over the baseline: offsets needed.")
                : $"{f.Name} ({f.State}): {N(f.Last12MonthsT)} t, below the Safeguard threshold of {N(e.ThresholdT)} t."));
    }

    private async Task<string> ViewersAsync()
    {
        var viewers = await _db.Users.Where(u => u.Role == Role.Viewer).OrderBy(u => u.CreatedAt).ToListAsync();
        return viewers.Count == 0 ? "Everyone has a role. Nobody is still a Viewer."
            : $"{viewers.Count} people are still Viewers:\n" + string.Join("\n", viewers.Select(u =>
                $"{u.Name} ({u.Email}), joined {Day(u.CreatedAt)}" + (u.MicrosoftId is null ? "" : ", signs in with Microsoft")));
    }
}
