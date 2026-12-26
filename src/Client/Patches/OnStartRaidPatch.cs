using System.Reflection;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Integrations;
using SPTLeaderboard.Seasonal;
using SPTLeaderboard.Services;
using SPTLeaderboard.Utils;
using UnityEngine;

namespace SPTLeaderboard.Patches
{
    internal class OnStartRaidPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(EftClientBackendSession).GetMethod(
                "LocalRaidStarted",
                BindingFlags.Instance | BindingFlags.Public);

        [PatchPrefix]
        static bool Prefix(LocalRaidSettings settings)
        {
            var raidId = SeasonalSession.IsActive
                ? RaidDelivery.Instance.StartRaid(SeasonalSession.GetSessionId(EGameMode.PvpSeason))
                : null;

            if (!Settings.CanSend)
            {
                LeaderboardPlugin.Instance.TrackingLoot.Unsubscribe();
                return true;
            }
            
            HitsTracker.Instance.Clear();

            LeaderboardPlugin.Instance.HasOtherFikaPlayers =
                FikaInterop.TryGetHasOtherHumanPlayers(out var hasOtherHumanPlayers) && hasOtherHumanPlayers;

            LeaderboardPlugin.Instance.TrackingLoot.OnStartRaid(settings, raidId);
            
            LeaderboardPlugin.Instance.CreateIconPlayer();
            LeaderboardPlugin.Instance.StartInRaidHeartbeat();
            Utils.Logger.LogDebugWarning("[State] Player started raid");
            return true;
        }
    }
}
