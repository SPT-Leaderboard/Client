using System.Reflection;
using EFT;
using EFT.UI.Matchmaker;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Integrations;

namespace SPTLeaderboard.Patches
{
    internal class OpenLoadingRaidScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(MatchmakerTimeHasCome).GetMethod(
                "Show",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                [
                    typeof(MatchmakerTimeHasCome.TimeHasComeScreenController)
                ],
                null
            );

        [PatchPrefix]
        static bool Prefix()
        {
            if (!Settings.Instance.EnableSendData.Value)
                return true;
            
            Utils.Logger.LogDebugWarning("Player opened Loading raid screen");
            PauseModInterop.OnRaidStart();
            LeaderboardPlugin.Instance.CreateIconFullBodyPlayer();
            return true;
        }
    }
}
