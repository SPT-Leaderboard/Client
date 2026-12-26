#nullable enable
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Data;
using SPTLeaderboard.Data.Base;
using SPTLeaderboard.Data.Response;
using SPTLeaderboard.Delivery;
using SPTLeaderboard.Seasonal;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Services;

/// <summary>
/// Stores finished raids on disk and sends them until the API confirms each one.
/// </summary>
internal sealed class RaidDelivery
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        UseCookies = false
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
        DefaultRequestHeaders = { { "X-SPT-Mod", "SPTLeaderboard" } }
    };

    private readonly ConcurrentQueue<Action> _mainThread = new();
    private readonly DeliveryQueue _queue;
    private readonly RaidIdentity _identity;
    private long _nextCheck;
    private volatile bool _sending;

    internal static RaidDelivery Instance { get; private set; } = null!;

    private RaidDelivery(string directory)
    {
        _queue = new DeliveryQueue(Path.Combine(directory, "pending-raids"), RaidReply.RateLimit,
            message => Logger.LogWarning(message));
        _identity = new RaidIdentity(Path.Combine(directory, "current-raid.json"));
        if (_queue.Records.Count > 0)
            Logger.LogInfo($"[RaidDelivery] {_queue.Records.Count} raid(s) are waiting to be sent");
    }

    internal static void Create() => Instance = new RaidDelivery(Path.GetDirectoryName(GlobalData.PathToken)!);

    internal string? StartRaid(string profile)
    {
        try
        {
            var id = _identity.Start(profile);
            Logger.LogInfo($"[RaidDelivery] Raid {id} started");
            return id;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Logger.LogError($"[RaidDelivery] Could not save the raid ID: {error.Message}");
            return _identity.GetUnreported(profile);
        }
    }

    internal void Enqueue(AdditiveProfileData data)
    {
        string? raidId = _identity.GetUnreported(data.Id);
        if (raidId == null)
        {
            Logger.LogWarning("[RaidDelivery] This raid was already reported, skipping");
            return;
        }

        data.RaidId = raidId;
        var payload = JObject.FromObject(data);
        payload.Remove("token");
        payload.Remove("password");
        payload.Remove("modINT");

        _queue.Enqueue(raidId, data.Id, payload.ToString(Formatting.None));
        _identity.MarkReported();
        Logger.LogInfo($"[RaidDelivery] Raid {raidId} saved, {_queue.Records.Count} in the queue");
        _nextCheck = 0;
    }

    /// <summary>
    /// Runs on the game thread while the seasonal character is active.
    /// </summary>
    internal void Update()
    {
        while (_mainThread.TryDequeue(out var action))
            action();

        long now = Environment.TickCount64;
        if (_sending || now < _nextCheck || !Settings.CanSend)
            return;

        _nextCheck = now + 1000;
        string? profile = SeasonalSession.GetSessionId(EGameMode.PvpSeason);
        if (profile == null)
            return;

        int timeout = Settings.Instance.ConnectionTimeout.Value;
        _sending = true;
        _ = Task.Run(() => SendNextAsync(profile, timeout));
    }

    private async Task SendNextAsync(string profile, int timeoutSeconds)
    {
        try
        {
            int code = 0;
            string body = "";
            var sent = await _queue.SendNextAsync(record => record.Profile == profile, async (record, _) =>
            {
                using var timeout = new CancellationTokenSource();
                if (timeoutSeconds > 0)
                    timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, GlobalData.ProfileUrl);
                    request.Content = new StringContent(AddCredentials(record.Payload), Encoding.UTF8,
                        "application/json");
                    using var response = await Http.SendAsync(request, timeout.Token).ConfigureAwait(false);
                    code = (int)response.StatusCode;
                    body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                    var retryAfter = response.Headers.RetryAfter;
                    return RaidReply.Read(record, code, body,
                        retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow, _queue.Now);
                }
                catch (HttpRequestException error) when (error.HttpRequestError is
                    HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError
                    or HttpRequestError.SecureConnectionError or HttpRequestError.ProxyTunnelError)
                {
                    return new DeliveryResult(DeliveryOutcome.NotSent, error.HttpRequestError.ToString());
                }
            }).ConfigureAwait(false);

            if (sent is { } delivery)
                _mainThread.Enqueue(() => Report(delivery.Record, delivery.Result, code, body));
        }
        catch (Exception error)
        {
            Logger.LogError($"[RaidDelivery] {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            _sending = false;
        }
    }

    private static string AddCredentials(string payload)
    {
        var data = JObject.Parse(payload);
        data["modINT"] = EncryptionService.Instance.GetHashMod();
#if DEBUG
        data["token"] = data["password"] = "HIDDEN";
        Logger.LogWarning($"[SendRaidDataAsync] Data {data.ToString(Formatting.None)}");
#endif
        data["token"] = EncryptionService.Instance.Token;
        data["password"] = EncryptionService.Instance.Password;
        return data.ToString(Formatting.None);
    }

    private static void Report(DeliveryRecord record, DeliveryResult result, int code, string body)
    {
        switch (result.Outcome)
        {
            case DeliveryOutcome.Confirmed:
                Logger.LogInfo($"[SendRaidDataAsync] OnSuccess {body}");
                _ = SeasonalSession.RefreshCardsAfterUploadAsync();
                ShowRewards(body);
                break;

            case DeliveryOutcome.PresumedDelivered:
                Logger.LogWarning($"[RaidDelivery] The API already has raid {record.Id}, moved to the archive");
                _ = SeasonalSession.RefreshCardsAfterUploadAsync();
                break;

            // Shown once, the raid stays in the queue and is checked again later.
            case DeliveryOutcome.Rejected or DeliveryOutcome.Invalid when record.Attempts == 1:
                ServerErrorHandler.HandleError(body, code);
                break;
        }
    }

    private static void ShowRewards(string body)
    {
        ResponseRaidData? reply;
        try
        {
            reply = JsonConvert.DeserializeObject<ResponseRaidData>(body);
        }
        catch (JsonException)
        {
            return;
        }

        if (reply == null)
            return;

        if (reply.AddedToBalance > 0 && Settings.Instance.ShowPointsNotification.Value)
            LocalizationService.Notification(LocalizationService.Instance.GetLocaleCoin(reply.AddedToBalance));

        if (reply.BattlePassExp > 0 && Settings.Instance.ShowExperienceNotification.Value)
            LocalizationService.Notification(LocalizationService.Instance.GetLocaleExperience(reply.BattlePassExp));
    }
}
