using System.Reflection;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Integrations;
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
            if (!Settings.Instance.EnableSendData.Value)
                return true;
            
            HitsTracker.Instance.Clear();

            LeaderboardPlugin.Instance.HasOtherFikaPlayers =
                FikaInterop.TryGetHasOtherHumanPlayers(out var hasOtherHumanPlayers) && hasOtherHumanPlayers;

            LeaderboardPlugin.Instance.TrackingLoot.OnStartRaid(settings.playerSide);
            
            LeaderboardPlugin.Instance.CreateIconPlayer();
            LeaderboardPlugin.Instance.StartInRaidHeartbeat();
            Utils.Logger.LogDebugWarning("[State] Player started raid");
            PlayerHelper.Instance.LastDeathPosition = Vector3.zero;
            return true;
        }
    }
}
