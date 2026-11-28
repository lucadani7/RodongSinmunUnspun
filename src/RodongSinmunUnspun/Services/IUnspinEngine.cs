using System.Text.RegularExpressions;

namespace RodongSinmunUnspun.Services;

public interface IUnspinEngine
{
    Task<(string Headline, IReadOnlyList<string> Signal, int StrippedCount, int TotalCount)> UnspinAsync(
        string rawTitle,
        IReadOnlyList<string> paragraphs,
        CancellationToken ct = default);
}

public sealed partial class BaselineUnspinEngine : IUnspinEngine
{
    private static readonly Regex PropagandaRegex = BuildPropagandaRegex();

    public Task<(string Headline, IReadOnlyList<string> Signal, int StrippedCount, int TotalCount)> UnspinAsync(
        string rawTitle,
        IReadOnlyList<string> paragraphs,
        CancellationToken ct = default)
    {
        var sentences = paragraphs
            .SelectMany(p => Regex.Split(p, @"(?<=[.!?])\s+"))
            .Select(s => s.Trim())
            .Where(s => s.Length > 20)
            .ToList();

        var signal = new List<string>();
        var stripped = 0;

        foreach (var sentence in sentences)
        {
            if (PropagandaRegex.IsMatch(sentence))
                stripped++;
            else
                signal.Add(sentence);
        }

        var cleanHeadline = string.IsNullOrWhiteSpace(rawTitle)
            ? "Rodong Sinmun Dispatch"
            : rawTitle.Trim();

        return Task.FromResult<(string, IReadOnlyList<string>, int, int)>(
            (cleanHeadline, signal, stripped, sentences.Count));
    }

    [GeneratedRegex(
        @"\b(juche|paektu|songun|respected comrade|great leader|supreme leader|benevolent|immortal exploits?|invincible|iron-willed|single-minded unity|kim il sung|kim jong il)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildPropagandaRegex();
}