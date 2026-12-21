using System.Collections.Concurrent;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Services.Commerce;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class SeasonalCheckout(TarcoinStoreService shop, WebsiteWallet wallet)
{
    private static readonly AsyncLocal<DeliveryPermit?> Permit = new();
    private readonly ConcurrentDictionary<MongoId, SemaphoreSlim> _locks = new();

    internal static bool IsPermitted(MongoId sessionId, string offerId, int quantity)
    {
        var permit = Permit.Value;
        return permit != null && permit.SessionId == sessionId
            && permit.Offer == offerId && permit.Quantity == quantity;
    }

    internal static bool ConsumeAuthorization(MongoId sessionId, int cost)
    {
        var permit = Permit.Value;
        return permit != null && permit.SessionId == sessionId && permit.Cost == cost
            && Interlocked.Exchange(ref permit.Spent, 1) == 0;
    }

    internal async Task<ShopPurchaseReceipt> BuyAsync(MongoId sessionId, string offer, int quantity)
    {
        var gate = _locks.GetOrAdd(sessionId, static _ => new SemaphoreSlim(1));
        await gate.WaitAsync().ConfigureAwait(false);
        string? recorded = null;
        try
        {
            if (!SeasonalStartup.Saves.IsSeasonal(sessionId) || !SeasonalStartup.Saves.HasProfile(sessionId)
                || SeasonalStartup.Saves.IsWiped(sessionId) || quantity is < 1 or > 100
                || offer is not { Length: 24 } || !offer.All(Uri.IsHexDigit))
            {
                return Denied();
            }

            var catalogOffer = shop.GetOffer(offer);
            var price = shop.GetPrices([offer]).FirstOrDefault();
            if (catalogOffer == null || price == null || !shop.IsDeliverable(catalogOffer)
                || (!catalogOffer.Countable && (quantity != 1 || shop.HasPurchased(sessionId, catalogOffer))))
            {
                return Denied();
            }

            long cost = (long)price.AmountWithDiscount * quantity;
            if (cost is <= 0 or > int.MaxValue)
            {
                return Denied();
            }

            shop.CollectDeliverables(catalogOffer, out var visited, out _);
            string request = Guid.NewGuid().ToString("N");
            var reply = await wallet.PurchaseAsync(sessionId, offer, quantity, (int)cost, request, visited)
                .ConfigureAwait(false);
            var purchase = reply?.Purchase;
            if (reply is not { Season: > 0 } || purchase == null || purchase.State != "recorded"
                || purchase.Offer != offer || purchase.Cost != cost || purchase.Quantity != quantity)
            {
                return reply?.Declined == true
                    ? new ShopPurchaseReceipt(ShopPurchaseOutcome.InsufficientBalance)
                    : Denied();
            }

            recorded = request;
            var previous = Permit.Value;
            Permit.Value = new DeliveryPermit(sessionId, offer, quantity, (int)cost);
            ShopPurchaseReceipt receipt;
            try
            {
                // The permit lets the native delivery run and replaces its local TarCoin spend.
                receipt = await shop.TryPurchaseAsync(sessionId, offer, quantity).ConfigureAwait(false);
            }
            finally
            {
                Permit.Value = previous;
            }

            if (receipt.Outcome != ShopPurchaseOutcome.Success)
            {
                await wallet.RefundAsync(sessionId, request).ConfigureAwait(false);
                recorded = null;
                return receipt;
            }

            recorded = null;
            _ = wallet.RefreshAsync(sessionId, force: true);
            return receipt;
        }
        catch (Exception error)
        {
            if (recorded != null)
            {
                await wallet.RefundAsync(sessionId, recorded).ConfigureAwait(false);
            }

            SeasonalStartup.Logger.Warning($"Seasonal purchase was stopped ({error.GetType().Name}).");
            return Denied();
        }
        finally
        {
            gate.Release();
        }
    }

    private static ShopPurchaseReceipt Denied() => new(ShopPurchaseOutcome.NotDeliverable);

    private sealed class DeliveryPermit(MongoId sessionId, string offer, int quantity, int cost)
    {
        internal MongoId SessionId { get; } = sessionId;
        internal string Offer { get; } = offer;
        internal int Quantity { get; } = quantity;
        internal int Cost { get; } = cost;
        internal int Spent;
    }
}
