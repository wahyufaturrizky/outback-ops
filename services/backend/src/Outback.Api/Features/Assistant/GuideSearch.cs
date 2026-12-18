using System.Text.RegularExpressions;
using Outback.Api.Data;

namespace Outback.Api.Features.Assistant;

/// <summary>One section of a guide, small enough to show as a source. <c>Audience</c> is empty when everyone may read it.</summary>
public record Passage(string Guide, string Section, IReadOnlyList<Role> Audience, string Text)
{
    public bool ReadableBy(Role role) => Audience.Count == 0 || Audience.Contains(role);
}

/// <summary>
/// Finds the guide sections that fit a question. It ranks by words (BM25) and by meaning (embeddings) and merges both
/// rankings. Without an embedding model it ranks by words alone. A few dozen sections fit in memory. Thousands would
/// belong in PostgreSQL with pgvector.
/// </summary>
public partial class GuideSearch(ModelGateway gateway)
{
    private static readonly HashSet<string> Common = [.. ("a about after am an and any are as at be been by can could did do does for from " +
        "get give had has have how i if in is it its long me much my need of on or our please should so some tell that the their them " +
        "then there they this to up us was we what when where which who why will with would you your").Split(' ')];

    /// <summary>Keeps one ranking's first place from outweighing agreement between both. The usual value.</summary>
    private const int Fusion = 60;

    private readonly IReadOnlyList<Passage> _passages = Load();
    private IReadOnlyList<Dictionary<string, int>>? _words;
    private Dictionary<string, int>? _spread;
    private double _averageLength;
    private List<float[]>? _vectors;

    public IReadOnlyList<Passage> All => _passages;

    /// <summary>Filtered by audience before ranking, so a question can never reach a section its asker may not read.</summary>
    public async Task<List<Passage>> FindAsync(string question, Role role, int limit, CancellationToken ct)
    {
        Index();
        var allowed = Enumerable.Range(0, _passages.Count).Where(i => _passages[i].ReadableBy(role)).ToList();
        var asked = Count(question).Keys.ToList();
        var byWords = allowed.Select(i => (i, Score: WordScore(asked, i))).Where(x => x.Score > 0).ToDictionary(x => x.i, x => x.Score);

        var merged = new Dictionary<int, double>();
        AddRanking(merged, byWords);
        AddRanking(merged, await MeaningScoresAsync(question, allowed, ct));
        return merged.OrderByDescending(e => e.Value).Take(limit).Select(e => _passages[e.Key]).ToList();
    }

    /// <summary>True when most of the question's words appear in one section, which makes it safe to quote unread.</summary>
    public bool Answers(string question, Passage passage)
    {
        Index();
        var asked = Count(question).Keys.ToList();
        var known = _words![IndexOf(passage)];
        var shared = asked.Count(known.ContainsKey);
        return shared > 0 && shared * 2 >= asked.Count;
    }

    private int IndexOf(Passage passage) => _passages.ToList().FindIndex(p => p.Guide == passage.Guide && p.Section == passage.Section);

    private void Index()
    {
        if (_words is not null) return;
        var words = _passages.Select(p => Count($"{p.Section} {p.Section} {p.Guide} {p.Text}")).ToList();
        var spread = new Dictionary<string, int>();
        foreach (var section in words)
            foreach (var word in section.Keys) spread[word] = spread.GetValueOrDefault(word) + 1;
        _averageLength = words.Average(w => w.Values.Sum());
        _spread = spread;
        _words = words;
    }

    private double WordScore(List<string> asked, int index)
    {
        var section = _words![index];
        var length = section.Values.Sum();
        double score = 0;
        foreach (var word in asked)
        {
            if (!section.TryGetValue(word, out var times)) continue;
            var found = _spread![word];
            var rarity = Math.Log(1 + (_passages.Count - found + 0.5) / (found + 0.5));
            score += rarity * times * 2.2 / (times + 1.2 * (0.25 + 0.75 * length / _averageLength));
        }
        return score;
    }

    private async Task<Dictionary<int, double>> MeaningScoresAsync(string question, List<int> allowed, CancellationToken ct)
    {
        // nomic-embed-text expects these prefixes. Other models treat them as ordinary words.
        _vectors ??= await gateway.EmbedAsync(_passages.Select(p => $"search_document: {p.Section}. {p.Text}").ToList(), ct);
        if (_vectors is null) return [];
        var query = (await gateway.EmbedAsync([$"search_query: {question}"], ct))?.FirstOrDefault();
        return query is null ? [] : allowed.ToDictionary(i => i, i => Cosine(query, _vectors[i]));
    }

    private static void AddRanking(Dictionary<int, double> merged, Dictionary<int, double> scores)
    {
        var rank = 0;
        foreach (var (index, _) in scores.OrderByDescending(e => e.Value))
            merged[index] = merged.GetValueOrDefault(index) + 1.0 / (Fusion + ++rank);
    }

    private static double Cosine(float[] a, float[] b)
    {
        double dot = 0, sizeA = 0, sizeB = 0;
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            dot += a[i] * b[i];
            sizeA += a[i] * a[i];
            sizeB += b[i] * b[i];
        }
        return dot / (Math.Sqrt(sizeA) * Math.Sqrt(sizeB) + 1e-9);
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotWord();

    private static Dictionary<string, int> Count(string text) =>
        NotWord().Split(text.ToLowerInvariant()).Where(w => w.Length > 1 && !Common.Contains(w)).Select(Stem)
            .GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>Enough to match "permits" with "permit" and "approval" with "approve".</summary>
    private static string Stem(string word)
    {
        foreach (var ending in new[] { "ting", "ted", "ing", "ed", "es", "al", "s" })
            if (word.EndsWith(ending) && word.Length - ending.Length >= 4)
            {
                var cut = word[..^ending.Length];
                return cut.EndsWith('e') ? cut[..^1] : cut;
            }
        return word.Length > 4 && word.EndsWith('e') ? word[..^1] : word;
    }

    /// <summary>
    /// Guides are Markdown files embedded in the API. The first line is the title, the second says who may read it:
    /// <c>audience: everyone</c>, or role names separated by commas. Each <c>## heading</c> starts a section.
    /// </summary>
    private static List<Passage> Load()
    {
        var assembly = typeof(GuideSearch).Assembly;
        var found = new List<Passage>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.Contains(".Knowledge.") && n.EndsWith(".md")).Order())
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            var parts = Regex.Split(reader.ReadToEnd(), "(?m)^## ");
            var header = parts[0].Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var guide = header[0].TrimStart('#', ' ');
            var audienceLine = header.FirstOrDefault(l => l.StartsWith("audience:")) ?? throw new InvalidOperationException($"Guide {name} needs an audience line.");
            var audience = audienceLine["audience:".Length..].Trim();
            IReadOnlyList<Role> roles = audience == "everyone" ? [] : audience.Split(',', StringSplitOptions.TrimEntries).Select(Enum.Parse<Role>).ToList();
            foreach (var part in parts.Skip(1))
            {
                var end = part.IndexOf('\n');
                found.Add(new Passage(guide, part[..end].Trim(), roles, part[end..].Trim()));
            }
        }
        return found;
    }
}
