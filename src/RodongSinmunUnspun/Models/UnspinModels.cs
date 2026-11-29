namespace RodongSinmunUnspun.Models;

public sealed record UnspinRequest(string? Url, string? RawText);

public sealed record SentenceEvaluation(
    string Sentence,
    bool IsPropaganda,
    float Probability,
    float Score);

public sealed record UnspunArticle(
    Guid Id,
    string Headline,
    string Excerpt,
    IReadOnlyList<string> SignalSentences,
    IReadOnlyList<string> StrippedSentences,
    IReadOnlyList<string> DetectedTechniques,
    string SuggestedEditorialNote,
    int StrippedCount,
    int TotalSentences,
    string? SourceUrl,
    DateTimeOffset ProcessedAtUtc,
    string? NoExcerptReason = null,
    IReadOnlyList<SentenceEvaluation>? DebugEvaluations = null);
