#nullable enable
using System;
using System.IO;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.UI;
using HarmonyLib;
using SPTLeaderboard.Data;
using SPTLeaderboard.Services;
using SPTushonka.Reflection.Patching;

namespace SPTLeaderboard.Seasonal;

/// <summary>
/// Tells the player on the character selection screen which character works with SPTLB
/// and why the seasonal one may be locked.
/// </summary>
internal sealed class SelectionNoticePatch : ModulePatch
{
    private const int MaxLaunches = 5;

    private static bool _shownInThisLaunch;
    private static CharacterSelectionScreen? _waitingScreen;

    // The game inlines CharacterSelectionScreen.Redraw, so a patch on it would never run.
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(CharacterSelectionScreen), nameof(CharacterSelectionScreen.ShowSlot));
    }

    [PatchPostfix]
    private static void Postfix(CharacterSelectionScreen __instance, CharacterSelectionSlotViewBase __0,
        EGameMode __1, CharacterSelectionProfileData? __2, CharacterSelectionScreen.CharacterSelectionScreenController __3)
    {
        if (__1 != EGameMode.PvpSeason)
        {
            return;
        }

        try
        {
            SeasonalModCheck.Track(__instance, __3);
            if (!_shownInThisLaunch)
            {
                _waitingScreen = __instance;
            }

            SetLockedTooltip(__0, NeedsPveCharacter(__2, __3));
        }
        catch (Exception error)
        {
            LeaderboardPlugin.logger.LogWarning($"Could not show the character selection notice: {error}");
        }
    }

    /// <summary>
    /// Shows the notice once the game can display notifications, if the screen is still open.
    /// </summary>
    internal static void Update()
    {
        if (_waitingScreen is null)
        {
            return;
        }

        if (_waitingScreen == null || !_waitingScreen.isActiveAndEnabled)
        {
            _waitingScreen = null;
            return;
        }

        if (!Singleton<NotificationManager>.Instantiated)
        {
            return;
        }

        _waitingScreen = null;
        _shownInThisLaunch = true;
        if (CountLaunch())
        {
            LocalizationService.NotificationWarning(
                LocalizationService.Instance.GetLocaleText(LocalizationData.SelectSeasonal));
            LeaderboardPlugin.logger.LogInfo("Showed the character selection notice.");
        }
    }

    private static bool NeedsPveCharacter(CharacterSelectionProfileData? season,
        CharacterSelectionScreen.CharacterSelectionScreenController controller)
    {
        return season?.Status == ECharacterSelectionProfileStatus.Locked
            && controller.Data != null
            && controller.Data.TryGetValue(EGameMode.Pve, out var pve)
            && pve?.Status == ECharacterSelectionProfileStatus.Empty;
    }

    private static void SetLockedTooltip(CharacterSelectionSlotViewBase slot, bool locked)
    {
        var area = slot.gameObject.GetComponent<HoverTooltipArea>();
        if (!locked)
        {
            if (area != null)
            {
                area.enabled = false;
            }

            return;
        }

        string text = LocalizationService.Instance.GetLocaleText(LocalizationData.SeasonalNeedsPve);
        // The button has its own tooltip, which would otherwise replace this one.
        slot._actionButton?.SetTooltips(text, text);

        var tooltip = ItemUiContext.Instance?.Tooltip;
        if (tooltip == null)
        {
            LeaderboardPlugin.logger.LogWarning("The tooltip is not ready, so only the seasonal button explains the lock.");
            return;
        }

        if (area == null)
        {
            area = slot.gameObject.AddComponent<HoverTooltipArea>();
        }

        area.Init(tooltip, text, true);
        area.enabled = true;
    }

    private static bool CountLaunch()
    {
        string path = Path.Combine(Path.GetDirectoryName(GlobalData.PathToken)!, "selection-notice.count");
        try
        {
            int shown = File.Exists(path) && int.TryParse(File.ReadAllText(path), out int saved) ? saved : 0;
            if (shown >= MaxLaunches)
            {
                return false;
            }

            File.WriteAllText(path, (shown + 1).ToString());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            LeaderboardPlugin.logger.LogWarning($"Could not count the character selection notice ({error.GetType().Name}).");
        }

        return true;
    }
}
