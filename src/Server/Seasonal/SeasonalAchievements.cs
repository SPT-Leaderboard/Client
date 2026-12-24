using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;

namespace SPTLeaderboard.Server.Seasonal;

/// <summary>
/// Grants the seasonal achievements that have only a server side condition.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SeasonalAchievements(SeasonTable season, TemplateTable templates, TimeUtil time)
{
    private const string Hemophilia = "69c3cd003ffdba4e68086bd7";
    private const string Osteoporosis = "69c3cddcfb79911cf20022d6";
    private const string Polydipsia = "69c3d2acfe3c5632e4045fe8";
    private const string Allergic = "69c3d6a9af28f094100fe128";
    private const string ThirdLeg = "69ce62886e199f4bbe0ab19b";
    private const string KappaProtocol = "69ce64fe6e199f4bbe0ab1a1";
    private const string StreetTax = "69c40cb782362c4aff041510";
    private const string BrokenSecureContainer = "69c3da13eaf97663fb0bb36d";
    private const string NoFleaMarket = "69c3da8fc0e4deb02605f3c9";
    private const string Underdog = "6a578b8c5372fb646802e5fa";

    private const string Kappa = "5c093ca986f7740a1867ab12";
    private const string Roubles = "5449016a4bdc2d6f028b456f";
    private const string Dollars = "5696686a4bdc2da3298b456a";
    private const string Euros = "569668774bdc2da2298b4568";
    private const string Collector = "5c51aac186f77432ea65c552";

    // Marathon Runner, Youth, Hercules, Thrombophilia, Hypodipsia, Polyphagia, Sturdy Bones, Prodigy
    private static readonly string[] SurvivalistPerks =
    [
        "69c3e8d8af28f094100fe130", "69c40c0f5e9ce5a8970f6be9", "69c410831f8903ce7a06984f",
        "69c4116a383fc5c9ad03f3d1", "69c411d8883efd5e3b09ccab", "69c412519b5263783d0fe520",
        "69c41632d7a7b2ca660e0c59", "6a578102e7737aa469066518"
    ];

    private static readonly string[] SurvivalistQuests =
    [
        "5d25aed386f77442734d25d2", "5d25b6be86f77444001e1b89", "5d25bfd086f77442734d3007",
        "5d25c81b86f77443e625dd71", "5d25cf2686f77443e75488d4", "5d25d2c186f77443e35162e5",
        "5d25e29d86f7740a22516326", "5d25e2a986f77409dd5cdf2a", "5eaaaa7c93afa0558f3b5a1c"
    ];

    internal bool Grant(SptProfile profile)
    {
        if (profile.CharacterData?.PmcData is not { Info: not null } pmc)
        {
            return false;
        }

        bool granted = false;
        foreach (var id in Earned(pmc).Select(id => new MongoId(id)).ToList())
        {
            if (templates.Achievements.Any(achievement => achievement.Id == id))
            {
                granted |= (pmc.Achievements ??= []).TryAdd(id, time.GetTimeStamp());
            }
        }

        return granted;
    }

    private IEnumerable<string> Earned(PmcData pmc)
    {
        var perks = (pmc.SeasonalPerks ?? []).Select(id => id.ToString()).ToHashSet();
        var personal = season.Perks.Personal.Where(perk => perks.Contains(perk.Id.ToString())).ToList();
        var items = pmc.Inventory?.Items ?? [];
        var owned = items.Select(item => item.Template.ToString()).ToHashSet();
        var done = (pmc.Quests ?? []).Where(quest => quest.Status == QuestStatusEnum.Success)
            .Select(quest => quest.QId.ToString()).ToHashSet();

        double Money(string template) => items.Where(item => item.Template.ToString() == template)
            .Sum(item => item.Upd?.StackObjectsCount ?? 1);

        if (pmc.Info!.Level >= 30)
        {
            // Believer
            yield return "6a59f64965aa8755e000b95c";

            // Don't Need Any Help. A positive modifier costs points.
            if (personal.All(perk => perk.Points >= 0)) yield return "6a59f63cacaee8fa5d013981";

            // I Had a Plan
            if (personal.Count(perk => perk.Points > 0 && perk.Id.ToString() != Underdog) >= 10)
                yield return "6a5df324129316dcbe0da3da";

            // Genetic Lottery
            if (perks.IsSupersetOf([Hemophilia, Osteoporosis, Polydipsia, Allergic, ThirdLeg]))
                yield return "6a5df752accb14ca770ccb07";
        }

        // One Is Good, Two Is Better
        if (perks.Contains(KappaProtocol) && done.Contains(Collector)) yield return "6a5df6b0c901d2199d017048";

        // We Have Hardcore at Home
        if (perks.IsSupersetOf([BrokenSecureContainer, NoFleaMarket]) && owned.Contains(Kappa))
            yield return "6a5dfd7b5c12f0b8a80c453c";

        // You Call That a Challenge?
        if (SurvivalistPerks.Count(perks.Contains) >= 5 && SurvivalistQuests.All(done.Contains))
            yield return "6a5dfd8653ab08ce0d093aa6";

        // Entrepreneur Born in Heaven
        if (perks.Contains(StreetTax) && Money(Roubles) >= 500_000_000
            && Money(Euros) >= 1_000_000 && Money(Dollars) >= 1_000_000)
            yield return "6a5dfed95c12f0b8a80c4545";

        // Top Secret. The classified documents are not part of the pass list.
        var documents = season.BattlePass.BattlePasses?.FirstOrDefault()?.Documents;
        if (documents is { Count: > 0 } && documents.All(document => owned.Contains(document.ItemId.ToString())))
            yield return "6a5e2d53e88fae7c180232f8";
    }
}
