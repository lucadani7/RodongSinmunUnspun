using Microsoft.AspNetCore.Mvc;
using RodongSinmunUnspun.Models;
using RodongSinmunUnspun.Services;

namespace RodongSinmunUnspun.Controllers;

[ApiController]
public sealed class UnspinController(
    ArticleFetcher fetcher,
    IUnspinEngine engine,
    FeedStore store) : ControllerBase
{
    [HttpGet("/")]
    public IActionResult GetStatus()
    {
        return Ok(new
        {
            service = "RodongSinmunUnspun",
            endpoints = new[] { "POST /api/unspin", "GET /api/feed", "GET /rss.xml" }
        });
    }

    [HttpPost("/api/unspin")]
    public async Task<ActionResult<UnspunArticle>> Unspin(
        [FromBody] UnspinRequest req,
        CancellationToken ct)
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

        var (headline, signal, stripped, total) = await engine.UnspinAsync(title, paragraphs, ct);

        var article = new UnspunArticle(
            Id: Guid.NewGuid(),
            Headline: headline,
            SignalSentences: signal,
            StrippedCount: stripped,
            TotalSentences: total,
            SourceUrl: req.Url?.Trim(),
            ProcessedAtUtc: DateTimeOffset.UtcNow);

        if (signal.Count > 0)
        {
            store.Add(article);
        }

        return Ok(article);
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