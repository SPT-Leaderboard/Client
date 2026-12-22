using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Utils;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class WebsiteWallet(TarcoinStoreService shop, HttpResponseUtil response, SaveServer saves,
    WalletCredentials credentials)
{
    private const string Endpoint = "https://sptlb.katrinfoxvr.com/api/main/client/seasonal_wallet.php";
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(2),
        MaxResponseContentBufferSize = 16 * 1024
    };

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ProfileState> _states = new(StringComparer.OrdinalIgnoreCase);

    private static string Key(MongoId sessionId) => sessionId.ToString().ToLowerInvariant();
    private ProfileState State(MongoId sessionId) => _states.GetOrAdd(Key(sessionId), static _ => new ProfileState());
    private SemaphoreSlim Gate(MongoId sessionId) => _locks.GetOrAdd(Key(sessionId), static _ => new SemaphoreSlim(1));

    private bool IsWallet(MongoId sessionId)
    {
        return SeasonalStartup.Saves.IsSeasonal(sessionId) && credentials.TokenFor(sessionId) != null;
    }

    internal int GetBalance(MongoId sessionId)
    {
        return IsWallet(sessionId) ? Volatile.Read(ref State(sessionId).Balance) : 0;
    }

    internal async Task RefreshAsync(MongoId sessionId, bool force = false)
    {
        string? token = credentials.TokenFor(sessionId);
        if (token == null || !SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return;
        }

        var state = State(sessionId);
        var gate = Gate(sessionId);
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!force && DateTimeOffset.UtcNow < state.RefreshAfter)
            {
                return;
            }

            state.RefreshAfter = DateTimeOffset.UtcNow.AddSeconds(5);
            var profile = saves.GetProfile(sessionId);
            var balance = profile?.CharacterData?.PmcData?.TarCoinBalance ?? 0;
            var offers = profile?.PurchasedShopOffers?
                .Where(id => id is { Length: 24 } && id.All(Uri.IsHexDigit))
                .Select(id => id.ToLowerInvariant())
                .Distinct()
                .ToArray() ?? [];

            using var request = CreateRequest(token, new
            {
                action = "balance",
                profileId = sessionId.ToString(),
                balance,
                offers
            });
            using var result = await _http.SendAsync(request).ConfigureAwait(false);
            if (result.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                Volatile.Write(ref state.Balance, 0);
                return;
            }

            result.EnsureSuccessStatusCode();
            var wallet = await result.Content.ReadFromJsonAsync<WalletReply>().ConfigureAwait(false);
            if (wallet is { Balance: >= 0, Season: > 0 })
            {
                Volatile.Write(ref state.Balance, wallet.Balance);
                Volatile.Write(ref state.Season, wallet.Season);
            }
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            SeasonalStartup.Logger.Debug($"Could not sync the SPTLB wallet ({error.GetType().Name}).");
        }
        finally
        {
            gate.Release();
        }
    }

    internal async Task<CheckoutWalletReply?> PurchaseAsync(MongoId sessionId, string offer, int quantity,
        int cost, string requestId, IEnumerable<string>? visitedOffers)
    {
        string? token = credentials.TokenFor(sessionId);
        if (token == null || !SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return null;
        }

        var state = State(sessionId);
        var gate = Gate(sessionId);
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var request = CreateRequest(token, new
            {
                action = "purchase",
                profileId = sessionId.ToString(),
                offerId = offer,
                quantity,
                requestId,
                expectedCost = cost,
                offers = visitedOffers?.ToArray() ?? []
            });
            using var reply = await _http.SendAsync(request).ConfigureAwait(false);
            if (reply.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                return null;
            }

            if (reply.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                return new CheckoutWalletReply(0, Volatile.Read(ref state.Season), null, Declined: true);
            }

            reply.EnsureSuccessStatusCode();
            var result = await reply.Content.ReadFromJsonAsync<CheckoutWalletReply>().ConfigureAwait(false);
            if (result is { Balance: >= 0, Season: > 0 })
            {
                Volatile.Write(ref state.Balance, result.Balance);
                Volatile.Write(ref state.Season, result.Season);
                state.RefreshAfter = DateTimeOffset.UtcNow.AddSeconds(5);
                return result;
            }
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            SeasonalStartup.Logger.Warning($"Seasonal wallet purchase request failed ({error.GetType().Name}).");
        }
        finally
        {
            gate.Release();
        }

        return null;
    }

    internal async Task SavePerksAsync(MongoId sessionId, string[] perks)
    {
        try
        {
            string? token = credentials.TokenFor(sessionId);
            if (token == null || !SeasonalStartup.Saves.IsSeasonal(sessionId))
            {
                return;
            }

            var gate = Gate(sessionId);
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                using var request = CreateRequest(token, new
                {
                    action = "perks",
                    profileId = sessionId.ToString(),
                    perks
                });
                using var reply = await _http.SendAsync(request).ConfigureAwait(false);
                if (!reply.IsSuccessStatusCode)
                {
                    SeasonalStartup.Logger.Warning($"Seasonal perks were not saved on the website ({reply.StatusCode}).");
                }
            }
            finally
            {
                gate.Release();
            }
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or IOException or UnauthorizedAccessException)
        {
            SeasonalStartup.Logger.Warning($"Seasonal perks save request failed ({error.GetType().Name}).");
        }
    }

    internal async Task RefundAsync(MongoId sessionId, string requestId)
    {
        string? token = credentials.TokenFor(sessionId);
        if (token == null || !SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return;
        }

        var state = State(sessionId);
        var gate = Gate(sessionId);
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            using var request = CreateRequest(token, new
            {
                action = "refund",
                profileId = sessionId.ToString(),
                requestId
            });
            using var reply = await _http.SendAsync(request).ConfigureAwait(false);
            if (!reply.IsSuccessStatusCode)
            {
                SeasonalStartup.Logger.Warning("Seasonal wallet refund was not accepted.");
                return;
            }

            var result = await reply.Content.ReadFromJsonAsync<CheckoutWalletReply>().ConfigureAwait(false);
            if (result is { Balance: >= 0, Season: > 0 })
            {
                Volatile.Write(ref state.Balance, result.Balance);
                Volatile.Write(ref state.Season, result.Season);
            }
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            SeasonalStartup.Logger.Warning($"Seasonal wallet refund request failed ({error.GetType().Name}).");
        }
        finally
        {
            gate.Release();
        }
    }

    internal async ValueTask<string> ReadShopBalanceAsync(MongoId sessionId)
    {
        await RefreshAsync(sessionId).ConfigureAwait(false);
        return response.NoBody(shop.GetBalanceResponse(sessionId));
    }

    private HttpRequestMessage CreateRequest(string token, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(body);
        return request;
    }

    private sealed class ProfileState
    {
        internal int Balance;
        internal int Season;
        internal DateTimeOffset RefreshAfter;
    }

    private sealed record WalletReply(int Balance, int Season);
}

[HarmonyPatch(typeof(TarcoinStoreService), nameof(TarcoinStoreService.GetBalance))]
internal static class SeasonalWalletBalancePatch
{
    private static bool Prefix(MongoId sessionId, ref int __result)
    {
        if (!SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return true;
        }

        __result = SeasonalStartup.Wallet.GetBalance(sessionId);
        return false;
    }
}

[HarmonyPatch(typeof(GameCallbacks), nameof(GameCallbacks.GetShopBalance))]
internal static class SeasonalWalletShopPatch
{
    private static bool Prefix(MongoId sessionID, ref ValueTask<string> __result)
    {
        if (!SeasonalStartup.Saves.IsSeasonal(sessionID))
        {
            return true;
        }

        __result = SeasonalStartup.Wallet.ReadShopBalanceAsync(sessionID);
        return false;
    }
}

[HarmonyPatch(typeof(TarcoinStoreService), nameof(TarcoinStoreService.CreditAsync))]
internal static class SeasonalLocalCreditPatch
{
    private static bool Prefix(MongoId sessionId, ref Task __result)
    {
        if (!SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return true;
        }

        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(TarcoinStoreService), nameof(TarcoinStoreService.DepositCarriedTarcoinsAsync))]
internal static class SeasonalLocalDepositPatch
{
    private static bool Prefix(MongoId sessionId, ref Task<int> __result)
    {
        if (!SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return true;
        }

        __result = Task.FromResult(0);
        return false;
    }
}

[HarmonyPatch(typeof(TarcoinStoreService), nameof(TarcoinStoreService.TrySpend))]
internal static class SeasonalLocalSpendPatch
{
    private static bool Prefix(MongoId sessionId, int cost, ref bool __result)
    {
        if (!SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            return true;
        }

        __result = SeasonalCheckout.ConsumeAuthorization(sessionId, cost);
        return false;
    }
}

internal sealed record CheckoutWalletReply(int Balance, int Season, CheckoutWalletPurchase? Purchase,
    bool Declined = false);
internal sealed record CheckoutWalletPurchase(string Offer, int Quantity, int Cost, string State);
