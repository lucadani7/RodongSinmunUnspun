namespace RodongSinmunUnspun.Models;

public sealed record UnspinRequest(string? Url, string? RawText);

public sealed record UnspunArticle(
    Guid Id,
    string Headline,
    IReadOnlyList<string> SignalSentences,
    int StrippedCount,
    int TotalSentences,
    string? SourceUrl,
    DateTimeOffset ProcessedAtUtc);