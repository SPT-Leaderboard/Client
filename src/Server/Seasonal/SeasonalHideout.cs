// Adapted from Seasonal Character (c) 2026 homelessginger, MIT License. See THIRD_PARTY_NOTICES.md.

using System.Text.RegularExpressions;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Spt.Servers;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed partial class SeasonalHideout(SeasonalModifiers modifiers, SaveServer saves, HideoutTable hideout,
    JsonUtil json, HttpResponseUtil response)
{
    // A copy, because other characters still need the original.
    private readonly Lazy<List<HideoutArea>?> _areas = new(() => json.Deserialize<List<HideoutArea>>(
        FoundInRaid().Replace(json.Serialize(hideout.Areas) ?? "[]", "$1false")));

    internal StreamedJsonBody? AreasFor(MongoId sessionId)
    {
        return saves.ProfileExists(sessionId)
            && modifiers.Effects(saves.GetProfile(sessionId).CharacterData?.PmcData, "hideout_fir")
                .Any(effect => effect.Mode == "not_require")
            && _areas.Value is { Count: > 0 } areas
            ? response.GetStreamedBody(areas)
            : null;
    }

    [GeneratedRegex("(\"isSpawnedInSession\"\\s*:\\s*)true")]
    private static partial Regex FoundInRaid();
}
