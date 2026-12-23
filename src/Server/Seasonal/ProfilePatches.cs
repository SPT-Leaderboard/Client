using System.Collections.Concurrent;
using HarmonyLib;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Game;
using SPTarkov.Server.Core.Models.Eft.Launcher;
using SPTarkov.Server.Core.Models.Eft.Profile;

namespace SPTLeaderboard.Server.Seasonal;

[HarmonyPatch(typeof(ProfileCallbacks), nameof(ProfileCallbacks.GetReservedNickname))]
internal static class SeasonalNicknamePatch
{
    private static bool Prefix(MongoId sessionId, ref ValueTask<string> __result)
    {
        var saves = SeasonalStartup.Saves;
        if (!saves.IsSeasonal(sessionId)) return true;
        __result = ValueTask.FromResult(saves.ReservedNicknameBody(sessionId));
        return false;
    }
}

[HarmonyPatch(typeof(ProfileHelper), nameof(ProfileHelper.IsNicknameTaken))]
internal static class SeasonalNicknameAvailabilityPatch
{
    private static void Postfix(ValidateNicknameRequestData nicknameRequest, MongoId sessionId, ref bool __result)
    {
        if (__result && SeasonalStartup.Saves.CanReuseOwnerNickname(sessionId, nicknameRequest.Nickname))
            __result = false;
    }
}

[HarmonyPatch(typeof(ProfileController), nameof(ProfileController.GetCharacterSelectionProfiles))]
internal static class CharacterCardsPatch
{
    [ThreadStatic]
    private static bool _readingOtherProfile;

    private static void Postfix(ProfileController __instance, MongoId sessionId,
        Dictionary<string, CharacterSelectionProfileData> __result)
    {
        if (_readingOtherProfile)
        {
            return;
        }

        var saves = SeasonalStartup.Saves;
        var link = saves.ForSession(sessionId);
        if (link == null)
        {
            if (__result["pve"].Status == "available")
            {
                __result["pvp-season"].Status = "empty";
            }

            return;
        }

        bool seasonalSession = saves.IsSeasonal(sessionId);
        var otherId = new MongoId(seasonalSession ? link.Owner : link.Seasonal);
        var other = new CharacterSelectionProfileData { Status = "empty" };
        if (saves.HasProfile(otherId))
        {
            _readingOtherProfile = true;
            try
            {
                other = __instance.GetCharacterSelectionProfiles(otherId)["pve"];
            }
            finally
            {
                _readingOtherProfile = false;
            }
        }

        var seasonal = seasonalSession ? __result["pve"] : other;
        seasonal.SeasonalInfo = new CharacterSelectionSeasonalInfo
        {
            SelectedSeasonalPerkIds = link.Perks.Select(id => new MongoId(id)).ToList()
        };

        if (seasonalSession)
        {
            __result["pve"] = other;
        }

        __result["pvp-season"] = seasonal;
    }
}

[HarmonyPatch(typeof(GameController), nameof(GameController.GetGameMode))]
internal static class SeasonalModePatch
{
    private static void Postfix(MongoId sessionId, GameModeRequestData requestData, GameModeResponse __result)
    {
        if (requestData.SessionMode == "pvp-season" && SeasonalStartup.Saves.ForSession(sessionId) != null)
        {
            __result.GameMode = "pvp-season";
        }
    }
}

[HarmonyPatch(typeof(ProfileController), nameof(ProfileController.GetMiniProfiles))]
internal static class LauncherProfilesPatch
{
    private static void Postfix(List<MiniProfile> __result)
    {
        __result.RemoveAll(profile => profile.ProfileId is { Length: 24 } id
            && (SeasonalStartup.Saves.IsSeasonal(new MongoId(id)) || SeasonalStartup.Saves.IsOrphaned(new MongoId(id))));
    }
}

[HarmonyPatch(typeof(ProfileCallbacks), nameof(ProfileCallbacks.CreateProfile))]
internal static class CreationGuard
{
    private const string Rejected = """{"err":1,"errmsg":"Seasonal Characters blocked profile creation. Check the server log.","data":null}""";
    private static readonly ConcurrentDictionary<MongoId, byte> Creating = new();

    private static bool Prefix(MongoId sessionID, ref ValueTask<string> __result, out string[]? __state)
    {
        __state = null;
        var saves = SeasonalStartup.Saves;
        var link = saves.ForSession(sessionID);
        if (link == null)
        {
            return true;
        }

        // Fresh accounts and explicit launcher wipes use the stock creation path.
        if (!saves.IsSeasonal(sessionID) && saves.IsWiped(sessionID))
        {
            return true;
        }

        if (saves.IsSeasonal(sessionID) && saves.IsWiped(sessionID) && Creating.TryAdd(sessionID, 0))
        {
            if (saves.TakePreparedPerks(sessionID, out __state))
            {
                return true;
            }

            Creating.TryRemove(sessionID, out _);
        }

        SeasonalStartup.Logger.Warning("Blocked profile creation for an initialized or unprepared save.");
        __result = ValueTask.FromResult(Rejected);
        return false;
    }

    private static void Postfix(MongoId sessionID, ref ValueTask<string> __result, string[]? __state)
    {
        if (__state != null)
        {
            __result = FinishAsync(__result, sessionID, __state);
        }
    }

    private static async ValueTask<string> FinishAsync(ValueTask<string> original, MongoId sessionId, string[] perks)
    {
        try
        {
            string result = await original;
            if (!SeasonalStartup.Saves.IsWiped(sessionId))
            {
                SeasonalStartup.Saves.SavePerks(sessionId, perks);
                await SeasonalStartup.Saves.ApplyPerksAsync(sessionId, perks);
                SeasonalStartup.Logger.Info($"Seasonal character created with {perks.Length} selected perks.");
                SeasonalStartup.Perks.Send();
            }

            return result;
        }
        finally
        {
            Creating.TryRemove(sessionId, out _);
        }
    }
}
