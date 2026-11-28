using Microsoft.ML;
using RodongSinmunUnspun.Contracts;

namespace RodongSinmunUnspun.Trainer.Services;

public sealed class ModelTrainerService
{
    // Fixed seed (42, Hitchhiker's Guide nod) for reproducible splits and training.
    private readonly MLContext _mlContext = new(seed: 42);

    public void TrainAndExport(string dataPath, string outputModelPath)
    {
        if (!File.Exists(dataPath))
            throw new FileNotFoundException($"Training dataset not found at: {dataPath}");

        var dataView = _mlContext.Data.LoadFromTextFile<SentenceInput>(
            path: dataPath,
            hasHeader: true,
            separatorChar: '\t');

        var rows = _mlContext.Data
            .CreateEnumerable<SentenceInput>(dataView, reuseRowObject: false)
            .ToList();

        if (rows.Count < 10)
        {
            throw new InvalidOperationException(
                $"Insufficient Rodong Sinmun training rows ({rows.Count}). Populate article body text before running ML.NET training.");
        }

        var propagandaCount = rows.Count(r => r.IsPropaganda);
        var factualCount = rows.Count - propagandaCount;
        Console.WriteLine($"Dataset distribution -> Total: {rows.Count} (Propaganda: {propagandaCount}, Factual: {factualCount})");

        if (propagandaCount == 0 || factualCount == 0)
        {
            throw new InvalidOperationException(
                $"Training dataset requires both classes (Propaganda={propagandaCount}, Factual={factualCount}).");
        }

        var split = _mlContext.Data.TrainTestSplit(dataView, testFraction: 0.2);

        var pipeline = _mlContext.Transforms.Text
            .FeaturizeText(outputColumnName: "Features", inputColumnName: nameof(SentenceInput.Sentence))
            .Append(_mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
                labelColumnName: nameof(SentenceInput.IsPropaganda),
                featureColumnName: "Features"));

        Console.WriteLine("Training propaganda classifier...");
        var model = pipeline.Fit(split.TrainSet);

        var predictions = model.Transform(split.TestSet);
        var metrics = _mlContext.BinaryClassification.Evaluate(
            data: predictions,
            labelColumnName: nameof(SentenceInput.IsPropaganda));

        Console.WriteLine($"Accuracy: {metrics.Accuracy:P2} | F1 Score: {metrics.F1Score:P2}");

        var directory = Path.GetDirectoryName(outputModelPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        _mlContext.Model.Save(model, dataView.Schema, outputModelPath);
        Console.WriteLine($"Model exported to: {outputModelPath}");
    }
}