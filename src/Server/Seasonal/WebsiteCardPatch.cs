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
        if (link != null && link.Perks.Length > 0)
        {
            var linkedSeasonalId = new MongoId(link.Seasonal);
            if (SeasonalStartup.Saves.HasProfile(linkedSeasonalId))
            {
                await SeasonalStartup.Saves.ApplyPerksAsync(linkedSeasonalId, link.Perks);
            }
        }

        if (player != null && link != null)
        {
            var seasonalId = new MongoId(link.Seasonal);
            await SeasonalStartup.Saves.InitializeSyncedEconomyAsync(seasonalId);
            await SeasonalStartup.Wallet.RefreshAsync(seasonalId);
        }

        if (player != null || feed.SeasonEndsAt.HasValue)
        {
            card.SeasonalInfo ??= new CharacterSelectionSeasonalInfo();
            if (player != null)
            {
                card.SeasonalInfo.KdPmc = player.KdPmc;
                card.SeasonalInfo.RaidsSurvivedPmc = player.RaidsSurvivedPmc;
                if (player.AchievementIds != null)
                {
                    var achievements = player.AchievementIds
                        .Where(id => id is { Length: 24 } && id.All(Uri.IsHexDigit))
                        .Select(id => new MongoId(id)).Distinct().ToList();

                    card.SeasonalInfo.Achievements = new CharacterSelectionAchievements
                    {
                        CompletedAchievementIds = achievements
                    };
                }
            }

            card.SeasonalInfo.SeasonEndAt = feed.SeasonEndsAt?.ToString("O");
            if (feed.Season > 0)
            {
                card.SeasonalInfo.SeasonNameLocalizationKey = $"SPTLB Season {feed.Season}";
            }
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
        await SeasonalStartup.Wallet.RefreshAsync(sessionId);
        var feed = await SeasonalStartup.Cards.ReadAsync(afterRaid: true);
        if (WebsiteCardPatch.FindPlayer(feed, SeasonalStartup.Saves.ForSession(sessionId), sessionId) != null)
        {
            await SeasonalStartup.Saves.InitializeSyncedEconomyAsync(sessionId);
        }
        return result;
    }
}
