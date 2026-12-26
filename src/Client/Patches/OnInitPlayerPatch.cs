using System.Reflection;
using Il2CppSystem.Threading.Tasks;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    public class OnInitPlayerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(Player).GetMethod(
                "Init",
                BindingFlags.Instance | BindingFlags.Public);

        [PatchPostfix]
        static void PostFix(Player __instance, Task __result)
        {
            if (!Configuration.Settings.CanSend)
                return;

            var plugin = LeaderboardPlugin.Instance;
            if (__result.IsCompleted)
            {
                SetLocalPlayer();
                return;
            }

            plugin.FixedTick += CheckInitialization;

            void CheckInitialization()
            {
                if (!__result.IsCompleted)
                    return;

                plugin.FixedTick -= CheckInitialization;
                SetLocalPlayer();
            }

            void SetLocalPlayer()
            {
                if (Configuration.Settings.CanSend && __result.Status == TaskStatus.RanToCompletion && __instance && __instance.IsYourPlayer)
                {
                    PlayerHelper.Instance.Player = __instance;
                    plugin.TrackingLoot.Subscribe(__instance.InventoryController);
                }
            }
        }
    }
}
