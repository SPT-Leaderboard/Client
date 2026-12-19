using System;
using Newtonsoft.Json;
using SPTLeaderboard.Data;
using SPTLeaderboard.Services;

namespace SPTLeaderboard.Utils
{
    public static class ConfigUpdater
    {
        public static void UpdateEquipmentLimits()
        {
            try
            {
                var session = PlayerHelper.GetSession();
                if (session?.Profile == null)
                    return;

                var request = NetworkApiRequest.Create(GlobalData.ConfigUrl);
                request.OnSuccess = (response, code) =>
                {
                    var configResponse = JsonConvert.DeserializeObject<ConfigResponseData>(response);
                    if (configResponse == null)
                    {
                        Logger.LogWarning("[ConfigUpdater] Empty config response; keeping current equipment limits");
                        return;
                    }

                    var newConfig = configResponse.Config;
                    if (newConfig == null)
                    {
                        Logger.LogWarning("[ConfigUpdater] Response contains no equipment limits; keeping current limits");
                        return;
                    }

                    if (newConfig.TacticalVest <= 0 || newConfig.Pockets <= 0 || newConfig.Backpack <= 0 ||
                        newConfig.SecuredContainer <= 0 || newConfig.Stash <= 0)
                    {
                        Logger.LogWarning("[ConfigUpdater] Invalid equipment limits; keeping current limits");
                        return;
                    }

                    GlobalData.EquipmentLimits = newConfig;
                    LeaderboardPlugin.Instance.configLimitsUpdated = true;
                    Logger.LogInfo($"[ConfigUpdater] Equipment limits applied (authorized: {configResponse.Authorized})");
                };
                request.SetData(JsonConvert.SerializeObject(new ConfigRequestData
                {
                    PlayerId = session.Profile.Id,
                    Token = EncryptionService.Instance.Token,
                    Password = EncryptionService.Instance.Password
                }));
                request.Send();
            }
            catch (Exception ex)
            {
                Logger.LogError($"Error update limits config: {ex.Message}");
            }
        }
    }
}
