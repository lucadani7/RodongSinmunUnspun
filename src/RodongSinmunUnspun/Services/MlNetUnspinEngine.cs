using System.Text.RegularExpressions;
using Microsoft.Extensions.ML;
using RodongSinmunUnspun.Contracts;
using RodongSinmunUnspun.Models;

namespace RodongSinmunUnspun.Services;

public sealed partial class MlNetUnspinEngine(
    PredictionEnginePool<SentenceInput, SentencePrediction> predictionPool) : IUnspinEngine
{
    public Task<UnspinAnalysis> UnspinAsync(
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
        var stripped = new List<string>();
        var evals = new List<SentenceEvaluation>();

        foreach (var sentence in sentences)
        {
            var prediction = predictionPool.Predict(new SentenceInput { Sentence = sentence });
            var isPropaganda = prediction.IsPropaganda && prediction.Probability >= 0.60f;

            evals.Add(new SentenceEvaluation(sentence, isPropaganda, prediction.Probability, prediction.Score));

            if (isPropaganda)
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

    [GeneratedRegex(@"(?<!\bNo)(?<!\b[A-Z])(?<=[.!?])\s+")]
    private static partial Regex SentenceSplitRegex();
}
