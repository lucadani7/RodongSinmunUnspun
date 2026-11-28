using System.Text;
using System.Text.RegularExpressions;
using Npgsql;

namespace RodongSinmunUnspun.Trainer.Services;

public sealed partial class PostgresDatasetBuilderService(string connectionString)
{
    private static readonly Regex PropagandaRegex = BuildPropagandaRegex();
    private static readonly Regex FactualIndicatorRegex = BuildFactualRegex();

    public async Task<int> ExportFromPostgresAsync(
        string sqlQuery,
        string outputTsvPath,
        CancellationToken ct = default)
    {
        var rows = new List<(bool IsPropaganda, string Sentence)>();
        var rawRows = 0;
        var totalSegments = 0;
        var skippedLength = 0;
        var unlabeledSegments = 0;

        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = new NpgsqlCommand(sqlQuery, conn);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
        {
            rawRows++;
            var rawText = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            if (string.IsNullOrWhiteSpace(rawText))
                continue;

            var cleanText = NormalizeText(HtmlTagRegex().Replace(rawText, " "));
            var segments = SentenceSplitRegex().Split(cleanText)
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s));

            foreach (var segment in segments)
            {
                totalSegments++;

                if (segment.Length is < 15 or > 400)
                {
                    skippedLength++;
                    continue;
                }

                var label = ClassifySentence(segment);
                if (!label.HasValue)
                {
                    unlabeledSegments++;
                    continue;
                }

                rows.Add((label.Value, segment));
            }
        }

        var directory = Path.GetDirectoryName(outputTsvPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        var uniqueRows = rows.DistinctBy(r => r.Sentence).ToList();

        Console.WriteLine(
            $"Diagnostics -> rawRows: {rawRows}, segments: {totalSegments}, " +
            $"skippedLength (<15 or >400): {skippedLength}, unlabeled: {unlabeledSegments}, uniqueExported: {uniqueRows.Count}");

        var sb = new StringBuilder();
        sb.AppendLine("IsPropaganda\tSentence");

        foreach (var (isPropaganda, sentence) in uniqueRows)
        {
            var sanitized = sentence.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            sb.AppendLine($"{isPropaganda.ToString().ToLowerInvariant()}\t{sanitized}");
        }

        await File.WriteAllTextAsync(outputTsvPath, sb.ToString(), Encoding.UTF8, ct);
        return uniqueRows.Count;
    }

    private static bool? ClassifySentence(string sentence)
    {
        var lower = sentence.ToLowerInvariant();

        if (PropagandaRegex.IsMatch(lower))
            return true;

        if (FactualIndicatorRegex.IsMatch(lower))
            return false;

        return null;
    }

    private static string NormalizeText(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            switch (ch)
            {
                case >= '\uFF01' and <= '\uFF5E':
                    sb.Append((char)(ch - 0xFEE0));
                    break;
                case '\u3000':
                    sb.Append(' ');
                    break;
                default:
                    sb.Append(ch);
                    break;
            }
        }

        return MultiSpaceRegex().Replace(sb.ToString(), " ").Trim();
    }

    [GeneratedRegex(
        @"\b(juche|songun|respected comrade|great leader|supreme leader|benevolent|immortal exploits?|invincible|iron-willed|single-minded unity|ardent (enthusiasm|desire)|shining fruition|wise leadership|kim il sung|kim jong il|kim jong un|kim jong suk|endless devotion|glorifying|splendour|revolutionary|sacred imprints?|happiness of people|noble traits?|utmost love|attentive care|warm love|merited intellectuals?|field guidance)\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex BuildPropagandaRegex();

    [GeneratedRegex(
        @"\b(\d+|percent|ministry|committee|delegation|protocol|agreement|construction|station|factory|factories|province|hospital|school|university|railways?|power|output|rainfall|temperature|met|arrived|departed|held|signed|completed|exhibition|opens?|closes?|symposium|presentation|relic|unearthed|temple|monument|ambassadors?|credentials|conference|negotiation|reception|visits?|tour)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuildFactualRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"(?<!\bNo)(?<!\b[A-Z])(?<=[.!?])\s+")]
    private static partial Regex SentenceSplitRegex();
}