using System.ComponentModel.DataAnnotations;

namespace Outback.Api.Data;

public enum Role { Viewer, FieldOperator, ProductionEngineer, HseOfficer, OperationsSupervisor, Admin }

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(200)] public required string Email { get; set; }
    [MaxLength(120)] public required string Name { get; set; }
    [MaxLength(120)] public string? Title { get; set; }
    public string? PasswordHash { get; set; }
    /// <summary>Microsoft Entra tenant and object id, as "tid:oid". Set only for people who sign in with Microsoft.</summary>
    [MaxLength(100)] public string? MicrosoftId { get; set; }
    public Role Role { get; set; } = Role.Viewer;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastSignInAt { get; set; }
}

/// <summary>A production field: one site, one Safeguard facility.</summary>
public class Field
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(10)] public required string Code { get; set; }
    [MaxLength(80)] public required string Name { get; set; }
    [MaxLength(80)] public required string Basin { get; set; }
    [MaxLength(10)] public required string State { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
    /// <summary>Safeguard Mechanism baseline for the current financial year, in tonnes CO2-e. Zero when the field is under the threshold.</summary>
    public double SafeguardBaselineT { get; set; }
    /// <summary>Hours worked on the field in a typical month, staff and contractors. Used for injury frequency rates.</summary>
    public double MonthlyWorkHours { get; set; }
    public List<Well> Wells { get; set; } = [];
}

public enum WellType { Oil, Gas, CoalSeamGas }
public enum LiftType { RodPump, Esp, GasLift, Flowing }
public enum WellStatus { Producing, Alarm, Maintenance, ShutIn }
public enum PumpCondition { Normal, FluidPound, GasInterference, ValveLeak }

public class Well
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(20)] public required string Code { get; set; }
    [MaxLength(80)] public required string Name { get; set; }
    public Guid FieldId { get; set; }
    public Field Field { get; set; } = null!;
    public WellType Type { get; set; }
    public LiftType Lift { get; set; }
    public WellStatus Status { get; set; }
    public PumpCondition Condition { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
    public int DepthM { get; set; }
    public double StrokesPerMin { get; set; }
    public double StrokeLengthM { get; set; }
    public DateOnly SpudDate { get; set; }
}

public class ProductionDay
{
    public long Id { get; set; }
    public Guid WellId { get; set; }
    public Well Well { get; set; } = null!;
    public DateOnly Date { get; set; }
    public double OilBbl { get; set; }
    public double GasGj { get; set; }
    public double WaterKl { get; set; }
    public double HoursOn { get; set; }
}

public enum AlarmSeverity { Low, Medium, High, Critical }

public class Alarm
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WellId { get; set; }
    public Well Well { get; set; } = null!;
    public AlarmSeverity Severity { get; set; }
    [MaxLength(200)] public required string Message { get; set; }
    public DateTimeOffset RaisedAt { get; set; }
    public Guid? AcknowledgedById { get; set; }
    public User? AcknowledgedBy { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    [Timestamp] public uint Version { get; set; }
}

public enum Priority { Low, Medium, High, Critical }
public enum WorkOrderType { Corrective, Preventive, Predictive }
public enum WorkOrderStatus { Raised, Reviewed, Approved, InProgress, Completed, Rejected }

public class WorkOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Number { get; set; }
    public Guid WellId { get; set; }
    public Well Well { get; set; } = null!;
    [MaxLength(140)] public required string Title { get; set; }
    [MaxLength(2000)] public required string Description { get; set; }
    public Priority Priority { get; set; }
    public WorkOrderType Type { get; set; }
    public WorkOrderStatus Status { get; set; }
    public DateOnly? DueDate { get; set; }
    public double? EstimatedHours { get; set; }
    public Guid RaisedById { get; set; }
    public User RaisedBy { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    [Timestamp] public uint Version { get; set; }
}

public enum PermitType { HotWork, ColdWork, ConfinedSpace, ElectricalIsolation, WorkingAtHeight, Excavation }
public enum PermitStatus { Requested, HseChecked, Approved, Active, Closed, Rejected }

public class Permit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Number { get; set; }
    public Guid WellId { get; set; }
    public Well Well { get; set; } = null!;
    public Guid? WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public PermitType Type { get; set; }
    public PermitStatus Status { get; set; }
    [MaxLength(1000)] public required string Description { get; set; }
    [MaxLength(1000)] public required string Hazards { get; set; }
    [MaxLength(1000)] public required string Controls { get; set; }
    public bool GasTestRequired { get; set; }
    /// <summary>Gas test result as a percentage of the lower explosive limit, recorded by the HSE check.</summary>
    public double? GasTestLelPercent { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset ValidTo { get; set; }
    public Guid RequestedById { get; set; }
    public User RequestedBy { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    [Timestamp] public uint Version { get; set; }
}

public enum IncidentType { Injury, NearMiss, Spill, GasRelease, VehicleWildlife, Environmental, PropertyDamage }
public enum IncidentSeverity { Low, Moderate, High, Critical }
public enum IncidentStatus { Reported, Investigating, Closed }

public class Incident
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int Number { get; set; }
    public Guid FieldId { get; set; }
    public Field Field { get; set; } = null!;
    public Guid? WellId { get; set; }
    public Well? Well { get; set; }
    public IncidentType Type { get; set; }
    public IncidentSeverity Severity { get; set; }
    public IncidentStatus Status { get; set; }
    [MaxLength(140)] public required string Title { get; set; }
    [MaxLength(2000)] public required string Description { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>Someone could not work their next shift.</summary>
    public bool LostTime { get; set; }
    /// <summary>Needed more than first aid. Counts towards TRIFR.</summary>
    public bool Recordable { get; set; }
    public double? SpillVolumeKl { get; set; }
    [MaxLength(2000)] public string? RootCause { get; set; }
    [MaxLength(2000)] public string? Actions { get; set; }
    public Guid ReportedById { get; set; }
    public User ReportedBy { get; set; } = null!;
    public Guid? InvestigatorId { get; set; }
    public User? Investigator { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    [Timestamp] public uint Version { get; set; }
}

/// <summary>Scope 1 emissions for one field and one month, in tonnes CO2-e.</summary>
public class EmissionMonth
{
    public long Id { get; set; }
    public Guid FieldId { get; set; }
    public Field Field { get; set; } = null!;
    public DateOnly Month { get; set; }
    public double CombustionT { get; set; }
    public double FlaringT { get; set; }
    public double VentingT { get; set; }
    public double FugitiveT { get; set; }
    /// <summary>Energy produced, oil and gas together, in terajoules. The denominator for emissions intensity.</summary>
    public double ProductionTj { get; set; }
    public int LeaksFound { get; set; }
    public int LeaksRepaired { get; set; }
}

/// <summary>One line of history: who did what to a record, and when. Doubles as the audit log.</summary>
public class Activity
{
    public long Id { get; set; }
    [MaxLength(20)] public required string EntityType { get; set; }
    public Guid EntityId { get; set; }
    [MaxLength(40)] public required string Action { get; set; }
    [MaxLength(2000)] public string? Note { get; set; }
    public Guid ActorId { get; set; }
    [MaxLength(120)] public required string ActorName { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>One question to the assistant: how it was answered, by which model, and what it cost. Never the question or the answer.</summary>
public class AssistantRun
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    [MaxLength(20)] public required string Outcome { get; set; }
    [MaxLength(40)] public string? Provider { get; set; }
    [MaxLength(80)] public string? Model { get; set; }
    [MaxLength(300)] public string Tools { get; set; } = "";
    public int ModelCalls { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int DurationMs { get; set; }
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
