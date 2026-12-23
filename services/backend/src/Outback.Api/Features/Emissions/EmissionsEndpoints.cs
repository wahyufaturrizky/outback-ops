using Microsoft.EntityFrameworkCore;
using Outback.Api.Common;
using Outback.Api.Data;

namespace Outback.Api.Features.Emissions;

public record EmissionPoint(DateOnly Month, double CombustionT, double FlaringT, double VentingT, double FugitiveT, double TotalT, double ProductionTj, double IntensityKgPerGj);
public record FacilityView(Guid FieldId, string Code, string Name, string State, double Last12MonthsT, double BaselineT, bool Covered,
    double HeadroomT, double IntensityKgPerGj, double MethaneSharePercent, int LeaksFound, int LeaksRepaired);
public record EmissionsSummary(double Last12MonthsT, double Previous12MonthsT, double IntensityKgPerGj, double PreviousIntensityKgPerGj,
    double MethaneSharePercent, int OpenLeaks, double ThresholdT, double BaselineDeclinePercent, EmissionPoint[] Months, FacilityView[] Facilities);

public static class EmissionsEndpoints
{
    /// <summary>Facilities above this many tonnes CO2-e of scope 1 emissions a year are covered by the Safeguard Mechanism.</summary>
    public const double SafeguardThresholdT = 100_000;
    /// <summary>Safeguard baselines fall by this much each year to 2030.</summary>
    public const double BaselineDeclinePercent = 4.9;

    public static async Task<EmissionsSummary> SummaryAsync(AppDb db)
    {
        var all = await db.Emissions.Include(e => e.Field).OrderBy(e => e.Month).ToListAsync();
        if (all.Count == 0) throw AppException.NotFound("Emissions data");
        var last = all.Max(e => e.Month);
        var yearStart = last.AddMonths(-11);
        var prevStart = last.AddMonths(-23);

        static double Total(EmissionMonth e) => e.CombustionT + e.FlaringT + e.VentingT + e.FugitiveT;
        static double Intensity(IEnumerable<EmissionMonth> rows)
        {
            var tj = rows.Sum(r => r.ProductionTj);
            return tj == 0 ? 0 : Math.Round(rows.Sum(Total) * 1000 / (tj * 1000), 2); // tonnes per TJ = kg per GJ
        }

        var months = all.GroupBy(e => e.Month).Select(g => new EmissionPoint(g.Key,
            Math.Round(g.Sum(e => e.CombustionT)), Math.Round(g.Sum(e => e.FlaringT)), Math.Round(g.Sum(e => e.VentingT)), Math.Round(g.Sum(e => e.FugitiveT)),
            Math.Round(g.Sum(Total)), Math.Round(g.Sum(e => e.ProductionTj)), Intensity(g))).ToArray();

        var year = all.Where(e => e.Month >= yearStart).ToList();
        var prev = all.Where(e => e.Month >= prevStart && e.Month < yearStart).ToList();
        var facilities = year.GroupBy(e => e.Field).OrderBy(g => g.Key.Code).Select(g =>
        {
            var total = g.Sum(Total);
            return new FacilityView(g.Key.Id, g.Key.Code, g.Key.Name, g.Key.State, Math.Round(total), g.Key.SafeguardBaselineT,
                g.Key.SafeguardBaselineT > 0, Math.Round(g.Key.SafeguardBaselineT - total), Intensity(g),
                Math.Round(total == 0 ? 0 : g.Sum(e => e.VentingT + e.FugitiveT) / total * 100, 1),
                g.Sum(e => e.LeaksFound), g.Sum(e => e.LeaksRepaired));
        }).ToArray();

        var yearTotal = year.Sum(Total);
        return new EmissionsSummary(Math.Round(yearTotal), Math.Round(prev.Sum(Total)), Intensity(year), Intensity(prev),
            Math.Round(yearTotal == 0 ? 0 : year.Sum(e => e.VentingT + e.FugitiveT) / yearTotal * 100, 1),
            year.Sum(e => e.LeaksFound - e.LeaksRepaired), SafeguardThresholdT, BaselineDeclinePercent, months, facilities);
    }

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/emissions", SummaryAsync).WithTags("Emissions").RequireAuthorization(Permission.ViewOperations).ProducesProblem(404);
    }
}
