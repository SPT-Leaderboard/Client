using HarmonyLib;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.HttpResponse;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Servers;

namespace SPTLeaderboard.Server.Seasonal;

[HarmonyPatch(typeof(ProfileCallbacks), nameof(ProfileCallbacks.GetCharacterSelectionProfiles))]
internal static class WebsiteCardPatch
{
    private static void Postfix(MongoId sessionID, ref ValueTask<StreamedJsonBody> __result)
    {
        __result = EnrichAsync(__result, sessionID);
    }

    private static async ValueTask<StreamedJsonBody> EnrichAsync(ValueTask<StreamedJsonBody> original,
        MongoId sessionId)
    {
        var result = await original;
        if (result.Payload is not GetBodyResponseData<Dictionary<string, CharacterSelectionProfileData>> { Data: { } cards }
            || !cards.TryGetValue("pvp-season", out var card) || card.Status == "locked")
        {
            return result;
        }

        var feed = await SeasonalStartup.Cards.ReadAsync();
        if (feed?.Profiles == null)
        {
            return result;
        }

        var link = SeasonalStartup.Saves.ForSession(sessionId);
        var player = FindPlayer(feed, link, sessionId);
        if (player != null && link != null)
        {
            await SeasonalStartup.Saves.InitializeSyncedEconomyAsync(new MongoId(link.Seasonal));
        }

        if (player != null || feed.SeasonEndsAt.HasValue)
        {
            card.SeasonalInfo ??= new CharacterSelectionSeasonalInfo();
            if (player != null)
            {
                card.SeasonalInfo.KdPmc = player.KdPmc;
                card.SeasonalInfo.RaidsSurvivedPmc = player.RaidsSurvivedPmc;
            }

            card.SeasonalInfo.SeasonEndAt = feed.SeasonEndsAt?.ToString("O");
        }

        return result;
    }

    internal static WebsiteCardProfile? FindPlayer(WebsiteCardFeed? feed, SeasonalLink? link, MongoId sessionId)
    {
        return feed?.Profiles?.FirstOrDefault(profile => profile != null && profile.Id == link?.Seasonal)
            ?? feed?.Profiles?.FirstOrDefault(profile => profile != null
                && profile.Id == (link?.Owner ?? sessionId.ToString()));
    }
}

[HarmonyPatch(typeof(MatchCallbacks), nameof(MatchCallbacks.EndLocalRaidAsync))]
internal static class WebsiteRaidRefreshPatch
{
    private static void Postfix(MongoId sessionID, ref ValueTask<string> __result)
    {
        if (SeasonalStartup.Saves.IsSeasonal(sessionID))
        {
            __result = RefreshAfterSaveAsync(__result, sessionID);
        }
    }

    private static async ValueTask<string> RefreshAfterSaveAsync(ValueTask<string> original, MongoId sessionId)
    {
        string result = await original;
        var feed = await SeasonalStartup.Cards.ReadAsync(afterRaid: true);
        if (WebsiteCardPatch.FindPlayer(feed, SeasonalStartup.Saves.ForSession(sessionId), sessionId) != null)
        {
            await SeasonalStartup.Saves.InitializeSyncedEconomyAsync(sessionId);
        }
        return result;
    }
}
