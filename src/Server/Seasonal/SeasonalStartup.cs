using HarmonyLib;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton, OnLoadOrder.PostLoad)]
public sealed class SeasonalStartup(SeasonalSaves saves, WebsiteSeasonCards cards, WebsiteWallet wallet, SeasonalCheckout checkout,
    SeasonalModifiers modifiers, SeasonalHideout hideout, PerkDelivery perks, SeasonalRewards rewards,
    ISptLogger<SeasonalStartup> logger) : IOnLoad
{
    internal static SeasonalCheckout Checkout { get; private set; } = null!;
    internal static WebsiteWallet Wallet { get; private set; } = null!;
    internal static WebsiteSeasonCards Cards { get; private set; } = null!;
    internal static SeasonalSaves Saves { get; private set; } = null!;
    internal static SeasonalModifiers Modifiers { get; private set; } = null!;
    internal static SeasonalHideout Hideout { get; private set; } = null!;
    internal static PerkDelivery Perks { get; private set; } = null!;
    internal static SeasonalRewards Rewards { get; private set; } = null!;
    internal static ISptLogger<SeasonalStartup> Logger { get; private set; } = null!;

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        Saves = saves;
        Cards = cards;
        Wallet = wallet;
        Checkout = checkout;
        Modifiers = modifiers;
        Hideout = hideout;
        Perks = perks;
        Rewards = rewards;
        Logger = logger;
        rewards.RemoveMissingQuestConditions();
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

        await saves.RestoreAsync();
        saves.Enabled = true;
        logger.Info("[SPT Leaderboard] Seasonal profiles ready.");
    }
}
