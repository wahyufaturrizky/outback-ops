using Outback.Api.Data;

namespace Outback.Api.Common;

/// <summary>
/// One step a record can take, who may take it, and from which statuses.
/// The same list drives the checks on the server and the buttons in the web app.
/// </summary>
public record Step<TStatus>(
    string Action,
    string Label,
    TStatus[] From,
    TStatus To,
    string[] AnyOf,
    bool NotBySubmitter = false,
    bool NoteRequired = false,
    string Tone = "primary") where TStatus : struct, Enum;

/// <summary>What the web app needs to draw one action button.</summary>
public record ActionView(string Action, string Label, bool NoteRequired, string Tone);

/// <summary>The body of any workflow action. Each step reads only the fields it needs.</summary>
public record ActionInput(string? Note, double? GasTestLelPercent, string? RootCause, string? Actions);

public static class Workflow
{
    public static ActionView[] Allowed<T>(IEnumerable<Step<T>> steps, T status, CurrentUser me, Guid submitterId) where T : struct, Enum =>
        steps.Where(s => s.From.Contains(status) && s.AnyOf.Any(me.Can) && !(s.NotBySubmitter && submitterId == me.Id))
            .Select(s => new ActionView(s.Action, s.Label, s.NoteRequired, s.Tone))
            .ToArray();

    /// <summary>Finds the step and checks that this person may take it now. Throws a clear message when not.</summary>
    public static Step<T> Resolve<T>(IEnumerable<Step<T>> steps, string action, T status, CurrentUser me, Guid submitterId, string noun, ActionInput input)
        where T : struct, Enum
    {
        var step = steps.FirstOrDefault(s => s.Action == action) ?? throw AppException.NotFound($"The action '{action}'");
        if (!step.AnyOf.Any(me.Can))
            throw AppException.Forbidden($"A {Permission.Label(me.Role).ToLowerInvariant()} cannot {step.Label.ToLowerInvariant()} a {noun}.");
        if (!step.From.Contains(status))
            throw AppException.Conflict($"This {noun} is {Words(status.ToString())}, so it cannot be {Past(step.Action)} now.");
        if (step.NotBySubmitter && submitterId == me.Id)
            throw AppException.Forbidden($"You raised this {noun}, so someone else has to {step.Label.ToLowerInvariant()} it.");
        if (step.NoteRequired && string.IsNullOrWhiteSpace(input.Note))
            throw AppException.Invalid("Add a note that says why.");
        return step;
    }

    public static Activity Record(string entityType, Guid entityId, string action, User actor, string? note) => new()
    {
        EntityType = entityType,
        EntityId = entityId,
        Action = action,
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        ActorId = actor.Id,
        ActorName = actor.Name,
    };

    /// <summary>"InProgress" → "in progress".</summary>
    public static string Words(string pascal) =>
        string.Concat(pascal.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()))
            .Replace("hse", "HSE");

    private static string Past(string action) => action switch
    {
        "hse-check" => "HSE-checked",
        "start" => "started",
        "close" => "closed",
        "investigate" => "taken for investigation",
        _ => action.EndsWith('e') ? action + "d" : action + "ed",
    };
}
