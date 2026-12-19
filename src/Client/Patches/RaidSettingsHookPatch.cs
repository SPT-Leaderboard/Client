using System.Reflection;
using EFT;
using EFT.UI.Matchmaker;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Data;

namespace SPTLeaderboard.Patches
{
    internal class RaidSettingsHookPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(RaidSettingsWindow), nameof(RaidSettingsWindow.UpdateRaidSettings));
        }

        [PatchPostfix]
        public static void PatchPostfix(RaidSettingsWindow __instance)
        {
            if (!Configuration.Settings.CanSend)
                return;

            var raidSettings = __instance._raidSettings;

            LeaderboardPlugin.Instance.SavedRaidSettingsData = new RaidSettingsData
            {
                BotAmount = raidSettings.BotSettings.BotAmount.ToString(),
                BotDifficulty = raidSettings.WavesSettings.BotDifficulty.ToString(),
                BossesEnabled = raidSettings.WavesSettings.IsBosses,
                BotsEnabled = raidSettings.BotSettings.IsEnabled,
                MetabolismDisabled = raidSettings.MetabolismDisabled,
                FikaCustomRaidSettings = new FikaCustomRaidSettingsPayload()
            };
        }
    }
}
