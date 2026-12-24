using System.Text.Json.Serialization;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Helpers.Traders;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Request;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Seasons;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Makes the season rewards claimable. SPT has neither the season quests nor a claim handler.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SeasonalRewards(SeasonTable season, TemplateTable templates, SeasonalSaves saves,
    HttpResponseUtil response)
{
    private IEnumerable<SeasonalReward> All => season.Active.Season?.SeasonalRewards ?? [];

    internal void RemoveMissingQuestConditions()
    {
        foreach (var reward in All)
        {
            // A quest that SPT adds later is required again.
            reward.Conditions?.RemoveAll(condition => condition.ConditionType == "Quest"
                && !(condition.Target?.Item is { } quest && templates.Quests.ContainsKey(new MongoId(quest))));
        }
    }

    internal ItemEventRouterResponse Obtain(PmcData pmc, MongoId rewardId, MongoId sessionId,
        ItemEventRouterResponse output)
    {
        var reward = All.FirstOrDefault(entry => entry.Id == rewardId);
        if (reward == null || !saves.IsSeasonal(sessionId) || !(reward.Conditions ?? []).All(condition =>
                condition.ConditionType == "Level" && pmc.Info?.Level >= condition.Value))
        {
            return response.AppendErrorToOutput(output, "This season reward is not available");
        }

        var claimed = pmc.SeasonalRewards?.Dictionary ?? [];
        if (!claimed.TryGetValue(reward.SeasonId, out var rewards))
        {
            claimed[reward.SeasonId] = rewards = [];
        }

        if (!rewards.Contains(reward.Id))
        {
            rewards.Add(reward.Id);
        }

        pmc.SeasonalRewards = new DictionaryOrList<MongoId, List<MongoId>>(claimed, null);
        output.ProfileChanges[sessionId].SeasonalRewards = pmc.SeasonalRewards;
        return output;
    }

    internal IEnumerable<Reward> ClaimedOffers(PmcData? pmc, MongoId traderId)
    {
        var claimed = pmc?.SeasonalRewards?.Dictionary;
        if (claimed == null)
        {
            return [];
        }

        return All.Where(reward => claimed.GetValueOrDefault(reward.SeasonId)?.Contains(reward.Id) == true)
            .SelectMany(reward => reward.Rewards ?? [])
            .Where(reward => reward.Type == RewardType.AssortmentUnlock
                && reward.TraderId?.ToString() == traderId.ToString());
    }
}

public sealed record ObtainSeasonalRewardRequest : BaseInteractionRequestData
{
    [JsonPropertyName("seasonalRewardConfigId")]
    public MongoId SeasonalRewardConfigId { get; set; }
}

[Injectable]
public sealed class SeasonalRewardRouter(SeasonalRewards rewards) : ItemEventRouter(
[
    new ItemRouteAction<ObtainSeasonalRewardRequest>("ObtainSeasonalReward",
        (_, pmc, request, session, output, _) =>
            ValueTask.FromResult(rewards.Obtain(pmc, request.SeasonalRewardConfigId, session, output)))
]);

/// <summary>
/// Claimed season offers are added to the trader the same way as battle pass offers.
/// </summary>
[HarmonyPatch(typeof(BattlePassAssortHelper), nameof(BattlePassAssortHelper.AppendClaimedOffers))]
internal static class SeasonalRewardOfferPatch
{
    private static readonly Action<BattlePassAssortHelper, TraderAssort, MongoId, Reward> Append =
        AccessTools.MethodDelegate<Action<BattlePassAssortHelper, TraderAssort, MongoId, Reward>>(
            AccessTools.Method(typeof(BattlePassAssortHelper), "Append"));

    private static void Postfix(BattlePassAssortHelper __instance, PmcData? pmcProfile, MongoId traderId,
        TraderAssort assort)
    {
        foreach (var reward in SeasonalStartup.Rewards.ClaimedOffers(pmcProfile, traderId))
        {
            Append(__instance, assort, traderId, reward);
        }
    }
}
