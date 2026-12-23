#nullable enable
using System;
using System.IO;
using System.Text.Json;

namespace SPTLeaderboard.Services;

/// <summary>
/// Keeps the ID of the current raid on disk, so it survives a restart of the game.
/// </summary>
internal sealed class RaidIdentity
{
    private readonly string _path;
    private CurrentRaid? _current;

    internal RaidIdentity(string path)
    {
        _path = path;
        try
        {
            if (File.Exists(path))
                _current = JsonSerializer.Deserialize<CurrentRaid>(File.ReadAllText(path));
        }
        catch (Exception error) when (error is JsonException or IOException)
        {
            _current = null;
        }
    }

    internal string Start(string profile)
    {
        Save(new CurrentRaid(Guid.NewGuid().ToString(), profile, false));
        return _current!.Id;
    }

    /// <summary>
    /// Returns null when the current raid was already reported.
    /// </summary>
    internal string? GetUnreported(string profile)
    {
        if (_current?.Profile != profile)
            Start(profile);

        return _current!.Reported ? null : _current.Id;
    }

    internal void MarkReported() => Save(_current! with { Reported = true });

    private void Save(CurrentRaid raid)
    {
        // Kept in memory even if the write fails, so the raid can still be reported in this run.
        _current = raid;
        string temporary = _path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, raid);
            stream.Flush(true);
        }

        File.Move(temporary, _path, true);
    }

    private sealed record CurrentRaid(string Id, string Profile, bool Reported);
}
