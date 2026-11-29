using Npgsql;
using RodongSinmunUnspun.Models;

namespace RodongSinmunUnspun.Services;

public sealed class EditorialDraftSyncService(
    ArticleFetcher fetcher,
    IUnspinEngine engine)
{
    public async Task<DraftSyncSummary> SyncPendingPostsAsync(
        int limit = 5,
        long? specificPostId = null,
        bool overwriteExisting = false,
        CancellationToken ct = default)
    {
        var connectionString = Environment.GetEnvironmentVariable("NORTHKOREALENS_PG_CONNECTION")
                               ?? throw new InvalidOperationException("Missing NORTHKOREALENS_PG_CONNECTION environment variable.");

        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);

        var candidates = new List<(long Id, string Title, string Url)>();

        var selectSql = specificPostId.HasValue
            ? """
              SELECT id, title, original_url
              FROM posts
              WHERE id = @postId AND source_id = 4 AND original_url IS NOT NULL AND original_url <> ''
              """
            : """
              SELECT id, title, original_url
              FROM posts
              WHERE source_id = 4
                AND deleted_at IS NULL
                AND original_url IS NOT NULL AND original_url <> ''
                AND (@overwrite = TRUE OR excerpt IS NULL OR BTRIM(excerpt) = '')
              ORDER BY id DESC
              LIMIT @limit
              """;

        await using (var cmd = new NpgsqlCommand(selectSql, conn))
        {
            if (specificPostId.HasValue)
            {
                cmd.Parameters.AddWithValue("postId", specificPostId.Value);
            }
            else
            {
                cmd.Parameters.AddWithValue("overwrite", overwriteExisting);
                cmd.Parameters.AddWithValue("limit", Math.Clamp(limit, 1, 50));
            }

            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                candidates.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2)));
            }
        }

        var results = new List<DraftSyncItemResult>();
        var updatedCount = 0;

        foreach (var item in candidates)
        {
            try
            {
                var (fetchedTitle, paragraphs) = await fetcher.FetchFromUrlAsync(item.Url, ct);
                var titleToUse = string.IsNullOrWhiteSpace(item.Title) ? fetchedTitle : item.Title;
                var analysis = await engine.UnspinAsync(titleToUse, paragraphs, ct);
                var excerptToSave = paragraphs.Count == 0 ? titleToUse : analysis.Excerpt;

                const string updateSql = """
                                         UPDATE posts
                                         SET excerpt = @excerpt,
                                             editorial_note = CASE
                                                 WHEN editorial_note IS NULL OR BTRIM(editorial_note) = '' THEN @editorialNote
                                                 ELSE editorial_note
                                             END,
                                             updated_at = NOW()
                                         WHERE id = @id
                                         """;

                await using var updateCmd = new NpgsqlCommand(updateSql, conn);
                updateCmd.Parameters.AddWithValue("excerpt", excerptToSave);
                updateCmd.Parameters.AddWithValue("editorialNote", analysis.SuggestedEditorialNote);
                updateCmd.Parameters.AddWithValue("id", item.Id);
                await updateCmd.ExecuteNonQueryAsync(ct);

                updatedCount++;
                results.Add(new DraftSyncItemResult(
                    item.Id,
                    titleToUse,
                    analysis.Excerpt,
                    analysis.StrippedCount,
                    analysis.TotalSentences,
                    analysis.DetectedTechniques,
                    "updated"));
            }
            catch (Exception ex)
            {
                results.Add(new DraftSyncItemResult(
                    item.Id,
                    item.Title,
                    string.Empty,
                    0,
                    0,
                    [],
                    $"error: {ex.Message}"));
            }
        }

        return new DraftSyncSummary(candidates.Count, updatedCount, results);
    }
}
