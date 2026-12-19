using System.Reflection;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    public class OnEnemyDamagePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            var targetType = typeof(EFT.BaseStatisticsManager);
            return targetType?.GetMethod(
                "OnEnemyDamage",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            );
        }

        [PatchPostfix]
        static void PostFix(
            EFT.Ballistics.DamageInfo damage,
            EBodyPart bodyPart,
            EPlayerSide playerSide,
            WildSpawnType role,
            bool isHeavyDamage,
            float distance)
        {
            if (!Settings.Instance.EnableSendData.Value)
                return;
            
            if (damage.Weapon is not EFT.InventoryLogic.ThrowWeap)
            {
                HitsTracker.Instance.AddHit(distance, bodyPart);
            }
            
            Utils.Logger.LogDebugWarning($"[OnEnemyDamage Postfix] side={playerSide} role={role} body={bodyPart} dist={distance:0.0} heavy={isHeavyDamage}");
        }
    }
}
