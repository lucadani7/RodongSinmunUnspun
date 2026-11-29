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
    IReadOnlyList<SentenceEvaluation> Evaluations,
    string? NoExcerptReason);

/// <summary>Sent to NK Lens when there is no excerpt, so an editor knows why.</summary>
public static class NoExcerptReasons
{
    /// <summary>The page had no article text: the Rodong Sinmun site often loads very slowly or not at all.</summary>
    public const string TextNotFound = "text_not_found";

    /// <summary>Every sentence of the article was propaganda: nothing factual to quote.</summary>
    public const string PropagandaOnly = "propaganda_only";
}

public interface IUnspinEngine
{
    Task<UnspinAnalysis> UnspinAsync(
        string rawTitle,
        IReadOnlyList<string> paragraphs,
        CancellationToken ct = default);
}

public static partial class EditorialAnalyzer
{
    /// <summary>
    /// Splits paragraphs into sentences without cutting after abbreviations such as "Nov.",
    /// "Mt." or "U.S.", which are common in state-media dispatches.
    /// </summary>
    public static IReadOnlyList<string> SplitSentences(IEnumerable<string> paragraphs) =>
        paragraphs
            .SelectMany(p => SentenceSplitRegex().Split(p))
            .Select(s => s.Trim())
            .Where(s => s.Length > 15)
            .ToList();

    /// <summary>
    /// Whole sentences only, never cut in the middle: as many as fit in maxLength, and always at
    /// least the first one, even when it is longer.
    /// </summary>
    public static string BuildShortExcerpt(IReadOnlyList<string> signalSentences, string fallbackHeadline, int maxLength = 400)
    {
        // No factual sentence: the caller explains why (see NoExcerptReasons) instead of a made-up text.
        if (signalSentences.Count == 0)
            return string.Empty;

        var combined = signalSentences[0];
        foreach (var s in signalSentences.Skip(1))
        {
            var candidate = $"{combined} {s}";
            if (candidate.Length > maxLength)
                break;

            combined = candidate;
        }

        return combined;
    }

    /// <summary>Why there is no excerpt, or null when there is one.</summary>
    public static string? NoExcerptReason(int totalSentences, int signalCount) => (totalSentences, signalCount) switch
    {
        (0, _) => NoExcerptReasons.TextNotFound,
        (_, 0) => NoExcerptReasons.PropagandaOnly,
        _ => null,
    };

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
            // No "What the article doesn't say:" prefix: NK Lens shows the note under that heading.
            "This report comes exclusively from Rodong Sinmun, the newspaper of the Workers' Party of Korea, and cannot be independently verified."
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

        // The detected techniques are returned separately, for the editor; readers do not need them.

        return string.Join(" ", parts);
    }

    // A sentence ends at . ! or ? followed by a space and a capital letter or a quote, unless
    // the word before the dot is a known abbreviation or a single capital letter (initials).
    [GeneratedRegex(@"(?<!\b(?:Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec|Mr|Mrs|Ms|Dr|Prof|No|Nos|Mt|St|Gen|Col|Lt|Maj|Capt|vs|etc|U\.S|U\.N|[A-Z])\.)(?<=[.!?])\s+(?=[\p{Lu}""“‘'(])")]
    private static partial Regex SentenceSplitRegex();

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
        var sentences = EditorialAnalyzer.SplitSentences(paragraphs);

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
            cleanHeadline, excerpt, signal, stripped, techniques, note, stripped.Count, sentences.Count, evals,
            EditorialAnalyzer.NoExcerptReason(sentences.Count, signal.Count)));
    }

    [GeneratedRegex(
        @"\b(juche|paektu|songun|respected comrade|great leader|supreme leader|benevolent|immortal exploits?|invincible|iron-willed|single-minded unity|kim il sung|kim jong il)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildPropagandaRegex();
}
