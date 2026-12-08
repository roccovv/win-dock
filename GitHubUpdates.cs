using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PebbleDock;

internal sealed class GitHubRelease
{
    public GitHubRelease(Version version, Uri page)
    {
        Version = version;
        Page = page;
    }

    public Version Version { get; }
    public Uri Page { get; }
}

internal static class GitHubUpdates
{
    private const string Repository = "roccovv/win-dock";
    private static readonly Uri LatestApi = new($"https://api.github.com/repos/{Repository}/releases/latest");
    private static readonly Uri ReleasesPage = new($"https://github.com/{Repository}/releases/");
    private static readonly Uri LatestPage = new(ReleasesPage, "latest");
    private static readonly Uri TagPage = new(ReleasesPage, "tag/");

    public static Version CurrentVersion { get; } =
        new Version(typeof(App).Assembly.GetName().Version!.ToString(3));

    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(8),
            MaxResponseContentBufferSize = 1024 * 1024
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"PebbleDock/{CurrentVersion}");
        return client;
    }

    public static Task<GitHubRelease?> CheckAsync(CancellationToken cancellationToken) =>
        CheckAsync(Client, cancellationToken);

    internal static async Task<GitHubRelease?> CheckAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

        // GitHub's public API has a shared per-IP limit. The latest-release link is also public.
        if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
            return await ReadLatestPageAsync(client, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        using var body = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        var data = (ReleaseData?)new DataContractJsonSerializer(typeof(ReleaseData)).ReadObject(body);
        return ParseTag(data?.Tag);
    }

    private static async Task<GitHubRelease?> ReadLatestPageAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, LatestPage);
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;

        var location = response.Headers.Location;
        if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400 && location != null)
        {
            var page = new Uri(LatestPage, location);
            if (string.Equals(page.GetLeftPart(UriPartial.Authority), ReleasesPage.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(page.AbsolutePath.TrimEnd('/'), ReleasesPage.AbsolutePath.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                    return null;
                if (page.AbsolutePath.StartsWith(TagPage.AbsolutePath, StringComparison.OrdinalIgnoreCase))
                    return ParseTag(Uri.UnescapeDataString(page.AbsolutePath.Substring(TagPage.AbsolutePath.Length)));
            }
        }
        throw new HttpRequestException("GitHub did not return a release link for this repository.");
    }

    private static GitHubRelease ParseTag(string? tag)
    {
        var normalized = tag?.Trim();
        var number = normalized != null && normalized.StartsWith("v", StringComparison.OrdinalIgnoreCase)
            ? normalized.Substring(1) : normalized;
        if (number == null || !Version.TryParse(number, out var version) || version.Build < 0 || version.Revision >= 0)
            throw new InvalidDataException("The GitHub release tag must use a version such as v1.2.3.");
        return new GitHubRelease(version, new Uri(TagPage, Uri.EscapeDataString(normalized!)));
    }

    [DataContract]
    private sealed class ReleaseData
    {
        [DataMember(Name = "tag_name")]
        public string? Tag { get; set; }
    }
}
