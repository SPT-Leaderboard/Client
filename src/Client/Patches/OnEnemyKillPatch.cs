using System.Reflection;
using EFT;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Services;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    public class OnEnemyKillPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            var targetType = typeof(EFT.BaseStatisticsManager);
            return targetType?.GetMethod(
                "OnEnemyKill",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            );
        }

        [PatchPrefix]
        static bool Prefix(
            EFT.Ballistics.DamageInfo damage,
            EBodyPart bodyPart,
            WildSpawnType role,
            float distance)
        {
            if (!Settings.Instance.EnableSendData.Value)
                return true;
            
            IObserverToPlayerBridge player = damage.Player;
            if (player?.iPlayer?.TryCast<Player>() != PlayerHelper.Instance.Player)
            {
                return true;
            }
            
            var zoneTracker = LeaderboardPlugin.Instance?.ZoneTrackerService;
            if (zoneTracker != null && zoneTracker.CurrentZone != null)
            {
                zoneTracker.OnEnemyKilledInZone(damage, role.ToStringNoBox(), distance, bodyPart);
            }

            PlayerHelper.LastActionState = ActionState.KILLED_ENEMY;
#if DEBUG
            LocalizationService.Notification($"role={role.ToStringNoBox()}");
#endif
            Utils.Logger.LogDebugWarning($"[OnEnemyKill] " +
                $"distance={distance:F1}, " +
                $"role={role.ToStringNoBox()}, " +
                $"bodyPart={bodyPart}, " +
                $"zone={zoneTracker?.CurrentZone?.Name ?? "None"}");
            
            return true;
        }
    }
}

