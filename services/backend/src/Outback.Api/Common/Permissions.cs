using Outback.Api.Data;

namespace Outback.Api.Common;

/// <summary>
/// What a person may do. Endpoints check a permission, never a role, so changing what a role can do is one line here.
/// </summary>
public static class Permission
{
    public const string ViewOperations = "operations:view";
    public const string AcknowledgeAlarms = "alarms:acknowledge";
    public const string RaiseWorkOrder = "workorders:raise";
    public const string ReviewWorkOrder = "workorders:review";
    public const string ApproveWorkOrder = "workorders:approve";
    public const string ExecuteWorkOrder = "workorders:execute";
    public const string RequestPermit = "permits:request";
    public const string CheckPermit = "permits:hse-check";
    public const string ApprovePermit = "permits:approve";
    public const string ReportIncident = "incidents:report";
    public const string InvestigateIncident = "incidents:investigate";
    public const string ManageUsers = "users:manage";
    public const string ViewAudit = "audit:view";

    public static readonly string[] All =
    [
        ViewOperations, AcknowledgeAlarms, RaiseWorkOrder, ReviewWorkOrder, ApproveWorkOrder, ExecuteWorkOrder,
        RequestPermit, CheckPermit, ApprovePermit, ReportIncident, InvestigateIncident, ManageUsers, ViewAudit,
    ];

    private static readonly Dictionary<Role, HashSet<string>> ByRole = new()
    {
        [Role.Viewer] = [ViewOperations],
        [Role.FieldOperator] = [ViewOperations, AcknowledgeAlarms, RaiseWorkOrder, ExecuteWorkOrder, RequestPermit, ReportIncident],
        [Role.ProductionEngineer] = [ViewOperations, AcknowledgeAlarms, RaiseWorkOrder, ReviewWorkOrder, RequestPermit, ReportIncident],
        [Role.HseOfficer] = [ViewOperations, RaiseWorkOrder, CheckPermit, ReportIncident, InvestigateIncident],
        [Role.OperationsSupervisor] = [ViewOperations, AcknowledgeAlarms, RaiseWorkOrder, ApproveWorkOrder, ApprovePermit, ReportIncident, ViewAudit],
        // Admins look after accounts. They do not approve field work, which keeps duties apart.
        [Role.Admin] = [ViewOperations, ManageUsers, ViewAudit],
    };

    public static IReadOnlyCollection<string> For(Role role) => ByRole[role];
    public static bool Has(Role role, string permission) => ByRole[role].Contains(permission);

    public static string Label(Role role) => role switch
    {
        Role.FieldOperator => "Field operator",
        Role.ProductionEngineer => "Production engineer",
        Role.HseOfficer => "HSE officer",
        Role.OperationsSupervisor => "Operations supervisor",
        _ => role.ToString(),
    };
}
