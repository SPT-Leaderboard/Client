#nullable enable
using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http.Json;

namespace SPTLeaderboard.Seasonal;

internal static class WebsiteStandingsLoader
{
    private static string FeedUrl =>
        $"{Configuration.Settings.Instance.PhpEndpoint.Value}{Configuration.Settings.Instance.PhpPath.Value}client/tarkov_leaderboard.php";

    private static readonly HttpClient PublicFeed = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseDefaultCredentials = false
    })
    {
        Timeout = TimeSpan.FromSeconds(6),
        MaxResponseContentBufferSize = 128 * 1024
    };

    private static WebsiteStandings? _lastStandings;

    internal static async Task<WebsiteStandings?> LoadAsync(string sessionId, CancellationToken cancellationToken)
    {
        try
        {
            var local = await SeasonalSession.GetStandingsAsync(sessionId, cancellationToken)
                .ConfigureAwait(false);
            if (local?.Available == true && ValidRows(local.Players))
            {
                _lastStandings = local;
                LeaderboardPlugin.logger.LogInfo("Loaded SPTLB standings from the SPT server.");
                return local;
            }

            LeaderboardPlugin.logger.LogWarning("The SPT server returned no available standings. Trying the public SPTLB feed.");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or InvalidOperationException)
        {
            LeaderboardPlugin.logger.LogWarning($"SPT standings request failed ({Describe(error)}). Trying the public SPTLB feed.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // The public request uses its own HTTP client and carries no local session cookie.
        try
        {
            using var response = await PublicFeed.GetAsync(FeedUrl, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var feed = await response.Content.ReadFromJsonAsync<PublicStandings>(cancellationToken).ConfigureAwait(false);
            if (ValidRows(feed?.Players))
            {
                var standings = new WebsiteStandings(true, feed!.Players);
                _lastStandings = standings;
                LeaderboardPlugin.logger.LogInfo("Loaded standings directly from the public SPTLB feed.");
                return standings;
            }

            LeaderboardPlugin.logger.LogWarning("The public SPTLB feed returned an invalid standings payload.");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            LeaderboardPlugin.logger.LogWarning($"Public SPTLB standings request failed ({Describe(error)}).");
        }

        if (_lastStandings != null)
        {
            LeaderboardPlugin.logger.LogInfo("Displaying the last successful SPTLB standings from this game session.");
        }

        return _lastStandings;
    }

    private static bool ValidRows(WebsiteStanding[]? rows)
    {
        return rows is { Length: <= 100 }
            && rows.All(row => row != null && row.Place > 0 && row.Score >= 0
                && !string.IsNullOrWhiteSpace(row.Nickname));
    }

    private static string Describe(Exception error)
    {
        return error switch
        {
            HttpRequestException { StatusCode: { } code } => $"HTTP {(int)code}",
            HttpRequestException http => http.HttpRequestError.ToString(),
            OperationCanceledException => "timed out",
            _ => error.GetType().Name
        };
    }

    private sealed record PublicStandings(WebsiteStanding[] Players);
}

