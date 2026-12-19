using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.UI.Ragfair;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    internal class RagfairScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return typeof(RagfairScreen).GetMethod(
                "Show",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[]
                {
                    typeof(Profile),
                    typeof(InventoryController),
                    typeof(Il2CppReferenceArray<CompoundItem>),
                    typeof(IHealthController),
                    typeof(IEftSession),
                    typeof(RagfairSearch)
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
                HeartbeatSender.Send(PlayerState.IN_FLEA); 
                Utils.Logger.LogDebugWarning("[State] Player opened Flea screen");
            }

            return true;
        }
    }
}
