using System.Collections.Concurrent;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace SPTLeaderboard.Server.Seasonal;

[Injectable(InjectionType.Singleton)]
public sealed class SeasonalSaves(SaveServer saveServer, HashUtil hashUtil, HttpResponseUtil response,
    SeasonalModifiers modifiers, SeasonalAchievements achievements)
{
    private static readonly string Folder = Path.Combine("user", "seasonal-characters");
    private const string UsernamePrefix = "Seasonal_";
    private readonly SemaphoreSlim _linkLock = new(1);
    private readonly ConcurrentDictionary<MongoId, SeasonalLink> _byOwner = new();
    private readonly ConcurrentDictionary<MongoId, SeasonalLink> _bySeasonal = new();
    private readonly ConcurrentDictionary<MongoId, string[]> _pendingPerks = new();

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
    }

    internal SeasonalLink? ForSession(MongoId id)
    {
        return _byOwner.GetValueOrDefault(id) ?? _bySeasonal.GetValueOrDefault(id);
    }

    internal bool IsSeasonal(MongoId id)
    {
        return _bySeasonal.ContainsKey(id);
    }

    /// <summary>
    /// A seasonal save whose link file was deleted. Its owner is unknown, so it only stays hidden.
    /// </summary>
    internal bool IsOrphaned(MongoId id)
    {
        return !IsSeasonal(id) && HasProfile(id)
            && saveServer.GetProfile(id).ProfileInfo?.Username == UsernamePrefix + id;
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
            profile.ProfileInfo?.ProfileId is { } other && other != owner && other != id && !IsOrphaned(other)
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
                    Username = UsernamePrefix + link.Seasonal,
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
            || ids == null || !ids.All(modifiers.IsSelectable))
        {
            return false;
        }

        var selected = ids.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        try
        {
            // On disk before the character exists, so a crash during creation does not lose the selection.
            UpdateLink(_bySeasonal[id] with { Prepared = selected });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SeasonalStartup.Logger.Warning($"Could not save the selected seasonal perks ({error.GetType().Name}).");
            return false;
        }

        _pendingPerks[id] = selected;
        return true;
    }

    internal bool TakePreparedPerks(MongoId id, out string[]? ids)
    {
        return _pendingPerks.TryRemove(id, out ids);
    }

    internal void SavePerks(MongoId id, string[] ids)
    {
        UpdateLink(_bySeasonal[id] with { Perks = ids, Prepared = null, PerksQueued = false });
        QueuePerks(id);
    }

    private void QueuePerks(MongoId id)
    {
        var link = _bySeasonal[id];
        SeasonalStartup.Perks.Enqueue(link.Seasonal, link.Perks, SeasonalStartup.Wallet.SeasonOf(id));
        UpdateLink(link with { PerksQueued = true });
    }

    internal string PerkListBody(MongoId session)
    {
        var link = ForSession(session);
        bool hasCharacter = link != null && HasProfile(new MongoId(link.Seasonal))
            && !IsWiped(new MongoId(link.Seasonal));
        return response.GetBody(modifiers.Available(hasCharacter ? link!.Perks : []));
    }

    /// <summary>
    /// Brings characters made by older versions up to date and finishes work interrupted by a restart.
    /// </summary>
    internal async Task RestoreAsync()
    {
        foreach (var id in _bySeasonal.Keys)
        {
            if (!HasProfile(id) || IsWiped(id))
            {
                continue;
            }

            try
            {
                if (_bySeasonal[id].Prepared is { } prepared)
                {
                    SavePerks(id, prepared);
                }
                else if (_bySeasonal[id] is { PerksQueued: false, Perks.Length: > 0 })
                {
                    QueuePerks(id);
                }

                if (!SeasonalModifiers.IsMigrated(saveServer.GetProfile(id)))
                {
                    BackUp(id);
                }

                await ApplyPerksAsync(id, _bySeasonal[id].Perks);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                SeasonalStartup.Logger.Warning($"Could not update seasonal character {id} ({error.GetType().Name}).");
            }
        }
    }

    private static void BackUp(MongoId id)
    {
        string source = Path.Combine("user", "profiles", id + ".json");
        string target = Path.Combine(Folder, "backups", id + ".json");
        if (File.Exists(source))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, overwrite: true);
        }
    }

    internal async Task UpdateCharactersAsync()
    {
        await _linkLock.WaitAsync();
        try
        {
            foreach (var id in _bySeasonal.Keys)
            {
                if (!HasProfile(id) || IsWiped(id))
                {
                    continue;
                }

                var profile = saveServer.GetProfile(id);
                if (modifiers.SendDueMail(id, profile) | achievements.Grant(profile))
                {
                    await SaveProfileAsync(id);
                }
            }
        }
        finally
        {
            _linkLock.Release();
        }
    }

    internal async Task ApplyPerksAsync(MongoId seasonalId, string[] ids)
    {
        await _linkLock.WaitAsync();
        try
        {
            if (IsSeasonal(seasonalId) && HasProfile(seasonalId) && !IsWiped(seasonalId)
                && modifiers.Apply(seasonalId, saveServer.GetProfile(seasonalId), ids))
            {
                await SaveProfileAsync(seasonalId);
            }
        }
        finally
        {
            _linkLock.Release();
        }
    }

    private async Task SaveProfileAsync(MongoId seasonalId)
    {
        try
        {
            await saveServer.SaveProfileAsync(seasonalId);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SeasonalStartup.Logger.Warning($"Could not save the seasonal profile ({error.GetType().Name}).");
        }
    }

    private void UpdateLink(SeasonalLink link)
    {
        WriteLink(link);
        _bySeasonal[new MongoId(link.Seasonal)] = link;
        _byOwner[new MongoId(link.Owner)] = link;
    }

    private static void WriteLink(SeasonalLink link)
    {
        string path = Path.Combine(Folder, link.Owner + ".json");
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(link));
        File.Move(temporary, path, overwrite: true);
    }
}

/// <param name="Prepared">Selection of a character that is still being created.</param>
/// <param name="PerksQueued">Whether <paramref name="Perks"/> was handed to the delivery queue.</param>
internal sealed record SeasonalLink(string Owner, string Seasonal, string[] Perks, string[]? Prepared = null,
    bool PerksQueued = false);
