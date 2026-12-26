using System;
using System.Diagnostics;
using EFT;
using EFT.InventoryLogic;
using SPTLeaderboard.Integrations;

namespace SPTLeaderboard.Utils;

public partial class TrackingLoot
{
    // Calls to unimplemented partial methods, including their arguments, are omitted in Release.
    partial void StartDiagnostics(string raidId);
    partial void TraceRole(FikaLootEvents events);
    partial void TraceStartFailure(Exception error);
    partial void TraceMovement(ItemEventArgs args, bool added);
    partial void TraceMovementFailure(Exception error);
    partial void TraceSnapshot(InventorySnapshot snapshot, string source);
    partial void TraceReadFailure(SnapshotReason reason, string message);
    partial void TraceMissingStart();
    partial void TraceCalculationFailure(Exception error);
    partial void TraceResult(ExitStatus status, InventorySnapshot inventory, bool survived, bool isScav);
    partial void Trace(string source, string message);

#if DEBUG
    private const int MaxMovementLogs = 12;
    private int _movementLogs;
    private bool _ownershipIncomplete;
    private string _raidId;
    private string _role;
    private long _sequence;

    partial void StartDiagnostics(string raidId)
    {
        _raidId = raidId;
        _role = "SPT";
        _movementLogs = 0;
        _ownershipIncomplete = false;
        _calculator.TraceStackIncrease = (templateId, amount) =>
            WriteTrace("stack", $"template={templateId} conservative net; provenance unverified", amount);
    }

    partial void TraceRole(FikaLootEvents events) => _role = events?.Role ?? "SPT";

    partial void TraceStartFailure(Exception error)
    {
        _ownershipIncomplete = true;
        Trace("start", error.GetType().Name);
    }

    partial void TraceMovement(ItemEventArgs args, bool added)
    {
        if (Logger.IsDebugEnabled && _movementLogs++ < MaxMovementLogs)
            Trace(added ? "add" : "remove", $"status={args.Status} count={args.Item?.StackObjectsCount}");
    }

    partial void TraceMovementFailure(Exception error)
    {
        if (_movementLogs++ < MaxMovementLogs)
            Trace("event", error.GetType().Name);
    }

    private static string GetSource(SnapshotReason reason) => reason switch
    {
        SnapshotReason.Start => "start",
        SnapshotReason.Death => "death",
        SnapshotReason.Extraction => "extraction",
        _ => "live"
    };

    partial void TraceReadFailure(SnapshotReason reason, string message) => Trace(GetSource(reason), message);

    partial void TraceSnapshot(InventorySnapshot snapshot, string source)
    {
        snapshot.Source = snapshot.Reason == SnapshotReason.Start ? "start" : $"{GetSource(snapshot.Reason)}:{source}";
        WriteTrace(snapshot.Source, "captured", snapshot.Items.Count);
        snapshot.Sequence = _sequence;
    }

    partial void TraceMissingStart() => Logger.LogWarning("[TrackingLoot] degraded/unverified: inactive tracker, missing start");

    partial void TraceCalculationFailure(Exception error)
    {
        Logger.LogWarning($"[TrackingLoot] degraded/unverified: {error.GetType().Name}");
    }

    partial void TraceResult(ExitStatus status, InventorySnapshot inventory, bool survived, bool isScav)
    {
        var source = inventory?.Source ?? (survived ? "events" : "starting gear");
        if (inventory?.Reason == SnapshotReason.Extraction)
            Trace(source, "post-extraction inventory changes unverified");

        var message = "finalized";
        if (_calculator.InitialInventory == null)
            message = "degraded/unverified missing start";
        else if (!survived && !isScav)
            message = "degraded/unverified returns";
        else if (survived && inventory == null)
            message = "degraded/unverified";
        else if (survived && _ownershipIncomplete)
            message = "degraded/unverified ownership";

        WriteTrace(source, $"{status} {message} snapshot={inventory?.Sequence}", _revenueItems.Count);
        if (message != "finalized")
            Logger.LogWarning($"[TrackingLoot] {message} ({source}, {status})");
    }

    partial void Trace(string source, string message) => WriteTrace(source, message, 0);

    private void WriteTrace(string source, string message, int count)
    {
        if (!Logger.IsDebugEnabled)
            return;

        Logger.LogDebugInfo($"[TrackingLoot] #{++_sequence} tick={Stopwatch.GetTimestamp()} raid={_raidId} " +
            $"generation={Generation} profile={_profileId} side={_side} role={_role} source={source} items={count} {message}");
    }
#endif
}
