using HarmonyLib;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton, OnLoadOrder.PostLoad)]
public sealed class SeasonalStartup(SeasonalSaves saves, WebsiteSeasonCards cards, WebsiteWallet wallet, SeasonalCheckout checkout, ISptLogger<SeasonalStartup> logger) : IOnLoad
{
    internal static SeasonalCheckout Checkout { get; private set; } = null!;
    internal static WebsiteWallet Wallet { get; private set; } = null!;
    internal static WebsiteSeasonCards Cards { get; private set; } = null!;
    internal static SeasonalSaves Saves { get; private set; } = null!;
    internal static ISptLogger<SeasonalStartup> Logger { get; private set; } = null!;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        Saves = saves;
        Cards = cards;
        Wallet = wallet;
        Checkout = checkout;
        Logger = logger;
        saves.Load();

        var harmony = new Harmony("github.SPT-Leaderboard.Server.Seasonal");
        try
        {
            harmony.PatchAll(typeof(SeasonalStartup).Assembly);
        }
        catch
        {
            harmony.UnpatchSelf();
            throw;
        }

        saves.Enabled = true;
        logger.Info("[SPT Leaderboard] Seasonal profiles ready.");
        return Task.CompletedTask;
    }
}
