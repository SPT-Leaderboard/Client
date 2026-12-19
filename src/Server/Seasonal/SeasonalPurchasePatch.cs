using System.Text.Json;
using HarmonyLib;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Services.Commerce;

namespace SPTLeaderboard.Server.Seasonal;

[HarmonyPatch(typeof(TarcoinStoreService), nameof(TarcoinStoreService.TryPurchaseAsync))]
internal static class SeasonalPurchasePatch
{
    private static readonly SemaphoreSlim FileLock = new(1);

    private static void Postfix(MongoId sessionId, string offerId, int count,
        ref Task<ShopPurchaseReceipt> __result)
    {
        if (SeasonalStartup.Saves.IsSeasonal(sessionId))
        {
            __result = RecordPurchaseAsync(__result, sessionId, offerId, count);
        }
    }

    private static async Task<ShopPurchaseReceipt> RecordPurchaseAsync(Task<ShopPurchaseReceipt> original,
        MongoId sessionId, string offerId, int count)
    {
        var receipt = await original;
        if (receipt.Outcome != ShopPurchaseOutcome.Success)
        {
            return receipt;
        }

        await FileLock.WaitAsync();
        try
        {
            string path = Path.Combine("user", "seasonal-characters", sessionId + ".purchases.jsonl");
            string record = JsonSerializer.Serialize(new { offerId, count, receipt.TransactionId });
            await File.AppendAllTextAsync(path, record + Environment.NewLine);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SeasonalStartup.Logger.Warning($"Could not record the completed Seasonal purchase ({error.GetType().Name}).");
        }
        finally
        {
            FileLock.Release();
        }

        return receipt;
    }
}
