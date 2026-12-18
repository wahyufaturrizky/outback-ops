using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;

namespace Outback.Api.Data;

/// <summary>
/// Demo data: four fictional fields in real Australian basins, their wells, people and history.
/// Every name and number here is invented. The same seed gives the same data every time.
/// </summary>
public static class Seed
{
    public const string DemoPassword = "demo1234";

    /// <summary>Matches the persona buttons on the sign-in page. Remove both together.</summary>
    public static readonly (string Name, string Email, Role Role, string Title)[] People =
    [
        ("Jack Murray", "jack.murray@demo.outback.test", Role.FieldOperator, "Field operator, Gidgee"),
        ("Priya Sharma", "priya.sharma@demo.outback.test", Role.ProductionEngineer, "Production engineer"),
        ("Kirra Thompson", "kirra.thompson@demo.outback.test", Role.HseOfficer, "HSE officer"),
        ("Sarah O'Connell", "sarah.oconnell@demo.outback.test", Role.OperationsSupervisor, "Operations supervisor"),
        ("Tom Nguyen", "tom.nguyen@demo.outback.test", Role.Admin, "Systems administrator"),
        ("Liam Baker", "liam.baker@demo.outback.test", Role.FieldOperator, "Field operator, Brigalow"),
    ];

    public static async Task RunAsync(AppDb db, IPasswordHasher<User> hasher, ILogger log)
    {
        if (await db.Users.AnyAsync())
        {
            await TopUpAsync(db, log);
            return;
        }

        var rng = new Random(2026);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var users = People.Select(p =>
        {
            var u = new User { Name = p.Name, Email = p.Email, Role = p.Role, Title = p.Title, CreatedAt = now.AddDays(-200) };
            u.PasswordHash = hasher.HashPassword(u, DemoPassword);
            return u;
        }).ToList();
        db.Users.AddRange(users);
        User Person(string first) => users.First(u => u.Name.StartsWith(first));

        var fields = new List<Field>
        {
            new() { Code = "GDG", Name = "Gidgee", Basin = "Cooper Basin", State = "SA", Lat = -27.92, Lng = 140.48, SafeguardBaselineT = 152_000, MonthlyWorkHours = 21_000 },
            new() { Code = "BRG", Name = "Brigalow", Basin = "Surat Basin", State = "QLD", Lat = -26.78, Lng = 150.28, SafeguardBaselineT = 214_000, MonthlyWorkHours = 26_000 },
            new() { Code = "SPX", Name = "Spinifex", Basin = "Perth Basin", State = "WA", Lat = -29.30, Lng = 115.25, SafeguardBaselineT = 0, MonthlyWorkHours = 9_500 },
            new() { Code = "MLG", Name = "Mulga", Basin = "Amadeus Basin", State = "NT", Lat = -23.95, Lng = 131.75, SafeguardBaselineT = 0, MonthlyWorkHours = 7_000 },
        };
        db.Fields.AddRange(fields);

        // (field, count, type, lifts)
        var plan = new (Field Field, int Count, WellType Type, LiftType[] Lifts)[]
        {
            (fields[0], 10, WellType.Oil, [LiftType.RodPump, LiftType.RodPump, LiftType.RodPump, LiftType.Esp, LiftType.GasLift]),
            (fields[1], 9, WellType.CoalSeamGas, [LiftType.RodPump, LiftType.RodPump, LiftType.Esp]),
            (fields[2], 6, WellType.Oil, [LiftType.RodPump, LiftType.RodPump, LiftType.Esp]),
            (fields[3], 5, WellType.Gas, [LiftType.Flowing, LiftType.GasLift]),
        };
        var names = new[] { "Emu", "Galah", "Wombat", "Dingo", "Brolga", "Quoll", "Bilby", "Numbat", "Echidna", "Kookaburra", "Jabiru", "Possum", "Corella", "Goanna", "Wallaby" };
        var wells = new List<Well>();
        foreach (var (field, count, type, lifts) in plan)
            for (var i = 1; i <= count; i++)
            {
                var lift = lifts[(i - 1) % lifts.Length];
                wells.Add(new Well
                {
                    Code = $"{field.Code}-{i:D2}",
                    Name = $"{names[(wells.Count * 7 + i) % names.Length]} {i}",
                    Field = field, Type = type, Lift = lift, Status = WellStatus.Producing, Condition = PumpCondition.Normal,
                    Lat = Math.Round(field.Lat + (rng.NextDouble() - 0.5) * 0.45, 4),
                    Lng = Math.Round(field.Lng + (rng.NextDouble() - 0.5) * 0.55, 4),
                    DepthM = type == WellType.CoalSeamGas ? rng.Next(450, 900) : rng.Next(1400, 2900),
                    StrokesPerMin = lift == LiftType.RodPump ? Math.Round(5 + rng.NextDouble() * 4, 1) : 0,
                    StrokeLengthM = lift == LiftType.RodPump ? Math.Round(2.4 + rng.NextDouble() * 1.4, 1) : 0,
                    SpudDate = today.AddDays(-rng.Next(400, 4000)),
                });
            }
        // Give a few wells a story: these show up on the dashboard, the well page and the work orders.
        Well W(string code) => wells.First(w => w.Code == code);
        W("GDG-02").Condition = PumpCondition.FluidPound; W("GDG-02").Status = WellStatus.Alarm;
        W("GDG-05").Condition = PumpCondition.GasInterference;
        W("GDG-09").Condition = PumpCondition.ValveLeak;
        W("BRG-04").Condition = PumpCondition.GasInterference; W("BRG-04").Status = WellStatus.Alarm;
        W("BRG-07").Condition = PumpCondition.FluidPound;
        W("SPX-02").Condition = PumpCondition.ValveLeak; W("SPX-02").Status = WellStatus.Maintenance;
        W("SPX-04").Status = WellStatus.ShutIn;
        W("MLG-03").Status = WellStatus.Alarm;
        W("GDG-07").Status = WellStatus.Maintenance;
        W("BRG-09").Status = WellStatus.ShutIn;
        db.Wells.AddRange(wells);

        // 90 days of daily production, with a gentle decline, noise, and the odd day of downtime.
        foreach (var w in wells)
        {
            var (oil, gas, water) = w.Type switch
            {
                WellType.Oil => (rng.Next(90, 420), rng.Next(40, 160), rng.Next(30, 260)),
                WellType.CoalSeamGas => (0, rng.Next(450, 1300), rng.Next(60, 190)),
                _ => (rng.Next(5, 30), rng.Next(2200, 6500), rng.Next(5, 25)),
            };
            if (w.Condition is PumpCondition.FluidPound or PumpCondition.ValveLeak) { oil = (int)(oil * 0.75); gas = (int)(gas * 0.8); }
            var down = w.Status switch { WellStatus.ShutIn => 12, WellStatus.Maintenance => 2, _ => 0 };
            for (var d = 90; d >= 1; d--)
            {
                var date = today.AddDays(-d);
                var hours = d <= down ? 0 : rng.NextDouble() < 0.04 ? Math.Round(6 + rng.NextDouble() * 14, 1) : 24;
                if (w.Status == WellStatus.Alarm && d <= 3) hours = Math.Min(hours, 19 + d);
                var decline = 1 - (90 - d) * 0.0009;
                double Daily(double rate) => Math.Round(rate * decline * hours / 24 * (1 + (rng.NextDouble() - 0.5) * 0.12), 1);
                db.Production.Add(new ProductionDay { Well = w, Date = date, OilBbl = Daily(oil), GasGj = Daily(gas), WaterKl = Daily(water), HoursOn = hours });
            }
        }

        db.Alarms.AddRange(
            new Alarm { Well = W("GDG-02"), Severity = AlarmSeverity.High, Message = "Pump fillage 58%: fluid pound on every stroke", RaisedAt = now.AddHours(-3) },
            new Alarm { Well = W("GDG-02"), Severity = AlarmSeverity.Medium, Message = "Motor load peaks at 112% of rating", RaisedAt = now.AddHours(-2) },
            new Alarm { Well = W("BRG-04"), Severity = AlarmSeverity.High, Message = "Casing pressure up 180 kPa in 6 hours", RaisedAt = now.AddHours(-5) },
            new Alarm { Well = W("MLG-03"), Severity = AlarmSeverity.Critical, Message = "Gas detector at wellhead reads 12% LEL", RaisedAt = now.AddMinutes(-40) },
            new Alarm { Well = W("MLG-03"), Severity = AlarmSeverity.Medium, Message = "Flowline temperature 58 °C, above the 55 °C limit", RaisedAt = now.AddHours(-1) },
            new Alarm { Well = W("GDG-09"), Severity = AlarmSeverity.Low, Message = "Pump card shape changed: possible valve leak", RaisedAt = now.AddHours(-20) },
            new Alarm { Well = W("SPX-01"), Severity = AlarmSeverity.Low, Message = "RTU lost communication for 4 minutes", RaisedAt = now.AddDays(-1), AcknowledgedBy = Person("Jack"), AcknowledgedAt = now.AddDays(-1).AddMinutes(20) });

        // Work orders at every stage, each with the history that got it there.
        void Order(string well, string title, string description, Priority priority, WorkOrderType type, WorkOrderStatus status, int daysAgo, User raisedBy, params (string Action, User By, string? Note)[] steps)
        {
            var created = now.AddDays(-daysAgo);
            var wo = new WorkOrder
            {
                Well = W(well), Title = title, Description = description, Priority = priority, Type = type, Status = status, RaisedBy = raisedBy,
                CreatedAt = created, UpdatedAt = created.AddHours(steps.Length * 5), DueDate = DateOnly.FromDateTime(created.AddDays(10).UtcDateTime),
                EstimatedHours = rng.Next(2, 16),
            };
            db.WorkOrders.Add(wo);
            db.Activities.Add(new Activity { EntityType = "WorkOrder", EntityId = wo.Id, Action = "raised", ActorId = raisedBy.Id, ActorName = raisedBy.Name, At = created });
            for (var i = 0; i < steps.Length; i++)
                db.Activities.Add(new Activity { EntityType = "WorkOrder", EntityId = wo.Id, Action = steps[i].Action, Note = steps[i].Note, ActorId = steps[i].By.Id, ActorName = steps[i].By.Name, At = created.AddHours((i + 1) * 5) });
        }
        User jack = Person("Jack"), priya = Person("Priya"), sarah = Person("Sarah"), kirra = Person("Kirra"), liam = Person("Liam");
        Order("GDG-02", "Slow pumping unit to stop fluid pound", "Dyno card shows 58% fillage. Reduce from 7.2 to 5.5 SPM and fit a pump-off controller.", Priority.High, WorkOrderType.Predictive, WorkOrderStatus.Raised, 0, priya);
        Order("BRG-04", "Service gas separator", "Gas interference on the card and casing pressure rising. Inspect the downhole gas separator and vent casing.", Priority.Medium, WorkOrderType.Corrective, WorkOrderStatus.Reviewed, 1, liam, ("reviewed", priya, "Card confirms gas interference. Agreed."));
        Order("GDG-09", "Pull pump and replace travelling valve", "Card suggests a travelling valve leak. Workover rig needed for one day.", Priority.High, WorkOrderType.Corrective, WorkOrderStatus.Approved, 3, priya, ("reviewed", priya, null), ("approved", sarah, "Rig booked for Thursday."));
        Order("SPX-02", "Replace stuffing box packing", "Polished rod leaking at the stuffing box. Small oil film around the wellhead.", Priority.Medium, WorkOrderType.Corrective, WorkOrderStatus.InProgress, 4, jack, ("reviewed", priya, null), ("approved", sarah, null), ("in progress", jack, "Isolated and depressurised."));
        Order("GDG-07", "Gearbox oil change and inspection", "Quarterly gearbox service on the pumping unit.", Priority.Low, WorkOrderType.Preventive, WorkOrderStatus.InProgress, 2, jack, ("reviewed", priya, null), ("approved", sarah, null), ("in progress", jack, null));
        Order("MLG-03", "Find and fix gas leak at wellhead", "Detector alarm at 12% LEL. Leak survey with an OGI camera, then repair.", Priority.Critical, WorkOrderType.Corrective, WorkOrderStatus.Raised, 0, kirra);
        Order("GDG-01", "Belt replacement on pumping unit", "Belts worn and slipping on start-up.", Priority.Low, WorkOrderType.Preventive, WorkOrderStatus.Completed, 15, jack, ("reviewed", priya, null), ("approved", sarah, null), ("in progress", jack, null), ("completed", jack, "Belts replaced, tension checked after 2 hours."));
        Order("BRG-02", "Calibrate water flow meter", "Water meter reads 8% high against the tank gauge.", Priority.Low, WorkOrderType.Preventive, WorkOrderStatus.Completed, 22, liam, ("reviewed", priya, null), ("approved", sarah, null), ("in progress", liam, null), ("completed", liam, "Calibrated, now within 1%."));
        Order("SPX-05", "Upsize the ESP", "Engineer request to upsize the pump for more drawdown.", Priority.Medium, WorkOrderType.Predictive, WorkOrderStatus.Rejected, 9, priya, ("rejected", sarah, "No rig this quarter. Raise again in Q1."));
        Order("BRG-07", "Install pump-off controller", "Fluid pound on BRG-07. A pump-off controller would stop the unit when the barrel runs dry.", Priority.Medium, WorkOrderType.Predictive, WorkOrderStatus.Reviewed, 2, priya, ("reviewed", priya, null));

        void PermitFor(string well, PermitType type, PermitStatus status, string description, string hazards, string controls, User by, int hoursFromNow, double? lel, params (string Action, User By, string? Note)[] steps)
        {
            var from = now.AddHours(hoursFromNow);
            var p = new Permit
            {
                Well = W(well), Type = type, Status = status, Description = description, Hazards = hazards, Controls = controls, RequestedBy = by,
                GasTestRequired = type is PermitType.HotWork or PermitType.ConfinedSpace, GasTestLelPercent = lel,
                ValidFrom = from, ValidTo = from.AddHours(10), CreatedAt = now.AddHours(-6), UpdatedAt = now.AddHours(-1),
            };
            db.Permits.Add(p);
            db.Activities.Add(new Activity { EntityType = "Permit", EntityId = p.Id, Action = "requested", ActorId = by.Id, ActorName = by.Name, At = now.AddHours(-6) });
            for (var i = 0; i < steps.Length; i++)
                db.Activities.Add(new Activity { EntityType = "Permit", EntityId = p.Id, Action = steps[i].Action, Note = steps[i].Note, ActorId = steps[i].By.Id, ActorName = steps[i].By.Name, At = now.AddHours(-5 + i) });
        }
        PermitFor("SPX-02", PermitType.ColdWork, PermitStatus.Active, "Replace stuffing box packing on the pumping unit.", "Stored pressure, oil contact, moving parts.",
            "Unit stopped and brake on, isolation locked and tagged, tubing depressurised, nitrile gloves.", jack, -2, null, ("HSE checked", kirra, null), ("approved", sarah, null), ("active", jack, null));
        PermitFor("GDG-09", PermitType.HotWork, PermitStatus.HseChecked, "Weld a new guard bracket on the walking beam.", "Ignition source near a producing well, burns, fumes.",
            "Well shut in, continuous gas monitor, fire watch with extinguisher, hot work screen.", jack, 20, 0, ("HSE checked", kirra, "Gas test 0% LEL."));
        PermitFor("GDG-07", PermitType.ElectricalIsolation, PermitStatus.Requested, "Isolate the motor for the gearbox service.", "Electric shock, unexpected start.",
            "Isolate at the switchboard, lock and tag, test for dead.", jack, 4, null);
        PermitFor("BRG-04", PermitType.ConfinedSpace, PermitStatus.Requested, "Enter the separator pit to inspect the drain valve.", "Oxygen deficiency, H2S, engulfment.",
            "Gas test before entry and every 30 minutes, standby person, tripod and harness.", liam, 6, null);
        PermitFor("GDG-01", PermitType.WorkingAtHeight, PermitStatus.Closed, "Replace the horsehead bridle.", "Fall from the walking beam, dropped objects.",
            "Elevated work platform, harness, exclusion zone below.", jack, -30, null, ("HSE checked", kirra, null), ("approved", sarah, null), ("active", jack, null), ("closed", jack, "Work done, area clean."));

        // A year of HSE history, including the outback classic: a kangaroo strike on the access road.
        void Report(string field, string? well, IncidentType type, IncidentSeverity severity, string title, string description, int daysAgo, User by,
            bool lostTime = false, bool recordable = false, double? spill = null, IncidentStatus status = IncidentStatus.Closed, string? root = null, string? actions = null)
        {
            var at = now.AddDays(-daysAgo).AddHours(-rng.Next(0, 10));
            var i = new Incident
            {
                Field = fields.First(f => f.Code == field), Well = well is null ? null : W(well), Type = type, Severity = severity, Status = status, Title = title,
                Description = description, OccurredAt = at, LostTime = lostTime, Recordable = recordable || lostTime, SpillVolumeKl = spill,
                ReportedBy = by, Investigator = status == IncidentStatus.Reported ? null : kirra, RootCause = root, Actions = actions, CreatedAt = at.AddHours(1), UpdatedAt = at.AddDays(2),
            };
            db.Incidents.Add(i);
            db.Activities.Add(new Activity { EntityType = "Incident", EntityId = i.Id, Action = "reported", ActorId = by.Id, ActorName = by.Name, At = at.AddHours(1) });
            if (status != IncidentStatus.Reported)
                db.Activities.Add(new Activity { EntityType = "Incident", EntityId = i.Id, Action = "investigating", ActorId = kirra.Id, ActorName = kirra.Name, At = at.AddHours(5) });
            if (status == IncidentStatus.Closed)
                db.Activities.Add(new Activity { EntityType = "Incident", EntityId = i.Id, Action = "closed", ActorId = kirra.Id, ActorName = kirra.Name, At = at.AddDays(2) });
        }
        Report("GDG", null, IncidentType.VehicleWildlife, IncidentSeverity.Moderate, "Kangaroo strike on the Gidgee access road",
            "Light vehicle hit a kangaroo at dusk, 14 km from camp. Bull bar and radiator damaged. Driver unhurt.", 3, jack, status: IncidentStatus.Investigating);
        Report("MLG", "MLG-03", IncidentType.GasRelease, IncidentSeverity.High, "Gas detector alarm at MLG-03 wellhead",
            "Fixed detector read 12% LEL. Area cleared and upwind muster called.", 0, kirra, status: IncidentStatus.Reported);
        Report("SPX", "SPX-02", IncidentType.Spill, IncidentSeverity.Low, "Oil film around stuffing box",
            "About 0.4 kL of oily water inside the wellhead bund.", 5, jack, spill: 0.4, status: IncidentStatus.Investigating);
        Report("BRG", "BRG-02", IncidentType.NearMiss, IncidentSeverity.Low, "Dropped spanner from the walking beam platform", "A 300 mm spanner fell 3 m into the exclusion zone. Nobody below.", 18, liam,
            root: "Tool not tethered.", actions: "Tool lanyards issued for all work at height.");
        Report("GDG", "GDG-05", IncidentType.Injury, IncidentSeverity.Moderate, "Hand caught in pumping unit belt guard", "Operator's glove caught while checking belt tension. Two fingers fractured.", 64, jack,
            lostTime: true, root: "Guard opened with the unit running.", actions: "Isolation before guard removal added to the JSA. Interlocked guards ordered.");
        Report("BRG", null, IncidentType.VehicleWildlife, IncidentSeverity.Low, "Kangaroo strike near BRG-06 lease", "Minor damage to the front bar of the water truck.", 41, liam,
            root: "Travel at dusk on an unfenced lease road.", actions: "Dusk travel limited to 60 km/h. Whistles fitted to light vehicles.");
        Report("GDG", null, IncidentType.NearMiss, IncidentSeverity.Moderate, "Road train passed a stopped light vehicle on a blind crest", "Contractor road train overtook on the Strzelecki track near the lease turn-off.", 77, jack,
            root: "No UHF call before the turn-off.", actions: "UHF call points signposted. Contractor briefed.");
        Report("SPX", null, IncidentType.Environmental, IncidentSeverity.Low, "Dust from lease road over neighbouring paddock", "Landholder complaint after a dry week.", 95, priya,
            root: "Water cart out of service.", actions: "Second water cart on call during summer.");
        Report("BRG", "BRG-08", IncidentType.Spill, IncidentSeverity.Moderate, "Produced water overflow at transfer tank", "1.8 kL of produced water left the bund.", 130, liam, spill: 1.8,
            root: "High-level switch failed.", actions: "Switches now tested monthly. Bund drain kept closed.");
        Report("GDG", null, IncidentType.Injury, IncidentSeverity.Low, "Heat stress during a 46 °C afternoon", "Contractor felt dizzy after valve work. Treated on site and rested.", 180, kirra,
            recordable: true, root: "Work planned for the hottest part of the day.", actions: "Heavy work moved before 11:00 from November to March.");
        Report("MLG", null, IncidentType.NearMiss, IncidentSeverity.Low, "Snake in the meter hut", "King brown found under the panel during the morning round.", 210, jack,
            root: "Gap under the hut door.", actions: "Door sealed. Snake awareness talk at prestart.");
        Report("GDG", "GDG-03", IncidentType.PropertyDamage, IncidentSeverity.Low, "Flowline damaged by a grader", "Grader blade hit a shallow flowline. Line isolated, no release.", 260, liam,
            root: "Flowline not marked.", actions: "All flowline crossings marked and added to the dial-before-you-dig map.");
        Report("BRG", null, IncidentType.NearMiss, IncidentSeverity.Low, "Unsecured load on a utility", "Pipe spools shifted on the tray during transport.", 300, liam,
            root: "Straps not re-checked after the first stop.", actions: "Load check at every stop added to the journey plan.");

        // Two years of monthly emissions by source. Combustion and flaring follow production; methane falls as the leak programme works.
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-24);
        foreach (var f in fields)
        {
            var scale = f.Code switch { "GDG" => 12_200, "BRG" => 17_400, "SPX" => 4_600, _ => 2_900 };
            for (var m = 0; m < 24; m++)
            {
                var month = firstMonth.AddMonths(m);
                var trend = 1 - m * 0.006;
                var methaneTrend = 1 - m * 0.018;
                double Part(double share) => Math.Round(scale * share * trend * (1 + (rng.NextDouble() - 0.5) * 0.14), 0);
                var leaks = rng.Next(2, 9);
                db.Emissions.Add(new EmissionMonth
                {
                    Field = f, Month = month,
                    CombustionT = Part(0.52), FlaringT = Part(0.21),
                    VentingT = Math.Round(Part(0.15) * methaneTrend), FugitiveT = Math.Round(Part(0.12) * methaneTrend),
                    ProductionTj = Math.Round(scale * 0.41 * (1 + (rng.NextDouble() - 0.5) * 0.08), 0),
                    LeaksFound = leaks, LeaksRepaired = m == 23 ? leaks - rng.Next(1, 3) : leaks,
                });
            }
        }

        await db.SaveChangesAsync();
        log.LogInformation("Seeded demo data: {Fields} fields, {Wells} wells, {People} people", fields.Count, wells.Count, users.Count);
    }

    /// <summary>
    /// A demo that sits idle for a week would show a week-old dashboard. This adds the missing days, carrying each well's
    /// last rate forward, so the hosted demo always looks current.
    /// </summary>
    private static async Task TopUpAsync(AppDb db, ILogger log)
    {
        var last = await db.Production.MaxAsync(p => (DateOnly?)p.Date);
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        if (last is null || last >= yesterday) return;

        var rng = new Random();
        var lastRows = await db.Production.Where(p => p.Date == last).Include(p => p.Well).ToListAsync();
        for (var date = last.Value.AddDays(1); date <= yesterday; date = date.AddDays(1))
            foreach (var r in lastRows)
            {
                var running = r.Well.Status is WellStatus.Producing or WellStatus.Alarm;
                double Next(double v) => running ? Math.Round(Math.Max(v, 1) * (1 + (rng.NextDouble() - 0.5) * 0.1) * (v == 0 ? 0 : 1), 1) : 0;
                db.Production.Add(new ProductionDay { WellId = r.WellId, Date = date, OilBbl = Next(r.OilBbl), GasGj = Next(r.GasGj), WaterKl = Next(r.WaterKl), HoursOn = running ? 24 : 0 });
            }

        var lastMonth = await db.Emissions.MaxAsync(e => e.Month);
        var thisMonth = new DateOnly(yesterday.Year, yesterday.Month, 1);
        if (lastMonth < thisMonth)
        {
            var template = await db.Emissions.Where(e => e.Month == lastMonth).ToListAsync();
            for (var m = lastMonth.AddMonths(1); m <= thisMonth; m = m.AddMonths(1))
                db.Emissions.AddRange(template.Select(t => new EmissionMonth
                {
                    FieldId = t.FieldId, Month = m, CombustionT = t.CombustionT, FlaringT = t.FlaringT, VentingT = Math.Round(t.VentingT * 0.98),
                    FugitiveT = Math.Round(t.FugitiveT * 0.98), ProductionTj = t.ProductionTj, LeaksFound = t.LeaksFound, LeaksRepaired = t.LeaksRepaired,
                }));
        }

        await db.SaveChangesAsync();
        log.LogInformation("Topped up demo production from {From} to {To}", last.Value.AddDays(1), yesterday);
    }
}
