using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    public class OnPlayerAddedItem: ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(Player).GetInterfaceMap(typeof(IAddHandler)).TargetMethods[0];
    
        [PatchPostfix]
        static void Postfix(Player __instance, AddItemEventArgs eventArgs)
        {
            if (!Configuration.Settings.CanSend)
                return;

            if (__instance == PlayerHelper.Instance.Player)
            {
                foreach (var item in eventArgs.Item.GetAllItems())
                {
                    LeaderboardPlugin.Instance.TrackingLoot.Add(item);
                }
            }
        }

    }
}
