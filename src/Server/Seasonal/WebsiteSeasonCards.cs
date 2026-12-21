using System.Net.Http.Json;
using SPTarkov.DI.Annotations;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class WebsiteSeasonCards
{
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(2),
        MaxResponseContentBufferSize = 1024 * 1024
    };

    private readonly SemaphoreSlim _refresh = new(1);
    private DateTimeOffset _refreshAfter;
    private WebsiteCardFeed? _cached;

    internal async Task<WebsiteCardFeed?> ReadAsync(bool afterRaid = false)
    {
        await _refresh.WaitAsync();
        try
        {
            if (!afterRaid && DateTimeOffset.UtcNow < _refreshAfter)
            {
                return _cached;
            }

            _refreshAfter = DateTimeOffset.UtcNow.AddSeconds(30);
            string endpoint = Environment.GetEnvironmentVariable("SPTLB_LEADERBOARD_URL")
                ?? WebsiteLeaderboard.DefaultEndpoint;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
            {
                return _cached;
            }

            var cards = new UriBuilder(url) { Query = "view=cards" };
            using var response = await _http.GetAsync(cards.Uri);
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<WebsiteCardFeed>();
            if (result?.Profiles != null)
            {
                _cached = result;
            }
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            SeasonalStartup.Logger.Debug($"Could not refresh SPTLB card data ({error.GetType().Name}).");
        }
        finally
        {
            _refresh.Release();
        }

        return _cached;
    }
}

internal sealed record WebsiteCardFeed(int Season, DateTimeOffset? SeasonEndsAt, WebsiteCardProfile[]? Profiles);
internal sealed record WebsiteCardProfile(string Id, double KdPmc, int RaidsSurvivedPmc, string[]? AchievementIds);
