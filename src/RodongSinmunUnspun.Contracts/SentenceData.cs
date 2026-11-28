using Microsoft.ML.Data;

namespace RodongSinmunUnspun.Contracts;

public sealed class SentenceInput
{
    [LoadColumn(0)]
    public bool IsPropaganda { get; set; }

    [LoadColumn(1)]
    public string Sentence { get; set; } = string.Empty;
}

public sealed class SentencePrediction
{
    [ColumnName("PredictedLabel")]
    public bool IsPropaganda { get; set; }

    public float Probability { get; set; }

    public float Score { get; set; }
}
