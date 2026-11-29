using System.Text.RegularExpressions;
using RodongSinmunUnspun.Models;

namespace RodongSinmunUnspun.Services;

public sealed record UnspinAnalysis(
    string Headline,
    string Excerpt,
    IReadOnlyList<string> SignalSentences,
    IReadOnlyList<string> StrippedSentences,
    IReadOnlyList<string> DetectedTechniques,
    string SuggestedEditorialNote,
    int StrippedCount,
    int TotalSentences,
    IReadOnlyList<SentenceEvaluation> Evaluations);

public interface IUnspinEngine
{
    Task<UnspinAnalysis> UnspinAsync(
        string rawTitle,
        IReadOnlyList<string> paragraphs,
        CancellationToken ct = default);
}

public static partial class EditorialAnalyzer
{
    public static string BuildShortExcerpt(IReadOnlyList<string> signalSentences, string fallbackHeadline, int maxLength = 280)
    {
        if (signalSentences.Count == 0)
            return $"{fallbackHeadline} (Source: DPRK state media / KCNA — no independent factual details extracted).";

        var combined = string.Empty;
        foreach (var s in signalSentences)
        {
            var candidate = string.IsNullOrEmpty(combined) ? s : $"{combined} {s}";
            if (candidate.Length <= maxLength)
            {
                combined = candidate;
            }
            else if (string.IsNullOrEmpty(combined))
            {
                combined = candidate[..(maxLength - 1)].TrimEnd() + "…";
                break;
            }
            else
            {
                break;
            }
        }

        return combined;
    }

    public static IReadOnlyList<string> DetectPropagandaTechniques(IReadOnlyList<string> strippedSentences)
    {
        if (strippedSentences.Count == 0)
            return [];

        var joined = string.Join(" ", strippedSentences);
        var techniques = new List<string>();

        if (CultRegex().IsMatch(joined))
            techniques.Add("Personality cult & infallible leadership framing");
        if (MobilizationRegex().IsMatch(joined))
            techniques.Add("Ideological and economic mobilization slogans");
        if (HostileRegex().IsMatch(joined))
            techniques.Add("Hostile framing & anti-Western / external adversary rhetoric");
        if (VictoryRegex().IsMatch(joined))
            techniques.Add("Ideological triumphalism & claimed invincibility");

        if (techniques.Count == 0)
            techniques.Add("Formulaic state-media framing");

        return techniques;
    }

    public static string BuildSuggestedEditorialNote(
        string headline,
        IReadOnlyList<string> signalSentences,
        IReadOnlyList<string> techniques)
    {
        var contextText = $"{headline} {string.Join(" ", signalSentences)}";
        var parts = new List<string>
        {
            "What the article doesn't say: This report comes exclusively from North Korean state media (Rodong Sinmun / KCNA) and cannot be independently verified."
        };

        if (MassOrgIdeologyRegex().IsMatch(contextText))
        {
            parts.Add("It omits that mass organizations in North Korea (such as the Socialist Women's Union and General Federation of Trade Unions) operate under strict Workers' Party control, with mandatory participation and no independent labor representation.");
        }
        else if (EconomyConstructionRegex().IsMatch(contextText))
        {
            parts.Add("It omits independent data on funding, labor conditions, supply bottlenecks, and real living standards in North Korea amid international sanctions.");
        }
        else if (DiplomacyRegex().IsMatch(contextText))
        {
            parts.Add("It presents engagements strictly from Pyongyang's official perspective, leaving out concrete obligations, verification mechanisms, and relevant UN sanctions context.");
        }
        else if (MilitaryRegex().IsMatch(contextText))
        {
            parts.Add("It leaves out defense-spending trade-offs against civilian needs and regional security assessments from neighboring countries.");
        }
        else if (TourismHeritageRegex().IsMatch(contextText))
        {
            parts.Add("While highlighting scenic or cultural sites, it omits strict domestic travel controls on North Korean citizens and tight state restrictions on foreign tourism.");
        }
        else
        {
            parts.Add("It lacks independent reporting, unscripted public perspectives, and broader context on domestic restrictions in the DPRK.");
        }

        if (techniques.Count > 0)
        {
            parts.Add($"Propaganda techniques flagged for AI & editorial review: {string.Join("; ", techniques)}.");
        }

        return string.Join(" ", parts);
    }

    [GeneratedRegex(@"\b(respected comrade|respected general secretary|great leader|supreme leader|kim jong un|kim il sung|kim jong il|benevolent|field guidance|fatherly)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CultRegex();

    [GeneratedRegex(@"\b(juche|songun|self-reliance|single-minded unity|speed battle|all-people|socialist construction|revolutionary spirit)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MobilizationRegex();

    [GeneratedRegex(@"\b(imperialist|hostile forces|u\.s\.|puppet|warmonger|aggression|confrontation)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HostileRegex();

    [GeneratedRegex(@"\b(immortal exploits?|invincible|iron-willed|ever-victorious|miracle|monumental)\b", RegexOptions.IgnoreCase)]
    private static partial Regex VictoryRegex();

    [GeneratedRegex(@"\b(factory|construction|housing|flats|farm|agricultur\w*|production|economy|industry|ministry|workers|commodity|exhibition)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EconomyConstructionRegex();

    [GeneratedRegex(@"\b(women[’']s union|trade union|youth league|story-telling|revolutionary site|revolutionary battle site)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MassOrgIdeologyRegex();

    [GeneratedRegex(@"\b(russia|china|delegation|cooperation|committee|protocol|ambassador|diplomatic|minister|foreign)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DiplomacyRegex();

    [GeneratedRegex(@"\b(missile|nuclear|military|army|defense|weapon|test|artillery|strategic)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MilitaryRegex();

    [GeneratedRegex(@"\b(scenic spot|living monument|tourism|mt kumgang|mt chilbo|temple|historic relic|beauty spot)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TourismHeritageRegex();
}

public sealed partial class BaselineUnspinEngine : IUnspinEngine
{
    private static readonly Regex PropagandaRegex = BuildPropagandaRegex();

    public Task<UnspinAnalysis> UnspinAsync(
        string rawTitle,
        IReadOnlyList<string> paragraphs,
        CancellationToken ct = default)
    {
        var sentences = paragraphs
            .SelectMany(p => Regex.Split(p, @"(?<=[.!?])\s+"))
            .Select(s => s.Trim())
            .Where(s => s.Length > 15)
            .ToList();

        var signal = new List<string>();
        var stripped = new List<string>();
        var evals = new List<SentenceEvaluation>();

        foreach (var sentence in sentences)
        {
            var isProp = PropagandaRegex.IsMatch(sentence);
            evals.Add(new SentenceEvaluation(sentence, isProp, isProp ? 0.90f : 0.10f, isProp ? 2.0f : -2.0f));
            if (isProp)
                stripped.Add(sentence);
            else
                signal.Add(sentence);
        }

        var cleanHeadline = string.IsNullOrWhiteSpace(rawTitle) ||
                            rawTitle.Trim().Equals("Rodong Sinmun", StringComparison.OrdinalIgnoreCase)
            ? "Rodong Sinmun Dispatch"
            : rawTitle.Trim();

        var excerpt = EditorialAnalyzer.BuildShortExcerpt(signal, cleanHeadline);
        var techniques = EditorialAnalyzer.DetectPropagandaTechniques(stripped);
        var note = EditorialAnalyzer.BuildSuggestedEditorialNote(cleanHeadline, signal, techniques);

        return Task.FromResult(new UnspinAnalysis(
            cleanHeadline, excerpt, signal, stripped, techniques, note, stripped.Count, sentences.Count, evals));
    }

    [GeneratedRegex(
        @"\b(juche|paektu|songun|respected comrade|great leader|supreme leader|benevolent|immortal exploits?|invincible|iron-willed|single-minded unity|kim il sung|kim jong il)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildPropagandaRegex();
}
