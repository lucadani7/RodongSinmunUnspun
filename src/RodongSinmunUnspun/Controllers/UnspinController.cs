using Microsoft.AspNetCore.Mvc;
using RodongSinmunUnspun.Models;
using RodongSinmunUnspun.Services;

namespace RodongSinmunUnspun.Controllers;

[ApiController]
public sealed class UnspinController(
    ArticleFetcher fetcher,
    IUnspinEngine engine,
    FeedStore store,
    EditorialDraftSyncService draftSyncService) : ControllerBase
{
    [HttpGet("/")]
    public IActionResult GetStatus()
    {
        return Ok(new
        {
            service = "RodongSinmunUnspun",
            endpoints = new[]
            {
                "POST /api/unspin?debug=false",
                "POST /api/unspin/sync-drafts?limit=5&postId=&overwrite=false",
                "GET /api/feed",
                "GET /rss.xml"
            }
        });
    }

    [HttpPost("/api/unspin")]
    public async Task<ActionResult<UnspunArticle>> Unspin(
        [FromBody] UnspinRequest req,
        [FromQuery] bool debug = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Url) && string.IsNullOrWhiteSpace(req.RawText))
        {
            return BadRequest(new { error = "Provide either 'url' or 'rawText'." });
        }

        string title;
        IReadOnlyList<string> paragraphs;

        if (!string.IsNullOrWhiteSpace(req.Url))
        {
            try
            {
                (title, paragraphs) = await fetcher.FetchFromUrlAsync(req.Url.Trim(), ct);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = $"Failed to fetch URL: {ex.Message}" });
            }
        }
        else
        {
            (title, paragraphs) = ArticleFetcher.ParseRawText(req.RawText!);
        }

        var analysis = await engine.UnspinAsync(title, paragraphs, ct);

        var article = new UnspunArticle(
            Id: Guid.NewGuid(),
            Headline: analysis.Headline,
            Excerpt: analysis.Excerpt,
            SignalSentences: analysis.SignalSentences,
            StrippedSentences: analysis.StrippedSentences,
            DetectedTechniques: analysis.DetectedTechniques,
            SuggestedEditorialNote: analysis.SuggestedEditorialNote,
            StrippedCount: analysis.StrippedCount,
            TotalSentences: analysis.TotalSentences,
            SourceUrl: req.Url?.Trim(),
            ProcessedAtUtc: DateTimeOffset.UtcNow,
            DebugEvaluations: debug ? analysis.Evaluations : null);

        if (analysis.SignalSentences.Count > 0)
        {
            store.Add(article);
        }

        return Ok(article);
    }

    [HttpPost("/api/unspin/sync-drafts")]
    public async Task<ActionResult<DraftSyncSummary>> SyncDrafts(
        [FromQuery] int limit = 5,
        [FromQuery] long? postId = null,
        [FromQuery] bool overwrite = false,
        CancellationToken ct = default)
    {
        try
        {
            var summary = await draftSyncService.SyncPendingPostsAsync(limit, postId, overwrite, ct);
            return Ok(summary);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("/api/feed")]
    public ActionResult<IReadOnlyList<UnspunArticle>> GetFeed()
    {
        return Ok(store.GetLatest());
    }

    [HttpGet("/rss.xml")]
    public IActionResult GetRss()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        return Content(store.BuildRssXml(baseUrl), "application/rss+xml; charset=utf-8");
    }
}
