// Skill presets, allergens and letters are adapted from Seasonal Character
// (c) 2026 homelessginger, MIT License. See THIRD_PARTY_NOTICES.md.

using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Eft.Seasons;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Utils;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Puts modifiers on a seasonal character and gives what each of them grants once.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SeasonalModifiers(SeasonTable season, TemplateTable templates, MailSendService mailService,
    TimeUtil time)
{
    private const string MigratedKey = "sptlbSeasonalModifiers";
    private const string SkillKey = "sptlbSeasonalSkills:";
    private const string MailKey = "sptlbSeasonalMail:";
    private const long DefaultMailPeriod = 7 * 24 * 3600;
    private const long Month = 30 * 24 * 3600;

    // SPT has no values for these effects, so choosing them would do nothing.
    private static readonly HashSet<string> EffectsWithoutData = ["lucky", "unlucky"];

    private readonly SeasonalMail _mail = SeasonalMail.Load();

    private IEnumerable<SeasonalPerk> All => season.Perks.Common.Concat(season.Perks.Personal);

    // Armor Shortage and Black Division have no effects in the SPT data.
    private IEnumerable<SeasonalPerk> SupportedCommon =>
        season.Perks.Common.Where(perk => perk.Effects is { Count: > 0 });

    internal bool IsKnown(string id) => All.Any(perk => IsSame(perk.Id, id));

    internal bool IsSelectable(string id) => All.Any(perk => IsSame(perk.Id, id) && !LacksData(perk));

    /// <summary>
    /// Modifiers without data stay in the list only for a character that already has them.
    /// </summary>
    internal SeasonalPerksResponse Available(IReadOnlyCollection<string> owned) => new()
    {
        Common = season.Perks.Common,
        Personal = season.Perks.Personal
            .Where(perk => !LacksData(perk) || owned.Any(id => IsSame(perk.Id, id))).ToList()
    };

    internal static bool IsMigrated(SptProfile profile) =>
        profile.SptData?.ExtensionData?.ContainsKey(MigratedKey) == true;

    /// <summary>
    /// Safe to repeat: skills, allergens and letters that were already given are left as they are.
    /// </summary>
    internal bool Apply(MongoId sessionId, SptProfile profile, IEnumerable<string> selected)
    {
        if (profile.CharacterData?.PmcData is not { Info: not null } pmc
            || profile.SptData?.ExtensionData is not { } notes)
        {
            return false;
        }

        var current = pmc.SeasonalPerks ?? [];
        var chosen = selected.Where(IsKnown).Select(id => new MongoId(id)).ToList();
        if (chosen.Count == 0)
        {
            // An empty selection never erases what the character already has.
            chosen = current.ToList();
        }

        var target = chosen.Concat(SupportedCommon.Select(perk => perk.Id)).Distinct().ToList();
        bool changed = !target.ToHashSet().SetEquals(current);
        if (changed)
        {
            pmc.SeasonalPerks = target;
        }

        foreach (var perk in All.Where(perk => target.Contains(perk.Id)).ToList())
        {
            changed |= GiveSkills(pmc, notes, perk);
            changed |= ChooseAllergens(pmc, perk);
        }

        changed |= SendDueMail(sessionId, profile);
        return notes.TryAdd(MigratedKey, true) || changed;
    }

    internal IEnumerable<SeasonalPerkEffect> Effects(PmcData? pmc, string effectId, string? skill = null)
    {
        if (pmc?.Id is not { } id || pmc.SeasonalPerks is not { Count: > 0 } mine
            || !SeasonalStartup.Saves.IsSeasonal(id))
        {
            return [];
        }

        return All.Where(perk => mine.Contains(perk.Id))
            .SelectMany(perk => perk.Effects)
            .Where(effect => effect.EffectId == effectId
                && (skill == null || effect.SkillIds?.Contains(skill) == true));
    }

    internal double Multiplier(PmcData? pmc, string effectId, string? skill = null) =>
        Effects(pmc, effectId, skill).Aggregate(1.0, (total, effect) => total * (effect.Multiplicator ?? 1));

    /// <summary>
    /// Sends the letters that are due. Periods missed while the server was off are not made up for.
    /// </summary>
    internal bool SendDueMail(MongoId sessionId, SptProfile profile)
    {
        if (profile.SptData?.ExtensionData is not { } notes)
        {
            return false;
        }

        bool sent = false;
        foreach (var effect in Effects(profile.CharacterData?.PmcData, "scheduled_mail").ToList())
        {
            string template = effect.MailTemplateId?.ToString() ?? "";
            if (!_mail.Letters.TryGetValue(template, out var letter))
            {
                continue;
            }

            long now = time.GetTimeStamp();
            if (notes.TryGetValue(MailKey + template, out var note) && long.TryParse(note?.ToString(), out long last)
                && (letter.Once || now - last < (effect.PeriodUnixSeconds ?? DefaultMailPeriod)))
            {
                continue;
            }

            mailService.SendSystemMessageToPlayer(sessionId, letter.Text, Attach(letter),
                letter.Once ? 12 * Month : Month);
            notes[MailKey + template] = now;
            sent = true;
        }

        return sent;
    }

    private bool GiveSkills(PmcData pmc, IDictionary<string, object> notes, SeasonalPerk perk)
    {
        var presets = perk.Effects.Where(effect => effect.EffectId == "skill_level_preset").ToList();
        if (presets.Count == 0 || pmc.Skills == null || notes.ContainsKey(SkillKey + perk.Id))
        {
            return false;
        }

        var skills = pmc.Skills.Common?.ToList() ?? [];
        foreach (var effect in presets)
        {
            double progress = (effect.IntValue ?? 0) * 100;
            foreach (string name in effect.SkillIds ?? [])
            {
                if (!Enum.TryParse<SkillTypes>(name, out var id))
                {
                    continue;
                }

                var skill = skills.FirstOrDefault(entry => entry.Id == id);
                if (skill == null)
                {
                    skills.Add(skill = new CommonSkill { Id = id });
                }

                if (skill.Progress < progress)
                {
                    skill.Progress = progress;
                    skill.LastAccess = time.GetTimeStamp();
                }
            }
        }

        pmc.Skills.Common = skills;
        notes[SkillKey + perk.Id] = true;
        return true;
    }

    private bool ChooseAllergens(PmcData pmc, SeasonalPerk perk)
    {
        var effect = perk.Effects.FirstOrDefault(effect => effect.EffectId == "allergy");
        if (effect?.ItemFilter == null)
        {
            return false;
        }

        pmc.SeasonalPerkEffectParameters ??= new SeasonalPerkEffectParameters();
        var allergy = pmc.SeasonalPerkEffectParameters.Allergy ??= [];
        if (allergy.TryGetValue(perk.Id, out var chosen) && chosen.TargetItems is { Count: > 0 })
        {
            return false;
        }

        var items = templates.Items.Values.Where(item => CanBeAllergen(item, effect.ItemFilter))
            .Select(item => item.Id).ToArray();
        Random.Shared.Shuffle(items);
        int count = effect.RandomSlotCount is { } slots and > 0 ? slots : items.Length;
        allergy[perk.Id] = new AllergyPerkEffectParameters { TargetItems = items.Take(count).ToList() };
        return true;
    }

    private bool CanBeAllergen(TemplateItem item, SeasonalPerkItemFilter filter)
    {
        if (item.Type != "Item" || item.Properties?.QuestItem == true || filter.Exclude?.Any(Matches) == true)
        {
            return false;
        }

        // A category also holds items that players never see, so it is limited to what the flea market accepts.
        return filter.Include.Any(rule => rule.Field == "_tpl" && Matches(rule))
            || item.Properties?.CanSellOnRagfair == true && filter.Include.Any(Matches);

        bool Matches(SeasonalPerkFilterEntry rule) => rule.Field switch
        {
            "_tpl" => IsSame(item.Id, rule.Value),
            "ParentId" => IsWithin(item, rule.Value),
            _ => false
        };
    }

    private bool IsWithin(TemplateItem item, string category)
    {
        for (TemplateItem? at = item; at != null; at = templates.Items.GetValueOrDefault(at.Parent))
        {
            if (IsSame(at.Parent, category))
            {
                return true;
            }
        }

        return false;
    }

    private List<Item> Attach(SeasonalLetter letter)
    {
        var items = new List<Item>();
        foreach (var (template, count) in letter.Items)
        {
            int stack = Math.Max(1, templates.Items[new MongoId(template)].Properties?.StackMaxSize ?? 1);
            for (int left = count; left > 0; left -= stack)
            {
                items.Add(new Item
                {
                    Id = new MongoId(),
                    Template = new MongoId(template),
                    Upd = new Upd { StackObjectsCount = Math.Min(left, stack) }
                });
            }
        }

        return items;
    }

    private static bool LacksData(SeasonalPerk perk) =>
        perk.Effects.Any(effect => EffectsWithoutData.Contains(effect.EffectId));

    private static bool IsSame(MongoId id, string text) =>
        string.Equals(id.ToString(), text, StringComparison.OrdinalIgnoreCase);
}
