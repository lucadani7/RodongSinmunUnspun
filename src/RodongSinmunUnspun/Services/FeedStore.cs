using System.Collections.Concurrent;
using System.Security;
using System.Text;
using RodongSinmunUnspun.Models;

namespace RodongSinmunUnspun.Services;

public sealed class FeedStore
{
    private readonly ConcurrentQueue<UnspunArticle> _items = new();

    public void Add(UnspunArticle article)
    {
        _items.Enqueue(article);
        while (_items.Count > 100)
            _items.TryDequeue(out _);
    }

    public IReadOnlyList<UnspunArticle> GetLatest(int count = 30) =>
        [.. _items.Reverse().Take(count)];

    public string BuildRssXml(string baseUrl)
    {
        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        sb.AppendLine("""<rss version="2.0">""");
        sb.AppendLine("<channel>");
        sb.AppendLine("<title>Rodong Sinmun Unspun — Factual Feed</title>");
        sb.AppendLine($"<link>{SecurityElement.Escape(baseUrl)}</link>");
        sb.AppendLine("<description>De-propagandized North Korean state media dispatches for NorthKoreaLens.</description>");

        foreach (var item in GetLatest())
        {
            var summary = string.Join(" ", item.SignalSentences);
            sb.AppendLine("<item>");
            sb.AppendLine($"<guid isPermaLink=\"false\">{item.Id}</guid>");
            sb.AppendLine($"<title>{SecurityElement.Escape(item.Headline)}</title>");
            if (!string.IsNullOrWhiteSpace(item.SourceUrl))
                sb.AppendLine($"<link>{SecurityElement.Escape(item.SourceUrl)}</link>");
            sb.AppendLine($"<description>{SecurityElement.Escape(summary)}</description>");
            sb.AppendLine($"<pubDate>{item.ProcessedAtUtc:R}</pubDate>");
            sb.AppendLine("</item>");
        }

        sb.AppendLine("</channel>");
        sb.AppendLine("</rss>");
        return sb.ToString();
    }
}