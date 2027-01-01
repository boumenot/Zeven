using System.Net.Http.Headers;

namespace Zeven.SevenZipReleases;

public sealed class GitHubApi
{
    readonly HttpClient http;
    readonly TextWriter log;

    public GitHubApi(HttpClient http, TextWriter log)
    {
        this.http = http;
        this.log = log;
    }

    public static HttpClient CreateClient()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Zeven-7zip-releases", "1.0"));
        return http;
    }

    public async Task<string> LatestReleaseJsonAsync(string repository)
    {
        var url = $"https://api.github.com/repos/{repository}/releases/latest";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        var token = Environment.GetEnvironmentVariable("GH_TOKEN") ?? Environment.GetEnvironmentVariable("GITHUB_TOKEN");
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await this.http.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        this.log.WriteLine($"{DateTime.UtcNow:O} GET {url} -> {(int)response.StatusCode} {TrackingIds(response)}");
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"GET {url} failed with {(int)response.StatusCode} {TrackingIds(response)}: {Excerpt(body)}");
        }
        return body;
    }

    public static string TrackingIds(HttpResponseMessage response)
    {
        string[] names = ["X-GitHub-Request-Id", "x-ms-request-id", "X-RateLimit-Remaining"];
        return string.Join(' ', names
            .Where(n => response.Headers.Contains(n))
            .Select(n => $"{n}={string.Join(',', response.Headers.GetValues(n))}"));
    }

    public static string Excerpt(string body) => body.Length <= 2000 ? body : body[..2000] + " …";
}
