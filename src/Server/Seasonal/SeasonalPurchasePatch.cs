using System.Reflection;
using HarmonyLib;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Services.Commerce;

namespace SPTLeaderboard.Server.Seasonal;

internal static class ShopPage
{
    private const string PageName = "SPTarkov.Server.Web.Pages.Shop.ExpansionsPage";

    internal static MethodBase? Find(string name) =>
        AccessTools.TypeByName(PageName) is { } type ? AccessTools.DeclaredMethod(type, name) : null;

    internal static MongoId? SessionId(object page) =>
        AccessTools.Field(page.GetType(), "_sessionId")?.GetValue(page) is MongoId id ? id : null;
}

[HarmonyPatch]
internal static class ShopEntryCheckPatch
{
    private static MethodBase? TargetMethod() => ShopPage.Find("OnParametersSet");
    private static bool Prepare() => TargetMethod() != null;

    private static void Postfix(object __instance)
    {
        var session = ShopPage.SessionId(__instance);
        if (session.HasValue && SeasonalStartup.Saves.IsSeasonal(session.Value))
        {
            _ = SeasonalStartup.Wallet.RefreshAsync(session.Value);
        }
    }
}

[HarmonyPatch(typeof(TarcoinStoreService), nameof(TarcoinStoreService.TryPurchaseAsync))]
internal static class SeasonalPurchasePatch
{
    private static bool Prefix(MongoId sessionId, string offerId, int count, ref Task<ShopPurchaseReceipt> __result)
    {
        if (!SeasonalStartup.Saves.IsSeasonal(sessionId)
            || SeasonalCheckout.IsPermitted(sessionId, offerId, count))
        {
            return true;
        }

        __result = SeasonalStartup.Checkout.BuyAsync(sessionId, offerId, count);
        return false;
    }
}
