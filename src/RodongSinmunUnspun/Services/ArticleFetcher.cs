using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace RodongSinmunUnspun.Services;

public sealed partial class ArticleFetcher(HttpClient httpClient)
{
    public async Task<(string Title, IReadOnlyList<string> Paragraphs)> FetchFromUrlAsync(
        string url,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (compatible; RodongSinmunUnspun/1.0)");

        using var response = await httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync(ct);
        return ParseHtml(html);
    }

    public static (string Title, IReadOnlyList<string> Paragraphs) ParseRawText(string rawText)
    {
        var paragraphs = rawText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizeText)
            .Where(p => p.Length > 15 && !p.Equals("Rodong Sinmun", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var title = "Rodong Sinmun Dispatch";
        if (paragraphs.Count > 0 && LooksLikeHeadline(paragraphs[0]))
        {
            title = paragraphs[0];
            paragraphs.RemoveAt(0);
        }

        return (title, paragraphs);
    }

    private static (string Title, IReadOnlyList<string> Paragraphs) ParseHtml(string html)
    {
        var titleMatch = TitleRegex().Match(html);
        var htmlTitle = titleMatch.Success
            ? NormalizeText(WebUtility.HtmlDecode(titleMatch.Groups[1].Value))
            : string.Empty;

        var withoutScripts = ScriptStyleRegex().Replace(html, string.Empty);
        // A <br> inside a paragraph separates lines: a subheading on its own line must not be glued
        // to the sentence after it.
        var paragraphs = ParagraphRegex()
            .Matches(withoutScripts)
            .SelectMany(m => BreakRegex().Split(LeadingBoldSubheadingRegex().Replace(m.Groups[1].Value, SubheadingToLine)))
            .Select(line => NormalizeText(WebUtility.HtmlDecode(HtmlTagRegex().Replace(line, " "))))
            .Where(p => p.Length > 15 && !p.Equals("Rodong Sinmun", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var title = !string.IsNullOrWhiteSpace(htmlTitle) &&
                    !htmlTitle.Equals("Rodong Sinmun", StringComparison.OrdinalIgnoreCase)
            ? htmlTitle
            : "Rodong Sinmun Dispatch";

        if (paragraphs.Count > 0 && LooksLikeHeadline(paragraphs[0]))
        {
            title = paragraphs[0];
            paragraphs.RemoveAt(0);
        }

        // Subheadings inside the article ("Issue He Paid Deep Attention to") are not sentences.
        paragraphs.RemoveAll(IsSubheading);

        return (title, paragraphs);
    }

    /// <summary>A short line without the punctuation that ends a sentence.</summary>
    private static bool IsSubheading(string line) =>
        line.Length <= 90 && line[^1] is not ('.' or '!' or '?' or '"' or '”' or '’' or ')');

    /// <summary>A bold run at the start of a paragraph becomes a line of its own when it is not a sentence.</summary>
    private static string SubheadingToLine(Match match)
    {
        var text = NormalizeText(WebUtility.HtmlDecode(HtmlTagRegex().Replace(match.Groups["text"].Value, " ")));

        return text.Length > 0 && IsSubheading(text) ? text + "<br>" : match.Value;
    }

    private static bool LooksLikeHeadline(string candidate)
    {
        if (candidate.Length is < 10 or > 180)
            return false;

        var lastChar = candidate[^1];
        return lastChar is not ('.' or '!' or '?' or '"' or '”');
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

    [GeneratedRegex(@"<title[^>]*>([\s\S]*?)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"<(script|style)[\s\S]*?</\1>", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptStyleRegex();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BreakRegex();

    [GeneratedRegex(@"^\s*<(?<tag>strong|b)\b[^>]*>(?<text>[\s\S]*?)</\k<tag>>", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingBoldSubheadingRegex();

    [GeneratedRegex(@"<p[^>]*>([\s\S]*?)</p>", RegexOptions.IgnoreCase)]
    private static partial Regex ParagraphRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();
}
