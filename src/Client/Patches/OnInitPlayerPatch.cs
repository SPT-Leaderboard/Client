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
                if (__result.Status == TaskStatus.RanToCompletion && __instance && __instance.IsYourPlayer)
                    PlayerHelper.Instance.Player = __instance;
            }
        }
    }
}
