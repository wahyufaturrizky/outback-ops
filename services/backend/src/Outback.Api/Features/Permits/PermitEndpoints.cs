using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;
using Outback.Api.Features.WorkOrders;

namespace Outback.Api.Features.Permits;

public record PermitInput(Guid WellId, Guid? WorkOrderId, PermitType Type, string Description, string Hazards, string Controls,
    bool GasTestRequired, DateTimeOffset ValidFrom, DateTimeOffset ValidTo);
public record PermitRow(Guid Id, string Reference, PermitType Type, PermitStatus Status, Guid WellId, string WellCode, string FieldCode,
    string? WorkOrderReference, string RequestedBy, DateTimeOffset ValidFrom, DateTimeOffset ValidTo, DateTimeOffset UpdatedAt);
public record PermitDetail(PermitRow Permit, string Description, string Hazards, string Controls, bool GasTestRequired, double? GasTestLelPercent,
    Guid? WorkOrderId, HistoryView[] History, ActionView[] Actions);

public static class PermitEndpoints
{
    /// <summary>The highest gas reading, as a share of the lower explosive limit, at which work may go ahead.</summary>
    public const double GasLimitLel = 10;

    public static string Ref(int number) => $"PTW-{number:D4}";

    /// <summary>
    /// Requested → checked by HSE → approved by a supervisor → made active on site → closed.
    /// Nobody may check or approve their own permit.
    /// </summary>
    public static readonly Step<PermitStatus>[] Steps =
    [
        new("hse-check", "HSE check", [PermitStatus.Requested], PermitStatus.HseChecked, [Permission.CheckPermit], NotBySubmitter: true),
        new("approve", "Approve", [PermitStatus.HseChecked], PermitStatus.Approved, [Permission.ApprovePermit], NotBySubmitter: true, Tone: "success"),
        new("reject", "Reject", [PermitStatus.Requested, PermitStatus.HseChecked], PermitStatus.Rejected,
            [Permission.CheckPermit, Permission.ApprovePermit], NoteRequired: true, Tone: "error"),
        new("activate", "Activate on site", [PermitStatus.Approved], PermitStatus.Active, [Permission.RequestPermit]),
        new("close", "Close", [PermitStatus.Active], PermitStatus.Closed, [Permission.RequestPermit, Permission.ApprovePermit], NoteRequired: true, Tone: "success"),
    ];

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/permits").WithTags("Permits to work").RequireAuthorization(Permission.ViewOperations);

        g.MapGet("/", async (AppDb db, PermitStatus? status) =>
        {
            var q = db.Permits.AsQueryable();
            if (status is not null) q = q.Where(p => p.Status == status);
            return await Rows(q.OrderByDescending(p => p.UpdatedAt));
        }).ProducesProblem(400);

        g.MapGet("/{id:guid}", async (Guid id, AppDb db, CurrentUser me) => await Detail(db, me, id)).ProducesProblem(404);

        g.MapPost("/", async (PermitInput input, AppDb db, CurrentUser me) =>
        {
            if (string.IsNullOrWhiteSpace(input.Description)) throw AppException.Invalid("Describe the work the permit covers.");
            if (string.IsNullOrWhiteSpace(input.Hazards) || string.IsNullOrWhiteSpace(input.Controls))
                throw AppException.Invalid("List the hazards and the controls for each.");
            if (input.ValidTo <= input.ValidFrom) throw AppException.Invalid("The permit must end after it starts.");
            if (input.ValidTo - input.ValidFrom > TimeSpan.FromHours(12)) throw AppException.Invalid("A permit covers one shift: 12 hours at most.");
            if (!await db.Wells.AnyAsync(w => w.Id == input.WellId)) throw AppException.NotFound("The well");
            if (input.WorkOrderId is { } woId && !await db.WorkOrders.AnyAsync(w => w.Id == woId && w.WellId == input.WellId))
                throw AppException.Invalid("That work order is for a different well.");

            var user = await me.GetAsync();
            var permit = new Permit
            {
                WellId = input.WellId, WorkOrderId = input.WorkOrderId, Type = input.Type, Description = input.Description.Trim(),
                Hazards = input.Hazards.Trim(), Controls = input.Controls.Trim(),
                // Hot work and confined spaces always need a gas test, whatever the form said.
                GasTestRequired = input.GasTestRequired || input.Type is PermitType.HotWork or PermitType.ConfinedSpace,
                ValidFrom = input.ValidFrom, ValidTo = input.ValidTo, RequestedById = user.Id, Status = PermitStatus.Requested,
            };
            db.Permits.Add(permit);
            db.Activities.Add(Workflow.Record("Permit", permit.Id, "requested", user, null));
            await db.SaveChangesAsync();
            return TypedResults.Created($"/api/permits/{permit.Id}", await Detail(db, me, permit.Id));
        }).RequireAuthorization(Permission.RequestPermit).ProducesProblem(404);

        g.MapPost("/{id:guid}/{action}", async (Guid id, string action, ActionInput input, AppDb db, CurrentUser me) =>
        {
            var permit = await db.Permits.FindAsync(id) ?? throw AppException.NotFound("The permit");
            var step = Workflow.Resolve(Steps, action, permit.Status, me, permit.RequestedById, "permit", input);
            var note = input.Note;

            if (step.Action == "hse-check" && permit.GasTestRequired)
            {
                if (input.GasTestLelPercent is not { } lel || lel < 0 || lel > 100)
                    throw AppException.Invalid("This permit needs a gas test. Enter the reading as % LEL.");
                if (lel >= GasLimitLel)
                    throw AppException.Conflict($"The gas test read {lel:0.#}% LEL. Work cannot go ahead at {GasLimitLel}% or more: ventilate and test again.");
                permit.GasTestLelPercent = lel;
                note = $"Gas test {lel:0.#}% LEL. {note}".Trim();
            }
            if (step.Action == "activate")
            {
                var now = DateTimeOffset.UtcNow;
                if (now < permit.ValidFrom.AddMinutes(-30)) throw AppException.Conflict($"This permit starts at {permit.ValidFrom:HH:mm} UTC. Activate it then.");
                if (now > permit.ValidTo) throw AppException.Conflict("This permit has expired. Request a new one.");
            }

            var user = await me.GetAsync();
            permit.Status = step.To;
            permit.UpdatedAt = DateTimeOffset.UtcNow;
            db.Activities.Add(Workflow.Record("Permit", permit.Id, Workflow.Words(step.To.ToString()), user, note));
            await db.SaveChangesAsync();
            return await Detail(db, me, id);
        }).WithSteps(Steps).ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<PermitRow[]> Rows(IQueryable<Permit> q) =>
        (await q.Select(p => new
            {
                p.Id, p.Number, p.Type, p.Status, p.WellId, WellCode = p.Well.Code, FieldCode = p.Well.Field.Code,
                WoNumber = p.WorkOrder == null ? (int?)null : p.WorkOrder.Number, RequestedBy = p.RequestedBy.Name, p.ValidFrom, p.ValidTo, p.UpdatedAt,
            }).ToListAsync())
            .Select(p => new PermitRow(p.Id, Ref(p.Number), p.Type, p.Status, p.WellId, p.WellCode, p.FieldCode,
                p.WoNumber is { } n ? WorkOrderEndpoints.Ref(n) : null, p.RequestedBy, p.ValidFrom, p.ValidTo, p.UpdatedAt)).ToArray();

    private static async Task<PermitDetail> Detail(AppDb db, CurrentUser me, Guid id)
    {
        var p = await db.Permits.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppException.NotFound("The permit");
        var row = (await Rows(db.Permits.Where(x => x.Id == id))).Single();
        return new PermitDetail(row, p.Description, p.Hazards, p.Controls, p.GasTestRequired, p.GasTestLelPercent, p.WorkOrderId,
            await WorkOrderEndpoints.History(db, "Permit", id), Workflow.Allowed(Steps, p.Status, me, p.RequestedById));
    }
}
