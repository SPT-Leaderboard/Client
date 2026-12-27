#nullable enable
using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using EFT;

namespace SPTLeaderboard.Seasonal;

internal static class SeasonalSession
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        // Match SPT's self-signed certificate handling only for the selected game server.
        ServerCertificateCustomValidationCallback = (request, _, _, _) =>
            _server is { } server && request.RequestUri?.Authority == server.Authority
    })
    {
        Timeout = TimeSpan.FromSeconds(4)
    };

    private static Uri? _server;
    private static string? _launcherSession;
    private static ProfileLink? _link;

    private static CancellationTokenSource _lifetime = new();
    internal static CancellationToken Lifetime => _lifetime.Token;
    internal static bool SeasonalSelected { get; private set; }
    private static bool _showNonSeasonalNotice;

    // Selection alone is insufficient: while switching, EFT may still expose the previous PMC.
    // Read IL2CPP objects only on the game thread.
    internal static bool IsActive
    {
        get
        {
            if (!SeasonalSelected || _link == null)
                return false;

            var session = Utils.PlayerHelper.GetSession();
            return session?.GetPhpSessionId() == _link.Seasonal && session.Profile?.Id == _link.Seasonal;
        }
    }

    internal static void Select(bool seasonal)
    {
        if (SeasonalSelected == seasonal)
            return;

        SeasonalSelected = seasonal;
        _showNonSeasonalNotice = !seasonal;
        var previous = _lifetime;
        _lifetime = new();
        previous.Cancel();
        previous.Dispose();
        LeaderboardPlugin.Instance.StopInRaidHeartbeat();
        LeaderboardPlugin.Instance.StopPreRaidCheckTimer();
        LeaderboardPlugin.Instance.cachedPlayerModelPreview = false;
        Utils.HeartbeatSender.ResetCooldown();
        LeaderboardPlugin.Instance.TrackingLoot.Unsubscribe();
        Utils.PlayerHelper.Instance.Player = null;
        LeaderboardPlugin.Instance.IsPMCSelected = true;
    }

    internal static void ShowModeNotice()
    {
        if (!_showNonSeasonalNotice || SeasonalSelected)
        {
            return;
        }

        var session = Utils.PlayerHelper.GetSession();
        if (session?.Profile == null || session.GetPhpSessionId() == _link?.Seasonal)
        {
            return;
        }

        _showNonSeasonalNotice = false;
        Services.LocalizationService.NotificationWarning("SPTLB only works on the Seasonal PvP character.");
    }

    internal static string LoadStatTrack()
    {
        if (!IsActive || _link == null || _server == null)
            throw new InvalidOperationException("No active seasonal profile.");

        var client = new SPTushonka.Common.Http.Client(_server.GetLeftPart(UriPartial.Authority), _link.Seasonal);
        using (client.HttpClient)
            return System.Text.Encoding.UTF8.GetString(Task.Run(() => client.GetAsync("/stattrack/load")).GetAwaiter().GetResult());
    }

    internal static void SetBackend(string? backendUrl, string sessionId, EGameMode gameMode)
    {
        if (Uri.TryCreate(backendUrl, UriKind.Absolute, out var address)
            && address.Host.Length > 0 && address.UserInfo.Length == 0
            && address.Scheme is "http" or "https")
        {
            if (_server != address)
            {
                Select(false);
                _link = null;
                _launcherSession = null;
            }

            _server = address;
        }
        else
        {
            Select(false);
            _link = null;
            _server = null;
            _launcherSession = null;
            return;
        }

        if (gameMode != EGameMode.PvpSeason && IsSessionId(sessionId) && sessionId != _link?.Seasonal)
        {
            if (_launcherSession != sessionId)
            {
                Select(false);
                _link = null;
            }

            _launcherSession = sessionId;
        }
    }

    internal static bool TryLink(string? sessionId = null)
    {
        if (_link != null)
        {
            return sessionId == null || sessionId == _link.Owner || sessionId == _link.Seasonal;
        }

        sessionId ??= _launcherSession;
        if (_server == null)
        {
            LeaderboardPlugin.logger.LogWarning("Cannot link the Seasonal save: missing or unsupported SPT backend URL.");
            return false;
        }

        if (!IsSessionId(sessionId))
        {
            LeaderboardPlugin.logger.LogWarning("Cannot link the Seasonal save: missing or invalid launcher session.");
            return false;
        }

        try
        {
            var link = Post<ProfileLink>("link", sessionId!, new { });
            if (link == null || !IsSessionId(link.Owner) || !IsSessionId(link.Seasonal)
                || link.Owner == link.Seasonal || (link.Owner != sessionId && link.Seasonal != sessionId))
            {
                return false;
            }

            _link = link;
            _launcherSession = link.Owner;
            return true;
        }
        catch (Exception error)
        {
            var reason = error is HttpRequestException http ? http.HttpRequestError.ToString() : error.GetType().Name;
            LeaderboardPlugin.logger.LogWarning($"Could not link the Seasonal save ({reason}).");
            return false;
        }
    }

    internal static string? GetSessionId(EGameMode mode)
    {
        return mode switch
        {
            EGameMode.PvpSeason => _link?.Seasonal,
            EGameMode.Pve => _launcherSession,
            _ => null
        };
    }

    internal static bool PrepareCreation(string actualSession, string[] perks)
    {
        if (_link == null || actualSession != _link.Seasonal)
        {
            return false;
        }

        try
        {
            return Post<CreationReply>("prepare", actualSession, new { perks })?.Ready == true;
        }
        catch (Exception error)
        {
            LeaderboardPlugin.logger.LogWarning($"Could not prepare Seasonal creation ({error.GetType().Name}).");
            return false;
        }
    }

    internal static async Task RefreshCardsAfterUploadAsync()
    {
        if (!IsActive || _link == null)
        {
            return;
        }

        try
        {
            await SendAsync<CreationReply>("refresh-cards", _link.Seasonal, new { }, Lifetime).ConfigureAwait(false);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            LeaderboardPlugin.logger.LogDebug($"Could not refresh the Seasonal card ({error.GetType().Name}).");
        }
    }

    internal static Task<WebsiteStandings?> GetStandingsAsync(string sessionId, CancellationToken cancellationToken)
    {
        return SendAsync<WebsiteStandings>("standings", sessionId, new { }, cancellationToken);
    }

    private static T? Post<T>(string action, string sessionId, object body)
    {
        return SendAsync<T>(action, sessionId, body, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static async Task<T?> SendAsync<T>(string action, string sessionId, object body,
        CancellationToken cancellationToken)
    {
        if (_server == null)
        {
            throw new InvalidOperationException("The SPT backend URL is unavailable.");
        }

        var endpoint = new Uri(_server, "/v2/shop/seasonal-characters/" + action);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("Cookie", "PHPSESSID=" + sessionId);
        request.Content = JsonContent.Create(body);

        using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken).ConfigureAwait(false);
    }

    private static bool IsSessionId(string? id)
    {
        return id is { Length: 24 } && id.All(Uri.IsHexDigit);
    }

    private sealed record ProfileLink(string Owner, string Seasonal);
    private sealed record CreationReply(bool Ready);
}
