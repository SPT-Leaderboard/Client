// Adapted from Seasonal Character (c) 2026 homelessginger, MIT License. See THIRD_PARTY_NOTICES.md.

using HarmonyLib;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Servers;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Skill points given by the server. Points earned in a raid are already adjusted by the game.
/// </summary>
[HarmonyPatch(typeof(ProfileHelper), nameof(ProfileHelper.AddSkillPointsToPlayer),
    typeof(PmcData), typeof(SkillTypes), typeof(double), typeof(bool), typeof(bool))]
internal static class SeasonalSkillPatch
{
    [ThreadStatic]
    private static int _depth;

    private static bool Prefix(PmcData pmcProfile, SkillTypes skill, ref double pointsToAddToSkill, out double __state)
    {
        _depth++;
        __state = Find(pmcProfile, skill)?.Progress ?? 0;
        var modifiers = SeasonalStartup.Modifiers;
        string name = skill.ToString();
        if (modifiers.Effects(pmcProfile, "skill_not_growing", name).Any())
        {
            return false;
        }

        // Linked skills get a share of an amount that was already multiplied.
        if (_depth == 1)
        {
            pointsToAddToSkill *= modifiers.Multiplier(pmcProfile, "skill_experience_multiplicator", name);
        }

        return true;
    }

    private static void Postfix(PmcData pmcProfile, SkillTypes skill, double __state)
    {
        int? cap = SeasonalStartup.Modifiers.Effects(pmcProfile, "skill_max_level_cap", skill.ToString())
            .Min(effect => effect.IntValue);
        if (cap is { } level && Find(pmcProfile, skill) is { } current)
        {
            // A skill that was already above the cap keeps its level.
            current.Progress = Math.Min(current.Progress, Math.Max(level * 100, __state));
        }
    }

    private static void Finalizer() => _depth--;

    private static CommonSkill? Find(PmcData pmc, SkillTypes skill) =>
        pmc.Skills?.Common?.FirstOrDefault(entry => entry.Id == skill);
}

[HarmonyPatch(typeof(HideoutHelper), nameof(HideoutHelper.GetAdjustedCraftTimeWithSkills))]
internal static class SeasonalCraftTimePatch
{
    private static void Postfix(PmcData pmcData, ref int? __result)
    {
        if (__result is { } seconds)
        {
            __result = (int)Math.Round(seconds
                * SeasonalStartup.Modifiers.Multiplier(pmcData, "craft_time_multiplicator"));
        }
    }
}

/// <summary>
/// Quest experience. Raid experience is multiplied by the game.
/// </summary>
[HarmonyPatch(typeof(ProfileHelper), nameof(ProfileHelper.AddExperienceToPmc))]
internal static class SeasonalQuestExperiencePatch
{
    private static void Prefix(ProfileHelper __instance, MongoId sessionId, ref int experienceToAdd)
    {
        experienceToAdd = (int)Math.Round(experienceToAdd
            * SeasonalExperience.Multiplier(__instance.GetPmcProfile(sessionId)));
    }
}

[HarmonyPatch(typeof(HealthController), nameof(HealthController.OffRaidHeal))]
internal static class SeasonalHealExperiencePatch
{
    private static void Prefix(PmcData pmcData, out int __state) => __state = pmcData.Info?.Experience ?? 0;

    private static void Postfix(PmcData pmcData, int __state) => SeasonalExperience.AddBonus(pmcData, __state);
}

[HarmonyPatch(typeof(HealthController), nameof(HealthController.OffRaidEat))]
internal static class SeasonalFoodExperiencePatch
{
    private static void Prefix(PmcData pmcData, out int __state) => __state = pmcData.Info?.Experience ?? 0;

    private static void Postfix(PmcData pmcData, int __state) => SeasonalExperience.AddBonus(pmcData, __state);
}

[HarmonyPatch(typeof(InventoryController), "FlagItemsAsInspectedAndRewardXp")]
internal static class SeasonalExamineExperiencePatch
{
    private static void Prefix(SptProfile fullProfile, out int __state) =>
        __state = fullProfile.CharacterData?.PmcData?.Info?.Experience ?? 0;

    private static void Postfix(SptProfile fullProfile, int __state) =>
        SeasonalExperience.AddBonus(fullProfile.CharacterData?.PmcData, __state);
}

internal static class SeasonalExperience
{
    internal static double Multiplier(PmcData? pmc) =>
        SeasonalStartup.Modifiers.Multiplier(pmc, "pmc_experience_multiplicator");

    /// <summary>
    /// For places where SPT adds experience directly to the profile.
    /// </summary>
    internal static void AddBonus(PmcData? pmc, int before)
    {
        if (pmc?.Info?.Experience is { } after && after > before)
        {
            pmc.Info.Experience = before + (int)Math.Round((after - before) * Multiplier(pmc));
        }
    }
}

/// <summary>
/// The game reads the found in raid requirement from this list.
/// </summary>
[HarmonyPatch(typeof(DataCallbacks), nameof(DataCallbacks.GetHideoutAreas))]
internal static class SeasonalHideoutPatch
{
    private static void Postfix(MongoId sessionID, ref ValueTask<StreamedJsonBody> __result)
    {
        if (SeasonalStartup.Hideout.AreasFor(sessionID) is { } areas)
        {
            __result = new ValueTask<StreamedJsonBody>(areas);
        }
    }
}

[HarmonyPatch(typeof(GameCallbacks), nameof(GameCallbacks.GetSeasonalPerks))]
internal static class SeasonalPerkListPatch
{
    private static void Postfix(MongoId sessionID, ref ValueTask<string> __result) =>
        __result = ValueTask.FromResult(SeasonalStartup.Saves.PerkListBody(sessionID));
}
