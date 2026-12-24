using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTLeaderboard.Delivery;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Sends the selected perks to the website until it confirms them.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PerkDelivery(WalletCredentials credentials)
{
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(15),
        MaxResponseContentBufferSize = 16 * 1024
    };

    private readonly Lazy<DeliveryQueue> _queue = new(() => new DeliveryQueue(
        Path.Combine("user", "seasonal-characters", "pending-perks"), TimeSpan.Zero,
        message => SeasonalStartup.Logger.Warning($"[SPT Leaderboard] {message}")));

    /// <summary>
    /// Replaces an older selection of the same character that was not delivered yet.
    /// </summary>
    internal void Enqueue(string seasonalId, string[] perks, int season)
    {
        string id = $"{seasonalId}-{Guid.NewGuid():N}";
        var payload = new Dictionary<string, object>
        {
            ["action"] = "perks",
            ["profileId"] = seasonalId,
            ["perks"] = perks
        };
        if (season > 0)
        {
            payload["season"] = season;
        }

        _queue.Value.Enqueue(id, seasonalId, JsonSerializer.Serialize(payload));
        _queue.Value.Remove(record => record.Profile == seasonalId && record.Id != id);
    }

    internal void Send() => _ = Task.Run(async () =>
    {
        try
        {
            while (await _queue.Value.SendNextAsync(_ => true, SendAsync) is { } sent)
            {
                if (sent.Result.Outcome == DeliveryOutcome.Confirmed)
                {
                    SeasonalStartup.Logger.Info("[SPT Leaderboard] The website saved the seasonal perks.");
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SeasonalStartup.Logger.Warning($"Could not update the perk queue ({error.GetType().Name}).");
        }
    });

    private async Task<DeliveryResult> SendAsync(DeliveryRecord record, CancellationToken cancellationToken)
    {
        string? token = credentials.TokenFor(new MongoId(record.Profile));
        if (token == null)
        {
            return new DeliveryResult(DeliveryOutcome.NotSent, "no wallet credential");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, WebsiteWallet.Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(record.Payload, Encoding.UTF8, "application/json");
        using var reply = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        string body = await reply.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var retryAfter = reply.Headers.RetryAfter;
        return PerkReply.Read(record.Payload, (int)reply.StatusCode, body,
            retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow);
    }
}

[Injectable]
public sealed class SeasonalUpdate(SeasonalSaves saves, PerkDelivery perks) : IOnUpdate
{
    public async Task<bool> OnUpdateAsync(long secondsSinceLastRun, CancellationToken cancellationToken)
    {
        if (!saves.Enabled)
        {
            return false;
        }

        perks.Send();
        if (secondsSinceLastRun < 60)
        {
            return false;
        }

        await saves.UpdateCharactersAsync();
        return true;
    }
}
