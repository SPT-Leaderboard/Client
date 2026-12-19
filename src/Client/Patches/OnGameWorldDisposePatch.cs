using System.Reflection;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Utils;
using UnityEngine;

namespace SPTLeaderboard.Patches
{
    public class OnGameWorldDisposePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(GameWorld).GetMethod(
                "Dispose",
                BindingFlags.Instance | BindingFlags.Public);

        [PatchPrefix]
        static void Prefix()
        {
#if DEBUG || BETA
            OverlayDebug.Instance.Disable();
#endif
            LeaderboardPlugin.Instance.ZoneTrackerService?.Disable();
#if DEBUG || BETA
            if (LeaderboardPlugin.Instance.ZoneInterface)
            {
                Object.Destroy(LeaderboardPlugin.Instance.ZoneInterface.gameObject);
                LeaderboardPlugin.Instance.ZoneInterface = null;
            }
#endif
            Utils.Logger.LogDebugWarning("Player dispose world");
        }
    }
}