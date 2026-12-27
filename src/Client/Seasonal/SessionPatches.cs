#nullable enable
using System.Collections.Generic;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using PerkList = Il2CppSystem.Collections.Generic.IReadOnlyCollection<EFT.MongoID>;
using NativeTask = Il2CppSystem.Threading.Tasks.Task;
using CreateTask = Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult>;

namespace SPTLeaderboard.Seasonal;

internal sealed class BackendSessionPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(TarkovApplication), nameof(TarkovApplication.CreateBackendInstance),
            [typeof(bool), typeof(string), typeof(EGameMode)]);
    }

    [PatchPrefix]
    private static bool Prefix(TarkovApplication __instance, ref string __1, EGameMode __2)
    {
        SeasonalSession.SetBackend(__instance._backendUrl, __1, __2);
        if (__2 == EGameMode.PvpSeason)
        {
            if (!SeasonalSession.TryLink(__1))
            {
                LeaderboardPlugin.logger.LogWarning("Seasonal backend did not receive a linked save.");
                SeasonalSession.Select(false);
                return false;
            }
        }

        SeasonalSession.Select(__2 == EGameMode.PvpSeason);
        string? replacement = SeasonalSession.GetSessionId(__2);
        if (replacement != null && __1 != replacement)
        {
            __1 = replacement;
            LeaderboardPlugin.logger.LogInfo($"Bound the {__2} backend to its save.");
        }
        return true;
    }
}

internal sealed class CharacterSelectionPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(CharacterSelectionScreen.CharacterSelectionScreenController),
            nameof(CharacterSelectionScreen.CharacterSelectionScreenController.SubmitAsync),
            [typeof(EGameMode), typeof(CharacterSelectionProfileData)]);
    }

    [PatchPrefix]
    private static bool Prefix(CharacterSelectionScreen.CharacterSelectionScreenController __instance,
        EGameMode __0, CharacterSelectionProfileData? __1, ref NativeTask __result)
    {
        if (__0 != EGameMode.PvpSeason)
            SeasonalModCheck.Cancel();
        else if (SeasonalModCheck.Defer(__instance, __1))
        {
            __result = NativeTask.CompletedTask;
            return false;
        }

        if (__0 == EGameMode.PvpSeason && !SeasonalSession.TryLink())
        {
            LeaderboardPlugin.logger.LogWarning("Seasonal selection stopped because the save could not be linked.");
            __result = NativeTask.CompletedTask;
            return false;
        }

        SeasonalSession.Select(__0 == EGameMode.PvpSeason);
        return true;
    }
}

internal sealed class ProfileCreationPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(ClientBackendSession), nameof(ClientBackendSession.CreateProfile),
            [typeof(EPlayerSide), typeof(string), typeof(string), typeof(string), typeof(PerkList)]);
    }

    [PatchPrefix]
    private static bool Prefix(ClientBackendSession __instance, PerkList? __4, ref CreateTask __result)
    {
        if (!SeasonalSession.SeasonalSelected && __instance.GameMode != EGameMode.PvpSeason)
        {
            return true;
        }

        if (__instance.GameMode == EGameMode.PvpSeason
            && SeasonalSession.GetSessionId(EGameMode.PvpSeason) == __instance.PhpSessionId)
        {
            var perks = new List<string>();
            if (__4 != null)
            {
                foreach (var perk in __4)
                {
                    perks.Add(perk.ToString());
                }
            }

            if (SeasonalSession.PrepareCreation(__instance.PhpSessionId, perks.ToArray()))
            {
                return true;
            }
        }

        const string message = "Seasonal creation was blocked because the backend was not bound to the prepared Seasonal save.";
        LeaderboardPlugin.logger.LogWarning(message);
        __result = NativeTask.FromException<IResult>(new Il2CppSystem.InvalidOperationException(message));
        return false;
    }
}

internal sealed class SeasonalRaidMatchingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(TarkovApplication), nameof(TarkovApplication.NetworkGameMatching),
            [typeof(string), typeof(EMatchingType), typeof(Il2CppSystem.Threading.CancellationToken)]);
    }

    [PatchPrefix]
    private static bool Prefix(TarkovApplication __instance, EMatchingType __1,
        Il2CppSystem.Threading.CancellationToken __2, ref NativeTask __result)
    {
        string? seasonalId = SeasonalSession.GetSessionId(EGameMode.PvpSeason);
        if (__1 != EMatchingType.Single || seasonalId == null
            || __instance.Session?.GetPhpSessionId() != seasonalId)
        {
            return true;
        }

        var settings = __instance.CurrentRaidSettings;
        settings.RaidMode = ERaidMode.Local;
        settings.IsPveOffline = true;

        LeaderboardPlugin.logger.LogInfo("Starting solo Seasonal raid through local matching.");
        __result = __instance.LocalGameMatching(settings.TimeAndWeatherSettings, false, __2);
        return false;
    }
}
