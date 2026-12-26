using System;
using System.Reflection;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Services;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    internal class OnEndRaidPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(EftClientBackendSession).GetMethod(
                "LocalRaidEnded",
                BindingFlags.Instance | BindingFlags.Public);

        [PatchPrefix]
        static bool Prefix(SessionResult results)
        {
            LeaderboardPlugin.Instance.StopInRaidHeartbeat();
            LeaderboardPlugin.Instance.TrackingLoot.Unsubscribe();

            if (!Settings.CanSend)
                return true;

            HeartbeatSender.Send(results.result == ExitStatus.Transit ? PlayerState.IN_TRANSIT : PlayerState.RAID_END);
            
            Utils.Logger.LogDebugWarning("[State] Player ended raid");
            return true;
        }

        [PatchPostfix]
        static void Postfix(LocalRaidSettings settings, SessionResult results)
        {
            if (!Settings.CanSend)
                return;

            try
            {
                Utils.Logger.LogDebugInfo("[RaidReport] Preparing leaderboard report");
                ProcessProfileService.Create().ProcessAndSendProfile(settings, results);
            }
            catch (Exception ex)
            {
                Utils.Logger.LogError($"[RaidReport] Failed to prepare leaderboard report: {ex}");
            }
        }
    }
}
