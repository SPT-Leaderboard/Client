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
        static bool Prefix(LocalRaidSettings settings, SessionResult results, out bool __state)
        {
            var tracker = LeaderboardPlugin.Instance.TrackingLoot;
            __state = tracker.Finish(settings, results, Settings.CanSend);
            if (!__state)
                return true;

            LeaderboardPlugin.Instance.StopInRaidHeartbeat();
            if (!Settings.CanSend)
                return true;

            HeartbeatSender.Send(results.result == ExitStatus.Transit ? PlayerState.IN_TRANSIT : PlayerState.RAID_END);
            
            Utils.Logger.LogDebugWarning("[State] Player ended raid");
            return true;
        }

        [PatchPostfix]
        static void Postfix(LocalRaidSettings settings, SessionResult results, bool __state)
        {
            if (!__state || !Settings.CanSend)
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
