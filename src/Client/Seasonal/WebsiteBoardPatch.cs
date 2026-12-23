#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using System.Reflection;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using EFT;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SPTLeaderboard.Seasonal;

internal sealed record WebsiteStandings(bool Available, WebsiteStanding[]? Players);
internal sealed record WebsiteStanding(int Place, string Nickname, int Score, string? ProfileId, string? AccountType);

internal sealed class WebsiteBoardPatch : ModulePatch
{
    internal const string PanelName = "SPTLB Standings";
    private const float FallbackRowHeight = 46f;
    private const float RowGap = 2f;
    private static Scrollbar? _hiddenNativeScrollbar;
    private static int? _ownPlace;
    private static readonly List<(TMP_Text Label, string Original, string Replacement)> HeaderLabels = [];

    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(SeasonsLeaderboardTab), nameof(SeasonsLeaderboardTab.Show),
            [typeof(SeasonsHubScreen.SeasonsHubScreenController)]);
    }

    [PatchPostfix]
    private static void Postfix(SeasonsLeaderboardTab __instance,
        SeasonsHubScreen.SeasonsHubScreenController __0)
    {
        foreach (var entry in HeaderLabels)
        {
            if (entry.Label != null && entry.Label.text == entry.Replacement)
            {
                entry.Label.text = entry.Original;
            }
        }

        HeaderLabels.Clear();
        _ownPlace = null;
        if (_hiddenNativeScrollbar != null)
        {
            _hiddenNativeScrollbar.gameObject.SetActive(true);
            _hiddenNativeScrollbar = null;
        }
        var previous = __instance.transform.Find(PanelName);
        if (previous != null)
        {
            previous.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(previous.gameObject);
        }

        string? sessionId = SeasonalSession.GetSessionId(EGameMode.PvpSeason);
        if (!SeasonalSession.IsActive || sessionId == null || __0.Session?.GetPhpSessionId() != sessionId)
        {
            return;
        }

        var panel = NewRect(PanelName, __instance.RectTransform);
        var nativeList = __instance._lightScroll?.RectTransform;
        if (nativeList != null && nativeList.rect.width > 0f && nativeList.rect.height > 0f)
        {
            var parent = __instance.RectTransform;
            var lower = parent.InverseTransformPoint(nativeList.TransformPoint(nativeList.rect.min));
            var upper = parent.InverseTransformPoint(nativeList.TransformPoint(nativeList.rect.max));
            panel.anchorMin = parent.pivot;
            panel.anchorMax = parent.pivot;
            panel.offsetMin = new Vector2(lower.x, lower.y);
            panel.offsetMax = new Vector2(upper.x, upper.y);
        }
        else
        {
            Position(panel, new Vector2(0.35f, 0.04f), new Vector2(0.98f, 0.88f), 0f, 0f);
        }

        panel.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.06f, 1f);
        TMP_FontAsset font = __instance._currRankLabel.font;
        var status = Label(panel, font, "Loading SPTLB standings…", 20f, TextAlignmentOptions.Center);
        Position(status.rectTransform, Vector2.zero, Vector2.one, 0f, 0f);
        bool hasNativeHeader = UseNativeHeader(__instance);
        __instance.StartCoroutine(LoadStandings(__instance, panel, status, font, sessionId, hasNativeHeader, __instance._viewTemplate).WrapToIl2Cpp());
    }

    private static IEnumerator LoadStandings(SeasonsLeaderboardTab tab, RectTransform panel, TextMeshProUGUI status,
        TMP_FontAsset font, string sessionId, bool hasNativeHeader, SeasonsLeaderboardView template)
    {
        var request = WebsiteStandingsLoader.LoadAsync(sessionId, SeasonalSession.Lifetime);
        while (!request.IsCompleted)
        {
            yield return null;
        }

        if (!SeasonalSession.IsActive || panel == null || !panel.gameObject.activeInHierarchy)
        {
            yield break;
        }

        if (request.IsFaulted)
        {
            LeaderboardPlugin.logger.LogWarning($"Could not load SPTLB standings ({request.Exception?.GetBaseException().GetType().Name}).");
        }

        if (!request.IsCompletedSuccessfully || request.Result?.Available != true)
        {
            status.text = "Could not reach SPTLB. Reopen Leagues to retry.";
            yield break;
        }

        var rows = request.Result.Players;
        if (rows == null || rows.Length == 0)
        {
            status.text = "No ranked players in the current SPTLB season.";
            yield break;
        }

        // Nicknames are not unique on the website, so match the profile ID only.
        _ownPlace = rows.FirstOrDefault(row =>
            string.Equals(row.ProfileId, sessionId, StringComparison.OrdinalIgnoreCase))?.Place;
        ShowOwnPlace(tab);

        if (template == null)
        {
            status.text = "The EFT leaderboard row template is unavailable.";
            LeaderboardPlugin.logger.LogWarning("Could not find the EFT leaderboard row template.");
            yield break;
        }

        status.gameObject.SetActive(false);
        float rowHeight = template.RectTransform.rect.height;
        if (rowHeight <= 0f)
        {
            rowHeight = FallbackRowHeight;
        }

        float listTop = 0f;
        if (!hasNativeHeader)
        {
            var header = NewRect("Columns", panel);
            Position(header, new Vector2(0f, 1f), Vector2.one, -rowHeight, 0f);
            AddColumnLabel(header, font, "Rank", 0f, 0.07f);
            AddColumnLabel(header, font, "SPTLB Player", 0.07f, 0.51f);
            AddColumnLabel(header, font, "Score", 0.51f, 0.85f);
            AddColumnLabel(header, font, "Profile", 0.85f, 1f);
            listTop = -rowHeight;
        }

        var viewport = NewRect("Scroll viewport", panel);
        Position(viewport, Vector2.zero, Vector2.one, 0f, listTop);
        viewport.offsetMin = new Vector2(3f, 0f);
        viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();

        float rowStep = rowHeight + RowGap;
        var content = NewRect("Player rows", viewport);
        content.pivot = new Vector2(0.5f, 1f);
        Position(content, new Vector2(0f, 1f), Vector2.one, -(rows.Length * rowStep - RowGap), 0f);

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = rowStep;

        if (tab._scroll != null)
        {
            var nativeBar = tab._scroll;
            var bar = UnityEngine.Object.Instantiate(nativeBar, panel, false);
            bar.onValueChanged = new Scrollbar.ScrollEvent();
            bar.direction = Scrollbar.Direction.BottomToTop;
            var barRect = bar.GetComponent<RectTransform>();
            float width = Mathf.Max(8f, nativeBar.GetComponent<RectTransform>().rect.width);
            Position(barRect, new Vector2(1f, 0f), Vector2.one, 0f, listTop);
            barRect.offsetMin = new Vector2(-width, 0f);
            viewport.offsetMax = new Vector2(-width - 2f, listTop);
            bar.gameObject.SetActive(true);
            scroll.verticalScrollbar = bar;
            _hiddenNativeScrollbar = nativeBar;
            nativeBar.gameObject.SetActive(false);
        }

        for (int i = 0; i < rows.Length; i++)
        {
            var player = rows[i];
            var row = UnityEngine.Object.Instantiate(template, content, false);
            float top = -i * rowStep;
            Position(row.RectTransform, new Vector2(0f, 1f), Vector2.one, top - rowHeight, top);
            var inspect = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<string>>(
                new Action<string>(_ => OpenProfile(player.ProfileId)));

            string nickname = player.Nickname.Replace('<', '‹').Replace('>', '›');
            var category = player.AccountType switch
            {
                "edge_of_darkness" => EMemberCategory.UniqueId,
                "unheard_edition" => EMemberCategory.Unheard,
                _ => EMemberCategory.Default
            };

            row.SetupPlayer(player.Place, nickname, player.Place.ToString(), category, 0,
                player.Score, false, 0, inspect, EGameMode.PvpSeason);
            // Use the prefab's tinted row palette without setting a promotion state.
            if (row._backgrounds != null)
            {
                foreach (var background in row._backgrounds)
                {
                    if (background != null)
                    {
                        background.color = row._rankUpColor;
                    }
                }
            }

            row._placeLabel.color = row._rankUpLabelColor;
            row.SetInspectButtonInteractable(IsPublicProfileId(player.ProfileId));
            row.gameObject.SetActive(true);
        }

        tab._pendingPanel.SetActive(false);
        tab._loadingState.SetActive(false);
        panel.GetComponent<Image>().color = Color.clear;
        scroll.verticalNormalizedPosition = 1f;
        LeaderboardPlugin.logger.LogInfo($"Displayed {rows.Length} SPTLB standings rows using the EFT row template.");
    }

    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var gameObject = new GameObject(name, Il2CppType.Of<RectTransform>());
        var rect = gameObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Position(RectTransform rect, Vector2 min, Vector2 max, float bottom, float top)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = new Vector2(0f, bottom);
        rect.offsetMax = new Vector2(0f, top);
    }

    private static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, string text, float size,
        TextAlignmentOptions alignment)
    {
        var label = NewRect("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.alignment = alignment;
        label.richText = false;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    private static bool UseNativeHeader(SeasonsLeaderboardTab tab)
    {
        var labels = tab.GetComponentsInChildren<TMP_Text>(true);
        var rank = FindLabel(labels, "#", "#");
        var player = FindLabel(labels, "PlayerColumn", "PLAYER");
        var score = FindLabel(labels, "ExpColumn", "WEEKLY EXP");
        var profile = FindLabel(labels, "ProfileColumn", "PROFILE");
        if (rank == null || player == null || score == null || profile == null)
        {
            LeaderboardPlugin.logger.LogWarning("Could not find the EFT leaderboard header. Using the SPTLB header.");
            return false;
        }

        ReplaceLabel(rank, "RANK");
        ReplaceLabel(player, "SPTLB PLAYER");
        ReplaceLabel(score, "SCORE");
        ReplaceLabel(profile, "PROFILE");

        LeaderboardPlugin.logger.LogInfo("Using the EFT leaderboard header for SPTLB standings.");
        return true;
    }

    private static TMP_Text? FindLabel(IEnumerable<TMP_Text> labels, string key, string english)
    {
        string localized = key == "#" ? key : $"Seasons/Ranks/Leaderboard/{key}".Localized(string.Empty);
        return labels.FirstOrDefault(label => label != null
            && (string.Equals(label.text?.Trim(), localized, StringComparison.OrdinalIgnoreCase)
                || string.Equals(label.text?.Trim(), english, StringComparison.OrdinalIgnoreCase)));
    }

    internal static void ShowOwnPlace(SeasonsLeaderboardTab tab)
    {
        if (_ownPlace is int place && tab._placeLabel != null)
        {
            ReplaceLabel(tab._placeLabel, place.ToString());
        }
    }

    private static void ReplaceLabel(TMP_Text label, string text)
    {
        HeaderLabels.Add((label, label.text, text));
        label.text = text;
        label.ForceMeshUpdate(true, false);
    }

    private static void AddColumnLabel(RectTransform header, TMP_FontAsset font, string text, float left, float right)
    {
        var label = Label(header, font, text, 19f, TextAlignmentOptions.Center);
        Position(label.rectTransform, new Vector2(left, 0f), new Vector2(right, 1f), 0f, 0f);
    }

    private static bool IsPublicProfileId(string? id)
    {
        return id is { Length: 24 } && id.All(Uri.IsHexDigit);
    }

    private static void OpenProfile(string? id)
    {
        if (IsPublicProfileId(id))
        {
            Application.OpenURL(Configuration.Settings.Instance.PhpEndpoint.Value.TrimEnd('/') + "/#id=" + id);
        }
    }
}

internal sealed class WebsiteBoardPendingPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.DeclaredMethod(typeof(SeasonsLeaderboardTab), nameof(SeasonsLeaderboardTab.ShowPendingState));
    }

    [PatchPostfix]
    private static void Postfix(SeasonsLeaderboardTab __instance)
    {
        var standings = __instance.transform.Find(WebsiteBoardPatch.PanelName);
        if (SeasonalSession.IsActive && standings != null && standings.gameObject.activeInHierarchy
            && standings.Find("Scroll viewport") != null)
        {
            __instance._pendingPanel.SetActive(false);
            // EFT resets the label if its own request finishes after the website one.
            WebsiteBoardPatch.ShowOwnPlace(__instance);
        }
    }
}
