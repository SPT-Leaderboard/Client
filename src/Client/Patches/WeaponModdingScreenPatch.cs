using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI.WeaponModding;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    internal class WeaponModdingScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(WeaponModdingScreen).GetMethod(
                "Show",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[]
                {
                    typeof(Item),
                    typeof(InventoryController),
                    typeof(Il2CppReferenceArray<CompoundItem>)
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
                HeartbeatSender.Send(PlayerState.IN_MODDING);
                Utils.Logger.LogDebugWarning("[State] Player opened WeaponModding screen");
            }

            return true;
        }
    }
}
