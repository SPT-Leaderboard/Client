using System.Reflection;
using EFT;
using EFT.UI;
using SPTushonka.Reflection.Patching;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Services;
using SPTLeaderboard.Utils;

namespace SPTLeaderboard.Patches
{
    internal class OpenMainMenuScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            typeof(MenuScreen).GetMethod(
                "Show",
                BindingFlags.Instance | BindingFlags.Public,
                null,
                new[]
                {
                    typeof(MenuScreen.MainMenuBaseScreenController)
                },
                null
            );

        [PatchPrefix]
        static bool Prefix()
        {
            if (!Settings.CanSend)
                return true;

            if (!LeaderboardPlugin.Instance.cachedPlayerModelPreview)
            {
                LeaderboardPlugin.Instance.CacheFullBodyPlayerModelView();
            }
            
            if (!LeaderboardPlugin.Instance.engLocaleLoaded)
            { 
                bool hasEnLocale = LocalizationManager.Instance.ContainsCulture("en");
                if (!hasEnLocale)
                {
                    LocalizationService.Instance.LoadEnglishLocale();
                }
                else
                {
                    if (LocalizationService.GetLocaleName("5ea03f7400685063ec28bfa8 ShortName") != "Unknown")
                    {
                        LeaderboardPlugin.Instance.engLocaleLoaded = true;
                    }
                    else
                    {
                        LocalizationService.Instance.LoadEnglishLocale();
                    }
                }
            }

            if (!LeaderboardPlugin.Instance.configLimitsUpdated)
            {
                ConfigUpdater.UpdateEquipmentLimits();
            }
            
            
            if (!PlayerHelper.HasRaidStarted())
            {
                HeartbeatSender.Send(PlayerState.IN_MENU);
                Utils.Logger.LogDebugWarning("[State] Player opened MainMenu screen");
            }
            
            return true;
        }

        [PatchPostfix]
        static void Postfix()
        {
            Seasonal.SeasonalSession.ShowModeNotice();
            if (Settings.CanSend)
                LeaderboardPlugin.Instance.RetryFullBodyIconInMenu();
        }
    }
}
