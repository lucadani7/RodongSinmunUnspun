using System.Text.RegularExpressions;
using Microsoft.Extensions.ML;
using RodongSinmunUnspun.Contracts;

namespace RodongSinmunUnspun.Services;

public sealed partial class MlNetUnspinEngine(
    PredictionEnginePool<SentenceInput, SentencePrediction> predictionPool) : IUnspinEngine
{
    public Task<(string Headline, IReadOnlyList<string> Signal, int StrippedCount, int TotalCount)> UnspinAsync(
        string rawTitle,
        IReadOnlyList<string> paragraphs,
        CancellationToken ct = default)
    {
        var sentences = paragraphs
            .SelectMany(p => SentenceSplitRegex().Split(p))
            .Select(s => s.Trim())
            .Where(s => s.Length > 15)
            .ToList();

        var signal = new List<string>();
        var stripped = 0;

        foreach (var sentence in sentences)
        {
            var prediction = predictionPool.Predict(new SentenceInput { Sentence = sentence });
            if (prediction.IsPropaganda && prediction.Probability >= 0.60f)
                stripped++;
            else
                signal.Add(sentence);
        }

        var cleanHeadline = string.IsNullOrWhiteSpace(rawTitle) ||
                            rawTitle.Trim().Equals("Rodong Sinmun", StringComparison.OrdinalIgnoreCase)
            ? "Rodong Sinmun Dispatch"
            : rawTitle.Trim();

        return Task.FromResult<(string, IReadOnlyList<string>, int, int)>(
            (cleanHeadline, signal, stripped, sentences.Count));
    }

    [GeneratedRegex(@"(?<!\bNo)(?<!\b[A-Z])(?<=[.!?])\s+")]
    private static partial Regex SentenceSplitRegex();
}