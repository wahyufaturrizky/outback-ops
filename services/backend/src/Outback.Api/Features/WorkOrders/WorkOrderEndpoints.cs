using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;

namespace Outback.Api.Features.WorkOrders;

public record WorkOrderInput(Guid WellId, string Title, string Description, Priority Priority, WorkOrderType Type, DateOnly? DueDate, double? EstimatedHours);
public record WorkOrderRow(Guid Id, string Reference, string Title, Guid WellId, string WellCode, string FieldCode, Priority Priority, WorkOrderType Type,
    WorkOrderStatus Status, string RaisedBy, DateOnly? DueDate, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public record HistoryView(string Action, string? Note, string ActorName, DateTimeOffset At);
public record WorkOrderDetail(WorkOrderRow WorkOrder, string Description, double? EstimatedHours, HistoryView[] History, ActionView[] Actions);

public static class WorkOrderEndpoints
{
    public static string Ref(int number) => $"WO-{number:D4}";

    /// <summary>Raised → reviewed by an engineer → approved by a supervisor → done by an operator.</summary>
    public static readonly Step<WorkOrderStatus>[] Steps =
    [
        new("review", "Review", [WorkOrderStatus.Raised], WorkOrderStatus.Reviewed, [Permission.ReviewWorkOrder]),
        new("approve", "Approve", [WorkOrderStatus.Reviewed], WorkOrderStatus.Approved, [Permission.ApproveWorkOrder], NotBySubmitter: true, Tone: "success"),
        new("reject", "Reject", [WorkOrderStatus.Raised, WorkOrderStatus.Reviewed], WorkOrderStatus.Rejected,
            [Permission.ReviewWorkOrder, Permission.ApproveWorkOrder], NoteRequired: true, Tone: "error"),
        new("start", "Start work", [WorkOrderStatus.Approved], WorkOrderStatus.InProgress, [Permission.ExecuteWorkOrder]),
        new("complete", "Complete", [WorkOrderStatus.InProgress], WorkOrderStatus.Completed, [Permission.ExecuteWorkOrder], NoteRequired: true, Tone: "success"),
    ];

    public static void Map(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/work-orders").WithTags("Work orders").RequireAuthorization(Permission.ViewOperations);

        g.MapGet("/", async (AppDb db, WorkOrderStatus? status, Guid? wellId) =>
        {
            var q = db.WorkOrders.AsQueryable();
            if (status is not null) q = q.Where(w => w.Status == status);
            if (wellId is not null) q = q.Where(w => w.WellId == wellId);
            return await Rows(q.OrderByDescending(w => w.UpdatedAt));
        }).ProducesProblem(400);

        g.MapGet("/{id:guid}", async (Guid id, AppDb db, CurrentUser me) => await Detail(db, me, id)).ProducesProblem(404);

        g.MapPost("/", async (WorkOrderInput input, AppDb db, CurrentUser me) =>
        {
            if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 140) throw AppException.Invalid("Give the work order a short title.");
            if (string.IsNullOrWhiteSpace(input.Description)) throw AppException.Invalid("Describe the work.");
            if (!await db.Wells.AnyAsync(w => w.Id == input.WellId)) throw AppException.NotFound("The well");
            var user = await me.GetAsync();
            var wo = new WorkOrder
            {
                WellId = input.WellId, Title = input.Title.Trim(), Description = input.Description.Trim(), Priority = input.Priority, Type = input.Type,
                DueDate = input.DueDate, EstimatedHours = input.EstimatedHours, RaisedById = user.Id, Status = WorkOrderStatus.Raised,
            };
            db.WorkOrders.Add(wo);
            db.Activities.Add(Workflow.Record("WorkOrder", wo.Id, "raised", user, null));
            await db.SaveChangesAsync();
            return TypedResults.Created($"/api/work-orders/{wo.Id}", await Detail(db, me, wo.Id));
        }).RequireAuthorization(Permission.RaiseWorkOrder).ProducesProblem(404);

        g.MapPost("/{id:guid}/{action}", async (Guid id, string action, ActionInput input, AppDb db, CurrentUser me) =>
        {
            var wo = await db.WorkOrders.FindAsync(id) ?? throw AppException.NotFound("The work order");
            var step = Workflow.Resolve(Steps, action, wo.Status, me, wo.RaisedById, "work order", input);
            var user = await me.GetAsync();
            wo.Status = step.To;
            wo.UpdatedAt = DateTimeOffset.UtcNow;
            db.Activities.Add(Workflow.Record("WorkOrder", wo.Id, Workflow.Words(step.To.ToString()), user, input.Note));
            await db.SaveChangesAsync();
            return await Detail(db, me, id);
        }).WithSteps(Steps).ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<WorkOrderRow[]> Rows(IQueryable<WorkOrder> q) =>
        (await q.Select(w => new { w.Id, w.Number, w.Title, w.WellId, WellCode = w.Well.Code, FieldCode = w.Well.Field.Code, w.Priority, w.Type, w.Status,
                RaisedBy = w.RaisedBy.Name, w.DueDate, w.CreatedAt, w.UpdatedAt }).ToListAsync())
            .Select(w => new WorkOrderRow(w.Id, Ref(w.Number), w.Title, w.WellId, w.WellCode, w.FieldCode, w.Priority, w.Type, w.Status, w.RaisedBy,
                w.DueDate, w.CreatedAt, w.UpdatedAt)).ToArray();

    private static async Task<WorkOrderDetail> Detail(AppDb db, CurrentUser me, Guid id)
    {
        var wo = await db.WorkOrders.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id) ?? throw AppException.NotFound("The work order");
        var row = (await Rows(db.WorkOrders.Where(w => w.Id == id))).Single();
        return new WorkOrderDetail(row, wo.Description, wo.EstimatedHours, await History(db, "WorkOrder", id),
            Workflow.Allowed(Steps, wo.Status, me, wo.RaisedById));
    }

    public static Task<HistoryView[]> History(AppDb db, string type, Guid id) =>
        db.Activities.Where(a => a.EntityType == type && a.EntityId == id).OrderBy(a => a.At).ThenBy(a => a.Id)
            .Select(a => new HistoryView(a.Action, a.Note, a.ActorName, a.At)).ToArrayAsync();
}
