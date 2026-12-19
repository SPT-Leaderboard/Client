using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Newtonsoft.Json;
using SPTushonka.Common.Http;
using SPTLeaderboard.Data;
using SPTLeaderboard.Data.Internal;
using SPTLeaderboard.Services;

namespace SPTLeaderboard.Integrations;

public static class StatTrackInterop
{
    public static readonly SemanticVersioning.Version RequiredVersion = new("2.0.0");

    public static Dictionary<string, Dictionary<string, CustomizedObject>> WeaponInfoOutOfRaid { get; set; } = new();
    
    public static bool? StatTrackLoaded;
    
    public static bool Loaded()
    {
        if (!StatTrackLoaded.HasValue)
        {
            bool present = IL2CPPChainloader.Instance.Plugins.TryGetValue("com.acidphantasm.stattrack", out PluginInfo pluginInfo);
            StatTrackLoaded = present && pluginInfo.Metadata.Version >= RequiredVersion;
        }

        return StatTrackLoaded.Value;
    }
    
    public static Dictionary<string, Dictionary<string, CustomizedObject>> LoadFromServer()
    {
        if (Loaded())
        {
            try
            {
                string json = RequestHandler.GetJson("/stattrack/load");
                WeaponInfoOutOfRaid = JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, CustomizedObject>>>(json);
                return WeaponInfoOutOfRaid;
            }
            catch (Exception ex)
            {
                LeaderboardPlugin.logger.LogError("[StatTrackInterop] Failed to load: " + ex);
                return null;
            }
        }

        return null;
    }
    
    public static Dictionary<string, Dictionary<string, WeaponInfo>> GetAllValidWeapons(string playerId, Dictionary<string, Dictionary<string, CustomizedObject>> info)
    {
        if (!info.ContainsKey(playerId))
        {
            Utils.Logger.LogWarning($"[StatTrack] Not exists data for current player: {playerId}");
            return null;
        }

        var result = new Dictionary<string, Dictionary<string, WeaponInfo>>
        {
            [playerId] = new()
        };

        foreach (var weaponInfo in info[playerId])
        {
            string weaponId = weaponInfo.Key;
            CustomizedObject weaponStats = weaponInfo.Value;
            string weaponName = LocalizationService.GetLocaleName(weaponId + " ShortName");

            // Skip weapons with unknown names
            if (weaponName == "Unknown")
            {
                Utils.Logger.LogDebugWarning($"[StatTrack] Not exists locale {weaponId + " ShortName"}");
                continue;
            }

            Utils.Logger.LogDebugWarning($"[StatTrack] Add {weaponId + " ShortName"}");

            result[playerId][weaponName] = new WeaponInfo
            {
                stats = weaponStats,
                originalId = weaponId
            };
        }

        if (result[playerId].Count == 0)
        {
            Utils.Logger.LogWarning("[StatTrack] ListWeapons is empty");

            return null;
        }

        return result;
    }
}
