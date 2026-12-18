using Outback.Api.Data;

namespace Outback.Api.Features.Wells;

public record CardPoint(double Position, double Load);
public record Diagnosis(PumpCondition Condition, string Label, string Explanation, string Recommendation, double FillagePercent, double Confidence, Priority SuggestedPriority);
public record DynaCardView(Guid WellId, string WellCode, double StrokeLengthM, double StrokesPerMin, CardPoint[] Surface, CardPoint[] Pump, Diagnosis Diagnosis);

/// <summary>
/// A dynamometer card plots the load on the rod string against its position through one pump stroke.
/// Its shape tells an engineer what is happening at the bottom of the well. These cards are simulated
/// from each well's condition. In production they would come from the pumping unit's controller.
/// </summary>
public static class DynaCard
{
    private const int Points = 90;

    public static DynaCardView For(Well well)
    {
        var s = well.StrokeLengthM > 0 ? well.StrokeLengthM : 3.0;
        var fluidLoad = 18 + well.DepthM / 120.0;      // kN, grows with depth
        var rodWeight = 20 + well.DepthM / 55.0;        // kN, buoyant weight of the rods
        var rng = new Random(well.Code.Sum(c => c));

        var pump = new List<CardPoint>();
        // Upstroke: bottom to top. The travelling valve closes and the rods pick up the fluid load.
        for (var i = 0; i <= Points; i++)
        {
            var x = s * i / Points;
            var f = x / s;
            var load = well.Condition switch
            {
                // A leaking travelling valve lets fluid slip back, so the load builds slowly and sags before the top.
                PumpCondition.ValveLeak => fluidLoad * Smooth(f / 0.35) * (1 - 0.28 * Smooth((f - 0.55) / 0.45)),
                _ => fluidLoad * Smooth(f / 0.08),
            };
            pump.Add(new(x, load));
        }
        // Downstroke: top to bottom. The load should fall at once as the standing valve closes.
        var dropAt = well.Condition switch
        {
            PumpCondition.FluidPound => 0.42,       // the plunger hits fluid late: a sharp drop part-way down
            PumpCondition.GasInterference => 0.75,  // gas compresses first: a slow, curved drop
            _ => 0.97,
        };
        for (var i = 0; i <= Points; i++)
        {
            var x = s * (1 - (double)i / Points);
            var f = x / s;
            var load = well.Condition switch
            {
                PumpCondition.FluidPound => f > dropAt ? fluidLoad * 0.96 : fluidLoad * 0.96 * Smooth((f - dropAt + 0.06) / 0.06),
                PumpCondition.GasInterference => fluidLoad * Math.Pow(Math.Clamp((f - 0.25) / (dropAt - 0.25), 0, 1), 2.2),
                PumpCondition.ValveLeak => fluidLoad * 0.72 * Smooth((f - 0.9) / 0.1),
                _ => fluidLoad * Smooth((f - 0.92) / 0.08),
            };
            pump.Add(new(x, load));
        }

        // The surface card adds the rod weight and the stretch and bounce of a long steel string.
        var surface = pump.Select((p, i) =>
        {
            var phase = (double)i / pump.Count;
            var bounce = 4.2 * Math.Sin(phase * Math.PI * 4) * (1 - 0.5 * phase);
            var inertia = phase < 0.5 ? 3.5 : -3.5;
            var noise = (rng.NextDouble() - 0.5) * 0.8;
            var stretch = s * 0.06 * Math.Sin(phase * Math.PI * 2);
            return new CardPoint(Math.Round(Math.Clamp(p.Position + stretch, 0, s), 3), Math.Round(rodWeight + p.Load * 0.97 + bounce + inertia + noise, 2));
        }).ToArray();

        return new DynaCardView(well.Id, well.Code, s, well.StrokesPerMin, surface,
            pump.Select(p => new CardPoint(Math.Round(p.Position, 3), Math.Round(p.Load, 2))).ToArray(), Diagnose(well));
    }

    public static Diagnosis Diagnose(Well well) => well.Condition switch
    {
        PumpCondition.FluidPound => new(well.Condition, "Fluid pound",
            "The pump barrel is only partly filling, so the plunger hits the fluid part-way down the stroke. This shocks the rods and gearbox.",
            "Slow the unit down or shorten its run time, and check the fluid level with an echometer.", 58, 0.91, Priority.High),
        PumpCondition.GasInterference => new(well.Condition, "Gas interference",
            "Free gas is entering the pump. It compresses at the start of the downstroke, so the load falls slowly instead of at once.",
            "Check the gas separator and lower the pump intake if the well allows. Vent the casing gas.", 71, 0.84, Priority.Medium),
        PumpCondition.ValveLeak => new(well.Condition, "Travelling valve leak",
            "Fluid slips back past the travelling valve on the upstroke, so the load builds slowly and fades before the top of the stroke.",
            "Plan a pump change. Run a valve check first to confirm.", 88, 0.79, Priority.High),
        _ => new(well.Condition, "Full pump",
            "The card is a full rectangle: the barrel fills on every stroke and the valves hold.",
            "No action needed. Keep the routine checks.", 97, 0.95, Priority.Low),
    };

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
