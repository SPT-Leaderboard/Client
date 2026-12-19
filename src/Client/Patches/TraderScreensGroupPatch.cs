using System.Reflection;
using EFT.UI;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    internal class TraderScreensGroupPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(TraderScreensGroup).GetMethod(
                "Show",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[]
                {
                    typeof(TraderScreensGroup.TraderScreenController)
                },
                null
            );
        }

        [PatchPrefix]
        static bool Prefix()
        {
            if (!Settings.Instance.EnableSendData.Value)
                return true;

            if (!PlayerHelper.HasRaidStarted())
            {
                HeartbeatSender.Send(PlayerState.IN_TRADING); 
                Utils.Logger.LogDebugWarning("[State] Player opened Trader screen");
            }

            return true;
        }
    }
}
