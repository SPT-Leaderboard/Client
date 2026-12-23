#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SPTLeaderboard.Delivery;

internal sealed record DeliveryRecord
{
    public required string Id { get; init; }
    public required string Profile { get; init; }
    public required string Payload { get; init; }
    public required long CreatedAt { get; init; }
    public int Attempts { get; init; }
    public long NextAttemptAt { get; init; }

    // The API may have processed the request although no confirmation was received.
    public bool Uncertain { get; init; }
    // The API refused this payload itself, so it does not hold back newer records.
    public bool Invalid { get; init; }
    public long? RateLimitedAt { get; init; }
    public string? LastError { get; init; }
}

internal enum DeliveryOutcome
{
    Confirmed,
    PresumedDelivered,
    Obsolete,
    NotSent,
    Uncertain,
    RateLimited,

    // Refused because of the account or the mod version.
    Rejected,

    // Refused because of the payload itself.
    Invalid
}

internal sealed record DeliveryResult(DeliveryOutcome Outcome, string? Error = null, TimeSpan? RetryAfter = null);

/// <summary>
/// Keeps every request in its own file until the API confirms it.
/// </summary>
internal sealed class DeliveryQueue
{
    private static readonly int[] RetrySeconds = [5, 10, 30, 60, 120, 300];

    private readonly object _lock = new();
    private readonly Dictionary<string, DeliveryRecord> _records = new();
    private readonly string _directory;
    private readonly TimeSpan _pause;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Action<string> _log;
    private long _pausedUntil;
    private bool _sending;

    internal DeliveryQueue(string directory, TimeSpan pauseBetweenRequests, Action<string> log,
        Func<DateTimeOffset>? clock = null)
    {
        _directory = directory;
        _pause = pauseBetweenRequests;
        _log = log;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        Directory.CreateDirectory(directory);
        Load();
    }

    internal IReadOnlyList<DeliveryRecord> Records
    {
        get
        {
            lock (_lock)
                return Ordered().ToArray();
        }
    }

    internal long Now => _clock().ToUnixTimeMilliseconds();

    /// <summary>
    /// Returns false when the ID is already queued; the first payload is kept.
    /// Throws when the record could not be written.
    /// </summary>
    internal bool Enqueue(string id, string profile, string payload)
    {
        lock (_lock)
        {
            if (_records.ContainsKey(id) || File.Exists(ArchivePath(id)))
                return false;

            // Two raids saved within the same millisecond must keep their order.
            long createdAt = _records.Count == 0
                ? Now
                : Math.Max(Now, _records.Values.Max(record => record.CreatedAt) + 1);
            Save(new DeliveryRecord
            {
                Id = id, Profile = profile, Payload = payload, CreatedAt = createdAt
            });
            return true;
        }
    }

    internal void Remove(Func<DeliveryRecord, bool> match)
    {
        lock (_lock)
        {
            foreach (var record in _records.Values.Where(match).ToArray())
            {
                File.Delete(RecordPath(record.Id));
                _records.Remove(record.Id);
            }
        }
    }

    /// <summary>
    /// Sends at most one due record. Calls made while a request is running do nothing.
    /// </summary>
    internal async Task<(DeliveryRecord Record, DeliveryResult Result)?> SendNextAsync(
        Func<DeliveryRecord, bool> canSend,
        Func<DeliveryRecord, CancellationToken, Task<DeliveryResult>> send,
        CancellationToken cancellationToken = default)
    {
        DeliveryRecord? record;
        lock (_lock)
        {
            if (_sending || (record = FindDue(canSend)) == null)
                return null;

            // Written before the request, so a crash while sending is treated as an unknown result.
            record = record with { Attempts = record.Attempts + 1 };
            Save(record with { Uncertain = true });
            _sending = true;
        }

        try
        {
            DeliveryResult result;
            try
            {
                result = await send(record, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                result = new DeliveryResult(DeliveryOutcome.Uncertain, error.GetType().Name);
            }

            lock (_lock)
                Complete(record, result);

            return (record, result);
        }
        finally
        {
            lock (_lock)
                _sending = false;
        }
    }

    private DeliveryRecord? FindDue(Func<DeliveryRecord, bool> canSend)
    {
        long now = Now;
        if (now < _pausedUntil)
            return null;

        foreach (var profile in Ordered().Where(canSend).GroupBy(record => record.Profile))
        {
            // The API only recognises a repeat of the last raid, so an uncertain one is settled before any other.
            var next = profile.FirstOrDefault(record => record.Uncertain)
                ?? profile.FirstOrDefault(record => !record.Invalid || record.NextAttemptAt <= now);
            if (next?.NextAttemptAt <= now)
                return next;
        }

        return null;
    }

    private void Complete(DeliveryRecord record, DeliveryResult result)
    {
        // Replaced by a newer record while the request was running.
        if (!_records.ContainsKey(record.Id))
            return;

        long now = Now;
        if (result.Outcome is not (DeliveryOutcome.NotSent or DeliveryOutcome.Uncertain))
            _pausedUntil = now + (long)_pause.TotalMilliseconds;

        switch (result.Outcome)
        {
            case DeliveryOutcome.Confirmed:
                _records.Remove(record.Id);
                File.Delete(RecordPath(record.Id));
                return;

            case DeliveryOutcome.PresumedDelivered:
            case DeliveryOutcome.Obsolete:
                Directory.CreateDirectory(Path.GetDirectoryName(ArchivePath(record.Id))!);
                File.Move(RecordPath(record.Id), ArchivePath(record.Id), true);
                _records.Remove(record.Id);
                return;
        }

        var delay = result.RetryAfter ?? RetryDelay(record.Attempts);
        if (result.Outcome == DeliveryOutcome.RateLimited)
            _pausedUntil = now + (long)delay.TotalMilliseconds;

        Save(record with
        {
            Uncertain = result.Outcome == DeliveryOutcome.Uncertain
                || record.Uncertain && result.Outcome != DeliveryOutcome.Invalid,
            Invalid = result.Outcome == DeliveryOutcome.Invalid
                || record.Invalid && result.Outcome != DeliveryOutcome.Uncertain,
            RateLimitedAt = result.Outcome == DeliveryOutcome.RateLimited ? now : null,
            NextAttemptAt = now + (long)delay.TotalMilliseconds,
            LastError = result.Error
        });
        _log($"Delivery {record.Id}: {result.Outcome} ({result.Error}), attempt {record.Attempts}, "
             + $"next in {delay.TotalSeconds:0} s");
    }

    internal static TimeSpan RetryDelay(int attempts)
    {
        int seconds = RetrySeconds[Math.Clamp(attempts - 1, 0, RetrySeconds.Length - 1)];
        // Jitter only shortens the longest delay, so it never exceeds five minutes.
        double factor = seconds == RetrySeconds[^1]
            ? 0.8 + Random.Shared.NextDouble() * 0.2
            : 1 + Random.Shared.NextDouble() * 0.2;
        return TimeSpan.FromSeconds(seconds * factor);
    }

    private IEnumerable<DeliveryRecord> Ordered() => _records.Values.OrderBy(record => record.CreatedAt);

    private string RecordPath(string id) => Path.Combine(_directory, id + ".json");

    private string ArchivePath(string id) => Path.Combine(_directory, "archive", id + ".json");

    private void Save(DeliveryRecord record)
    {
        string path = RecordPath(record.Id);
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, record);
            stream.Flush(true);
        }

        File.Move(temporary, path, true);
        _records[record.Id] = record;
    }

    private void Load()
    {
        foreach (string path in Directory.GetFiles(_directory, "*.json"))
        {
            try
            {
                var record = JsonSerializer.Deserialize<DeliveryRecord>(File.ReadAllText(path));
                if (record == null || record.Id != Path.GetFileNameWithoutExtension(path))
                    throw new JsonException("Unexpected record.");

                _records[record.Id] = record;
            }
            catch (JsonException)
            {
                _log($"Delivery record {Path.GetFileName(path)} is damaged and was set aside.");
                File.Move(path, path + ".corrupt", true);
            }
        }
    }
}
