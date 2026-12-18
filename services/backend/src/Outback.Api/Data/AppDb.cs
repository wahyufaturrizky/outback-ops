using Microsoft.EntityFrameworkCore;

namespace Outback.Api.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Field> Fields => Set<Field>();
    public DbSet<Well> Wells => Set<Well>();
    public DbSet<ProductionDay> Production => Set<ProductionDay>();
    public DbSet<Alarm> Alarms => Set<Alarm>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<Permit> Permits => Set<Permit>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<EmissionMonth> Emissions => Set<EmissionMonth>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<AssistantRun> AssistantRuns => Set<AssistantRun>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Enums are stored as their names, so the data reads well in a SQL client and survives reordering.
        builder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();
        b.Entity<User>().HasIndex(u => u.MicrosoftId).IsUnique();
        b.Entity<Field>().HasIndex(f => f.Code).IsUnique();
        b.Entity<Well>().HasIndex(w => w.Code).IsUnique();
        b.Entity<ProductionDay>().HasIndex(p => new { p.WellId, p.Date }).IsUnique();
        b.Entity<ProductionDay>().HasIndex(p => p.Date);
        b.Entity<EmissionMonth>().HasIndex(e => new { e.FieldId, e.Month }).IsUnique();
        b.Entity<Activity>().HasIndex(a => new { a.EntityType, a.EntityId });
        b.Entity<Activity>().HasIndex(a => a.At);

        // Reference numbers such as WO-0012 come from the database, so two people saving at once never get the same one.
        b.Entity<WorkOrder>().Property(w => w.Number).UseIdentityByDefaultColumn();
        b.Entity<WorkOrder>().HasIndex(w => w.Number).IsUnique();
        b.Entity<Permit>().Property(p => p.Number).UseIdentityByDefaultColumn();
        b.Entity<Permit>().HasIndex(p => p.Number).IsUnique();
        b.Entity<Incident>().Property(i => i.Number).UseIdentityByDefaultColumn();
        b.Entity<Incident>().HasIndex(i => i.Number).IsUnique();

        b.Entity<WorkOrder>().HasOne(w => w.RaisedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Permit>().HasOne(p => p.RequestedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Incident>().HasOne(i => i.ReportedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Incident>().HasOne(i => i.Investigator).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<Alarm>().HasOne(a => a.AcknowledgedBy).WithMany().OnDelete(DeleteBehavior.SetNull);
    }
}
