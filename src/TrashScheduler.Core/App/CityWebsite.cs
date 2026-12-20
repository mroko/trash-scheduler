using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrashScheduler.Core.App;

/// <summary>The website answered, but not in the way this version of the app understands.</summary>
public sealed class UnexpectedSiteException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>A post of the city's website.</summary>
/// <param name="IsSchedule">Its title or text mentions a schedule.</param>
/// <param name="Fingerprint">Changes with the title, text, links and pictures, but not with the modification date.</param>
/// <param name="Files">Addresses of the linked schedule files.</param>
public sealed record SitePost(int Id, DateTimeOffset Modified, string Title, string Link, bool IsSchedule, string Fingerprint, IReadOnlyList<string> Files);

/// <param name="Address">Where the link leads after all redirects.</param>
/// <param name="Version">The server's version tag; null when it gives none.</param>
/// <param name="Content">Hash of the file, or one of the constants below.</param>
public sealed record SiteFile(string Address, string? Version, string Content)
{
    public const string Missing = "missing";

    /// <summary>The link leads to a web page, which may differ at every visit.</summary>
    public const string Page = "page";
}

/// <summary>Reads the waste category of miasto.reda.pl, which runs on WordPress.</summary>
public sealed partial class CityWebsite(HttpClient http)
{
    public const int PageSize = 20;
    private const string Keyword = "harmonogram";

    /// <summary>11 is the category "Aktualne informacje o odpadach".</summary>
    private const string PostsAddress =
        "https://miasto.reda.pl/wp-json/wp/v2/posts?categories=11&orderby=modified&order=desc&_fields=id,modified_gmt,link,title,content";

    /// <summary>Posts modified since that time, and a few older ones. Null means all posts.</summary>
    public async Task<IReadOnlyList<SitePost>> PostsAsync(DateTimeOffset? since, CancellationToken cancellation)
    {
        var posts = new List<SitePost>();
        for (var page = 1; ; page++)
        {
            using var response = await http.GetAsync($"{PostsAddress}&per_page={PageSize}&page={page}", cancellation).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode && !IsTemporary(response.StatusCode))
                throw new UnexpectedSiteException($"HTTP {(int)response.StatusCode}");
            response.EnsureSuccessStatusCode();

            var found = Parse(await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false));
            // The category always has posts, so an empty answer means that it was moved or renumbered
            if (found.Count == 0)
                throw new UnexpectedSiteException("Brak wpisów w kategorii odpadów");
            posts.AddRange(found);

            if (!response.Headers.TryGetValues("X-WP-TotalPages", out var values) || !int.TryParse(values.First(), out var pages))
                throw new UnexpectedSiteException("Brak liczby stron");
            if (page >= pages || found[^1].Modified < since)
                return posts;
        }
    }

    /// <summary>Downloads the file only if its address or version differs from the known one.</summary>
    public async Task<SiteFile> FileAsync(string url, SiteFile? known, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, url);
        using (var head = await http.SendAsync(request, cancellation).ConfigureAwait(false))
        {
            var file = Describe(head, url);
            if (file.Content.Length > 0)
                return file;
            if (known is not null && file.Version is not null && (file.Address, file.Version) == (known.Address, known.Version))
                return known;
        }

        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        var described = Describe(response, url);
        if (described.Content.Length > 0)
            return described;
        using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        return described with { Content = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellation).ConfigureAwait(false)) };
    }

    /// <summary>Everything except the hash, which is left empty if the file has to be downloaded.</summary>
    private static SiteFile Describe(HttpResponseMessage response, string url)
    {
        var address = response.RequestMessage?.RequestUri?.AbsoluteUri ?? url;
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            return new SiteFile(address, null, SiteFile.Missing);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType == "text/html")
            return new SiteFile(address, null, SiteFile.Page);
        var version = response.Headers.ETag?.Tag ?? response.Content.Headers.LastModified?.ToString("O", CultureInfo.InvariantCulture);
        return new SiteFile(address, version, "");
    }

    private static bool IsTemporary(HttpStatusCode status) =>
        (int)status >= 500 || status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;

    private static List<SitePost> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.EnumerateArray().Select(Post).ToList();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new UnexpectedSiteException("Nieznana postać wpisów", e);
        }
    }

    private static SitePost Post(JsonElement post)
    {
        var link = new Uri(Text(post, "link"));
        var title = PlainText(Text(post.GetProperty("title"), "rendered"));
        var html = Invisible().Replace(Text(post.GetProperty("content"), "rendered"), " ");
        var text = PlainText(html);
        var links = Addresses(Links(), html, link);
        // Schedules are sometimes published as pictures only. WordPress may change the size that it shows
        var pictures = Addresses(Pictures(), html, link).Select(p => PictureSize().Replace(p, ""));
        var fingerprint = string.Join('\n', [title, text, .. links, .. pictures]);

        return new SitePost(
            post.GetProperty("id").GetInt32(),
            DateTimeOffset.Parse(Text(post, "modified_gmt"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
            title,
            link.AbsoluteUri,
            title.Contains(Keyword, StringComparison.OrdinalIgnoreCase) || text.Contains(Keyword, StringComparison.OrdinalIgnoreCase),
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint))),
            links.Where(l => l.Contains(Keyword, StringComparison.OrdinalIgnoreCase)).Distinct().ToList());
    }

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString() ?? throw new FormatException(name);

    private static string PlainText(string html) =>
        Spaces().Replace(WebUtility.HtmlDecode(Tags().Replace(html, " ")), " ").Trim();

    /// <summary>Web addresses without the part after #, which points to a place on a page.</summary>
    private static List<string> Addresses(Regex pattern, string html, Uri page) =>
        pattern.Matches(html)
            .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))
            .Where(a => !a.StartsWith('#'))
            .Select(a => Uri.TryCreate(page, a, out var uri) ? uri : null)
            .Where(uri => uri is { Scheme: "https" or "http" })
            .Select(uri => uri!.GetLeftPart(UriPartial.Query))
            .ToList();

    [GeneratedRegex("<(style|script)\\b.*?</\\1>|<!--.*?-->", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Invisible();

    [GeneratedRegex("<a\\b[^>]*?\\shref\\s*=\\s*[\"']([^\"']*)", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    [GeneratedRegex("<img\\b[^>]*?\\ssrc\\s*=\\s*[\"']([^\"']*)", RegexOptions.IgnoreCase)]
    private static partial Regex Pictures();

    [GeneratedRegex("-\\d+x\\d+(?=\\.\\w+$)")]
    private static partial Regex PictureSize();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spaces();
}
