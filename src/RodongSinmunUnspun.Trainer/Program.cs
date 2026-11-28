using RodongSinmunUnspun.Trainer.Services;

namespace RodongSinmunUnspun.Trainer;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("NORTHKOREALENS_PG_CONNECTION")
                               ?? throw new InvalidOperationException(
                                   "Missing NORTHKOREALENS_PG_CONNECTION environment variable.");

        const string sqlQuery = """
                                SELECT DISTINCT
                                    COALESCE(
                                        NULLIF(p.body, ''),
                                        NULLIF(pt.body, ''),
                                        NULLIF(p.excerpt, ''),
                                        NULLIF(pt.excerpt, ''),
                                        NULLIF(p.editorial_note, ''),
                                        NULLIF(pt.editorial_note, ''),
                                        NULLIF(p.title, '')
                                    ) AS content
                                FROM posts p
                                INNER JOIN sources s ON s.id = p.source_id
                                LEFT JOIN post_translations pt ON pt.post_id = p.id
                                WHERE s.id = 4
                                  AND COALESCE(
                                        NULLIF(p.body, ''),
                                        NULLIF(pt.body, ''),
                                        NULLIF(p.excerpt, ''),
                                        NULLIF(pt.excerpt, ''),
                                        NULLIF(p.editorial_note, ''),
                                        NULLIF(pt.editorial_note, ''),
                                        NULLIF(p.title, '')
                                      ) IS NOT NULL
                                """;

        var dataPath = Path.Combine(AppContext.BaseDirectory, "Data", "training-data.tsv");
        var solutionRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var outputModelPath = Environment.GetEnvironmentVariable("MODEL_OUTPUT_PATH")
                              ?? Path.Combine(solutionRoot, "RodongSinmunUnspun", "Models", "unspin-model.zip");

        var builder = new PostgresDatasetBuilderService(connectionString);
        var exportedCount = await builder.ExportFromPostgresAsync(sqlQuery, dataPath);
        Console.WriteLine($"Exported {exportedCount} labeled sentences from PostgreSQL.");

        var trainer = new ModelTrainerService();
        trainer.TrainAndExport(dataPath, outputModelPath);
    }
}
