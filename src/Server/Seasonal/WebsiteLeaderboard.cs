using System.Net.Http.Json;
using SPTarkov.DI.Annotations;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class WebsiteLeaderboard
{
    internal const string DefaultEndpoint = "https://sptlb.katrinfoxvr.com/api/main/client/tarkov_leaderboard.php";
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(2),
        MaxResponseContentBufferSize = 128 * 1024
    };

    private readonly SemaphoreSlim _refresh = new(1);
    private LeaguePlayer[] _players = [];
    private DateTimeOffset _refreshAfter;

    internal bool HasLoaded { get; private set; }

    internal async Task<LeaguePlayer[]> GetPlayersAsync(CancellationToken cancellationToken)
    {
        await _refresh.WaitAsync(cancellationToken);

        try
        {
            if (DateTimeOffset.UtcNow < _refreshAfter)
            {
                return _players;
            }

            _refreshAfter = DateTimeOffset.UtcNow.AddSeconds(30);
            string endpoint = Environment.GetEnvironmentVariable("SPTLB_LEADERBOARD_URL") ?? DefaultEndpoint;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
            {
                return _players;
            }

            using var response = await _http.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            var feed = await response.Content.ReadFromJsonAsync<LeaderboardFeed>(cancellationToken);
            if (feed?.Players is not { Length: <= 100 } players ||
                players.Any(player => player == null || player.Place < 1 || player.Score < 0
                    || string.IsNullOrWhiteSpace(player.Nickname)
                    || player.AccountId != $"sptlb:{player.Place}"))
            {
                return _players;
            }

            _players = players;
            HasLoaded = true;
            _refreshAfter = DateTimeOffset.UtcNow.AddMinutes(1);
            return _players;
        }
        catch (HttpRequestException)
        {
            return _players;
        }
        catch (System.Text.Json.JsonException)
        {
            return _players;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return _players;
        }
        finally
        {
            _refresh.Release();
        }
    }

    private sealed record LeaderboardFeed(LeaguePlayer[] Players);
}

internal sealed record LeaguePlayer(int Place, string AccountId, string Nickname, int Score, string? ProfileId, string? AccountType);
