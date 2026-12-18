using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Outback.Api.Data;

namespace Outback.Api.Features.Telemetry;

public record Reading(
    Guid WellId, string Code, DateTimeOffset At, bool Running,
    double Spm, double MotorLoadPct, double TubingKpa, double CasingKpa, double FlowTempC,
    double OilBpd, double GasGjd, double WaterKld);

[Authorize]
public class TelemetryHub : Hub;

/// <summary>The latest reading for each well, shared by the simulator, the hub and the REST endpoint.</summary>
public class TelemetryState
{
    public ConcurrentDictionary<Guid, Reading> Latest { get; } = new();
}

/// <summary>
/// Stands in for the SCADA feed: every two seconds it makes a reading for each well and pushes all of them to the browsers.
/// </summary>
public class TelemetrySimulator(IServiceScopeFactory scopes, IHubContext<TelemetryHub> hub, TelemetryState state, ILogger<TelemetrySimulator> log)
    : BackgroundService
{
    private record Profile(Guid Id, string Code, WellStatus Status, LiftType Lift, PumpCondition Condition, double Spm, double Oil, double Gas, double Water, int Depth);

    private readonly Random _rng = new();
    private List<Profile> _wells = [];
    private DateTimeOffset _loadedAt = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        do
        {
            try
            {
                if (DateTimeOffset.UtcNow - _loadedAt > TimeSpan.FromSeconds(30)) await LoadAsync(ct);
                var readings = _wells.Select(Next).ToArray();
                foreach (var r in readings) state.Latest[r.WellId] = r;
                await hub.Clients.All.SendAsync("readings", readings, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogWarning(e, "Telemetry tick failed");
            }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    /// <summary>Reloads the wells now and then, so a status change shows up in the readings.</summary>
    private async Task LoadAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-8));
        var rates = await db.Production.Where(p => p.Date >= since && p.HoursOn > 0)
            .GroupBy(p => p.WellId)
            .Select(g => new { g.Key, Oil = g.Average(p => p.OilBbl), Gas = g.Average(p => p.GasGj), Water = g.Average(p => p.WaterKl) })
            .ToDictionaryAsync(x => x.Key, ct);
        _wells = await db.Wells.OrderBy(w => w.Code)
            .Select(w => new Profile(w.Id, w.Code, w.Status, w.Lift, w.Condition, w.StrokesPerMin, 0, 0, 0, w.DepthM))
            .ToListAsync(ct);
        _wells = _wells.Select(w => rates.TryGetValue(w.Id, out var r) ? w with { Oil = r.Oil, Gas = r.Gas, Water = r.Water } : w).ToList();
        _loadedAt = DateTimeOffset.UtcNow;
    }

    private Reading Next(Profile w)
    {
        var running = w.Status is WellStatus.Producing or WellStatus.Alarm;
        var t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        double Wobble(double size, double period) => size * Math.Sin(t / period + w.Code.Length) + size * 0.6 * (_rng.NextDouble() - 0.5);

        if (!running)
            return new(w.Id, w.Code, DateTimeOffset.UtcNow, false, 0, 0, 180 + Wobble(4, 40), 950 + Wobble(10, 60), 24 + Wobble(0.5, 90), 0, 0, 0);

        var load = w.Lift == LiftType.RodPump ? 68 + Wobble(5, 7) : 54 + Wobble(3, 11);
        if (w.Condition == PumpCondition.FluidPound) load += 12 + Math.Abs(Wobble(9, 2)); // shock loads
        if (w.Status == WellStatus.Alarm) load += 22;
        var casing = 620 + w.Depth / 6.0 + Wobble(15, 20) + (w.Condition == PumpCondition.GasInterference ? 180 : 0);

        return new(w.Id, w.Code, DateTimeOffset.UtcNow, true,
            Spm: w.Lift == LiftType.RodPump ? Math.Round(w.Spm + Wobble(0.15, 5), 2) : 0,
            MotorLoadPct: Math.Round(Math.Clamp(load, 0, 130), 1),
            TubingKpa: Math.Round(1350 + Wobble(40, 9), 0),
            CasingKpa: Math.Round(casing, 0),
            FlowTempC: Math.Round(46 + Wobble(1.2, 30) + (w.Status == WellStatus.Alarm ? 9 : 0), 1),
            OilBpd: Math.Round(Math.Max(0, w.Oil * (1 + Wobble(0.04, 6))), 1),
            GasGjd: Math.Round(Math.Max(0, w.Gas * (1 + Wobble(0.03, 8))), 1),
            WaterKld: Math.Round(Math.Max(0, w.Water * (1 + Wobble(0.05, 10))), 1));
    }
}
