using System.Collections.Concurrent;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SeasonalPerkEffectParameters = SPTarkov.Server.Core.Models.Eft.Common.Tables.SeasonalPerkEffectParameters;
using AllergyPerkEffectParameters = SPTarkov.Server.Core.Models.Eft.Common.Tables.AllergyPerkEffectParameters;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class SeasonalSaves(SaveServer saveServer, HashUtil hashUtil, HttpResponseUtil response)
{
    private static readonly string Folder = Path.Combine("user", "seasonal-characters");
    private readonly SemaphoreSlim _linkLock = new(1);
    private readonly ConcurrentDictionary<MongoId, SeasonalLink> _byOwner = new();
    private readonly ConcurrentDictionary<MongoId, SeasonalLink> _bySeasonal = new();
    private readonly ConcurrentDictionary<MongoId, string[]> _pendingPerks = new();
    private readonly HashSet<string> _validPerks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AllergyDefinition> _allergyPerks = new(StringComparer.Ordinal);

    internal bool Enabled { get; set; }

    internal void Load()
    {
        Directory.CreateDirectory(Folder);
        foreach (string path in Directory.EnumerateFiles(Folder, "*.json"))
        {
            var link = JsonSerializer.Deserialize<SeasonalLink>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Empty seasonal profile link.");
            var owner = new MongoId(link.Owner);
            var seasonal = new MongoId(link.Seasonal);
            if (owner.IsEmpty || seasonal.IsEmpty || owner == seasonal
                || !_byOwner.TryAdd(owner, link) || !_bySeasonal.TryAdd(seasonal, link))
            {
                throw new InvalidDataException("Invalid or duplicate seasonal profile link.");
            }
        }

        if (_byOwner.Keys.Any(_bySeasonal.ContainsKey))
        {
            throw new InvalidDataException("A seasonal save cannot own another seasonal save.");
        }

        using var catalog = JsonDocument.Parse(File.ReadAllText("SPT_Data/database/season/perks.json"));
        foreach (string group in new[] { "common", "personal" })
        {
            foreach (var perk in catalog.RootElement.GetProperty(group).EnumerateArray())
            {
                string? id = perk.GetProperty("id").GetString();
                if (id != null)
                {
                    _validPerks.Add(id);
                    ReadAllergyDefinition(id, perk);
                }
            }
        }
    }

    private void ReadAllergyDefinition(string id, JsonElement perk)
    {
        if (!perk.TryGetProperty("effects", out var effects) || effects.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var effect in effects.EnumerateArray())
        {
            if (effect.ValueKind != JsonValueKind.Object
                || !effect.TryGetProperty("effectId", out var effectId)
                || effectId.GetString() != "allergy")
            {
                continue;
            }

            int slots = effect.TryGetProperty("randomSlotCount", out var slotElement)
                && slotElement.TryGetInt32(out int value) ? value : 0;
            var items = new List<string>();
            if (effect.TryGetProperty("itemFilter", out var filter)
                && filter.TryGetProperty("include", out var include) && include.ValueKind == JsonValueKind.Array)
            {
                foreach (var rule in include.EnumerateArray())
                {
                    if (rule.ValueKind == JsonValueKind.Object
                        && rule.TryGetProperty("field", out var field) && field.GetString() == "_tpl"
                        && rule.TryGetProperty("value", out var itemValue)
                        && itemValue.GetString() is { Length: 24 } tpl)
                    {
                        items.Add(tpl);
                    }
                }
            }

            _allergyPerks[id] = new AllergyDefinition(slots, items.Distinct(StringComparer.Ordinal).ToArray());
        }
    }

    internal SeasonalLink? ForSession(MongoId id)
    {
        return _byOwner.GetValueOrDefault(id) ?? _bySeasonal.GetValueOrDefault(id);
    }

    internal bool IsSeasonal(MongoId id)
    {
        return _bySeasonal.ContainsKey(id);
    }

    internal bool HasProfile(MongoId id)
    {
        return !id.IsEmpty && saveServer.ProfileExists(id);
    }

    internal bool IsWiped(MongoId id)
    {
        return saveServer.GetProfile(id).ProfileInfo?.IsWiped == true;
    }

    internal string OwnerNickname(MongoId seasonalId)
    {
        if (!_bySeasonal.TryGetValue(seasonalId, out var link)) return string.Empty;
        var owner = new MongoId(link.Owner);
        if (!HasProfile(owner) || IsWiped(owner)) return string.Empty;
        return saveServer.GetProfile(owner).CharacterData?.PmcData?.Info?.Nickname?.Trim() ?? string.Empty;
    }

    internal string ReservedNicknameBody(MongoId id) => response.GetBody(OwnerNickname(id));

    internal bool CanReuseOwnerNickname(MongoId id, string? nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname) || !_bySeasonal.TryGetValue(id, out var link)
            || !HasProfile(id) || !IsWiped(id)
            || !string.Equals(OwnerNickname(id), nickname, StringComparison.OrdinalIgnoreCase))
            return false;

        var owner = new MongoId(link.Owner);
        return !saveServer.GetProfiles().Values.Any(profile =>
            profile.ProfileInfo?.ProfileId != owner && profile.ProfileInfo?.ProfileId != id
            && string.Equals(profile.CharacterData?.PmcData?.Info?.LowerNickname, nickname,
                StringComparison.OrdinalIgnoreCase));
    }

    internal async Task InitializeSyncedEconomyAsync(MongoId seasonalId)
    {
        await _linkLock.WaitAsync();
        try
        {
            if (!IsSeasonal(seasonalId) || !HasProfile(seasonalId) || IsWiped(seasonalId))
                return;

            var profile = saveServer.GetProfile(seasonalId);
            var pmc = profile.CharacterData?.PmcData;
            const string marker = "seasonalCharactersTarcoinsInitialized";
            var extensionData = profile.ExtensionData;
            if (pmc == null || extensionData == null || extensionData.ContainsKey(marker))
                return;

            var balance = pmc.TarCoinBalance;
            pmc.TarCoinBalance = 0;
            extensionData[marker] = true;
            try
            {
                await saveServer.SaveProfileAsync(seasonalId);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                pmc.TarCoinBalance = balance;
                extensionData.Remove(marker);
                SeasonalStartup.Logger.Warning($"Could not save the initial Seasonal TarCoin balance ({error.GetType().Name}).");
            }
        }
        finally
        {
            _linkLock.Release();
        }
    }

    internal async Task<SeasonalLink?> GetOrCreateAsync(MongoId session, CancellationToken cancellationToken)
    {
        if (!Enabled || !HasProfile(session))
        {
            return null;
        }

        await _linkLock.WaitAsync(cancellationToken);
        try
        {
            var link = ForSession(session);
            if (link == null)
            {
                if (IsWiped(session))
                {
                    return null;
                }

                link = new SeasonalLink(session, new MongoId(), []);
                WriteLink(link);
                _byOwner[session] = link;
                _bySeasonal[new MongoId(link.Seasonal)] = link;
            }

            var seasonalId = new MongoId(link.Seasonal);
            if (!HasProfile(seasonalId))
            {
                var original = saveServer.GetProfile(new MongoId(link.Owner)).ProfileInfo;
                saveServer.CreateProfile(new Info
                {
                    ProfileId = seasonalId,
                    ScavengerId = new MongoId(),
                    Aid = hashUtil.GenerateAccountId(),
                    Username = "Seasonal_" + link.Seasonal,
                    Edition = original?.Edition ?? throw new InvalidDataException("The PvE save has no edition."),
                    IsWiped = true
                });
            }

            if (IsWiped(seasonalId))
            {
                await saveServer.SaveProfileAsync(seasonalId);
            }

            return link;
        }
        finally
        {
            _linkLock.Release();
        }
    }

    internal bool PrepareCreation(MongoId id, string[]? ids)
    {
        if (!Enabled || !IsSeasonal(id) || !HasProfile(id) || !IsWiped(id)
            || ids == null || ids.Length > _validPerks.Count || ids.Any(id => !_validPerks.Contains(id)))
        {
            return false;
        }

        _pendingPerks[id] = ids.Distinct(StringComparer.Ordinal).ToArray();
        return true;
    }

    internal bool TakePreparedPerks(MongoId id, out string[]? ids)
    {
        return _pendingPerks.TryRemove(id, out ids);
    }

    internal void SavePerks(MongoId id, string[] ids)
    {
        var link = _bySeasonal[id] with { Perks = ids };
        WriteLink(link);
        _bySeasonal[id] = link;
        _byOwner[new MongoId(link.Owner)] = link;
    }

    internal async Task ApplyPerksAsync(MongoId seasonalId, string[] ids)
    {
        if (!IsSeasonal(seasonalId) || !HasProfile(seasonalId) || IsWiped(seasonalId))
        {
            return;
        }

        var selected = ids.Distinct(StringComparer.Ordinal).Where(_validPerks.Contains).ToArray();
        var profile = saveServer.GetProfile(seasonalId);
        var pmc = profile.CharacterData?.PmcData;
        if (pmc == null)
        {
            return;
        }

        var current = pmc.SeasonalPerks?.Select(perk => perk.ToString()).ToArray() ?? [];
        bool same = current.Length == selected.Length
            && current.OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .SequenceEqual(selected.OrderBy(id => id, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
        bool needsAllergy = selected.Any(_allergyPerks.ContainsKey)
            && pmc.SeasonalPerkEffectParameters?.Allergy is not { Count: > 0 };
        if (same && !needsAllergy)
        {
            return;
        }

        var allergy = new Dictionary<MongoId, AllergyPerkEffectParameters>();
        foreach (string id in selected)
        {
            if (!_allergyPerks.TryGetValue(id, out var definition) || definition.Items.Length == 0)
            {
                continue;
            }

            var shuffled = definition.Items.OrderBy(_ => Random.Shared.Next()).ToArray();
            int count = definition.RandomSlotCount > 0
                ? Math.Min(definition.RandomSlotCount, shuffled.Length) : shuffled.Length;
            allergy[new MongoId(id)] = new AllergyPerkEffectParameters
            {
                TargetItems = shuffled.Take(count).Select(item => new MongoId(item)).ToList()
            };
        }

        pmc.SeasonalPerks = selected.Select(id => new MongoId(id)).ToList();
        pmc.SeasonalPerkEffectParameters = allergy.Count > 0
            ? new SeasonalPerkEffectParameters { Allergy = allergy }
            : new SeasonalPerkEffectParameters();
        try
        {
            await saveServer.SaveProfileAsync(seasonalId);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SeasonalStartup.Logger.Warning($"Could not save seasonal perks to the profile ({error.GetType().Name}).");
        }
    }

    private static void WriteLink(SeasonalLink link)
    {
        string path = Path.Combine(Folder, link.Owner + ".json");
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(link));
        File.Move(temporary, path, overwrite: true);
    }
}

internal sealed record SeasonalLink(string Owner, string Seasonal, string[] Perks);
internal sealed record AllergyDefinition(int RandomSlotCount, string[] Items);
