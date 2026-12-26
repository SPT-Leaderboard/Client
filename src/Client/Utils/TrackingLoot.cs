using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Data;
using SPTLeaderboard.Integrations;

namespace SPTLeaderboard.Utils;

/// <summary>
/// Tracks the local player's inventory until extraction or death and prepares one raid report.
/// </summary>
public partial class TrackingLoot
{
    private readonly Dictionary<string, InventoryItemSnapshot> _lootFromEvents = new();
    private readonly List<ItemData> _revenueItems = new();
    private RaidLootCalculator _calculator;
    private InventorySnapshot _finalInventory;
    private Player _player;
    private InventoryController _inventoryController;
    private FikaLootEvents _fikaEvents;

    private string _profileId;
    private string _equipmentId;
    private string _serverId;
    private string _location;
    private ESideType _side;
    private bool _isRaidActive;
    private bool _isRaidProcessed;
    private bool _hasPlayerDied;

    // Player.Init can complete after the next raid has started.
    internal int Generation { get; private set; }

    internal void OnStartRaid(LocalRaidSettings settings, string raidId)
    {
        Unsubscribe();
        _serverId = settings.serverId;
        _location = settings.location;
        _side = settings.playerSide;
        _isRaidActive = true;
        _calculator = new RaidLootCalculator();
        StartDiagnostics(raidId);

        try
        {
            var profile = PlayerHelper.GetSession()?.GetProfileBySide(_side);
            var equipment = profile?.Inventory?.Equipment;
            _profileId = profile?.Id;
            _equipmentId = equipment?.Id;

            if (string.IsNullOrEmpty(_profileId) || string.IsNullOrEmpty(_equipmentId))
            {
                Trace("start", "missing profile or equipment");
                return;
            }

            _calculator.InitialEquipment = PlayerHelper.GetEquipmentItems(equipment);
            _calculator.InitialInventory = CaptureInventory(equipment, SnapshotReason.Start, "start");

            foreach (var item in _calculator.InitialInventory.Items.Values)
                _calculator.RegisterOwnedItem(item.Id, item.TemplateId);

            // The loadout can still change between raid start and player creation.
            var outsideEquipment = EPlayerItems.All & ~EPlayerItems.Equipment;
            foreach (var item in profile.Inventory.GetPlayerItems(outsideEquipment))
            {
                _calculator.RegisterOutsideItem(item.Id, item.TemplateId.ToString(),
                    item.StackMaxSize != 1, item.StackObjectsCount);
            }
        }
        catch (Exception ex)
        {
            TraceStartFailure(ex);
        }
    }

    internal bool Subscribe(Player player, int generation)
    {
        if (!CanTrackInventory() || generation != Generation || !player || !player.IsYourPlayer)
            return false;

        try
        {
            if (player.Profile?.Id != _profileId || player.Profile?.Inventory?.Equipment?.Id != _equipmentId)
            {
                Trace("init", "profile or equipment mismatch");
                return false;
            }

            DetachPlayer();
            _player = player;
            _inventoryController = player.InventoryController;
            if (_inventoryController != null)
            {
                _inventoryController.AddItemEvent += OnItemAdded;
                _inventoryController.RemoveItemEvent += OnItemRemoved;
            }

            player.OnPlayerDead += OnPlayerDead;
            _fikaEvents = FikaLootEvents.Subscribe(player, OnPlayerExtracted, OnPlayerDeath);
            TraceRole(_fikaEvents);

            // Fika regenerates the local PMC's dogtag ID before creating the player.
            if (_fikaEvents != null && _side == ESideType.Pmc)
            {
                var dogtag = player.Profile.Inventory.Equipment.GetSlot(EquipmentSlot.Dogtag)?.ContainedItem;
                if (dogtag != null)
                    _calculator.RegisterOwnedItem(dogtag.Id, dogtag.TemplateId.ToString());
            }

            Trace("init", _inventoryController == null ? "controller unavailable" : "subscribed");
            return true;
        }
        catch (Exception ex)
        {
            Trace("init", ex.GetType().Name);
            DetachPlayer();
            return false;
        }
    }

    private bool CanTrackInventory() => _isRaidActive && _finalInventory == null && !_hasPlayerDied;

    private void OnPlayerDead(Player player, IPlayer killer, EFT.Ballistics.DamageInfo damage, EBodyPart part)
    {
        OnPlayerDeath(player);
    }

    private void OnPlayerDeath(Player player) => CaptureFinalInventory(player, SnapshotReason.Death);

    private void OnPlayerExtracted(Player player) => CaptureFinalInventory(player, SnapshotReason.Extraction);

    // In Fika the player can be gone by the time the spectator leaves the raid.
    private void CaptureFinalInventory(Player player, SnapshotReason reason)
    {
        if (!CanTrackInventory() || !player || !_player || player.Pointer != _player.Pointer)
            return;

        _hasPlayerDied = reason == SnapshotReason.Death;
        _finalInventory = ReadInventory(reason);

        if (_finalInventory != null || _hasPlayerDied)
            DetachPlayer();
    }

    private void OnItemAdded(AddItemEventArgs args) => RecordInventoryChange(args, true);

    private void OnItemRemoved(RemoveItemEventArgs args) => RecordInventoryChange(args, false);

    // Keep a fallback for raids where neither the controller nor the player is available at the end.
    private void RecordInventoryChange(ItemEventArgs args, bool added)
    {
        if (!CanTrackInventory() || !Settings.CanSend)
            return;

        try
        {
            TraceMovement(args, added);
            if (args.Status == CommandStatus.Failed || args.Item == null || _calculator.InitialInventory == null)
                return;

            foreach (var item in args.Item.GetAllItems())
            {
                if (item.Id == _equipmentId)
                    continue;

                if (!added || item.StackObjectsCount <= 0 || _calculator.WasOwned(item.Id, item.TemplateId.ToString()))
                    _lootFromEvents.Remove(item.Id);
                else
                    _lootFromEvents[item.Id] = InventoryItemSnapshot.FromItem(item);
            }
        }
        catch (Exception ex)
        {
            TraceMovementFailure(ex);
        }
    }

    private InventorySnapshot ReadInventory(SnapshotReason reason)
    {
        try
        {
            var equipment = _inventoryController?.Inventory?.Equipment;
            if (equipment != null && equipment.Id == _equipmentId)
                return CaptureInventory(equipment, reason, "controller");

            TraceReadFailure(reason, "controller equipment missing or mismatched");
        }
        catch (Exception ex)
        {
            TraceReadFailure(reason, "controller " + ex.GetType().Name);
        }

        try
        {
            if (!_player || _player.Profile?.Id != _profileId)
            {
                TraceReadFailure(reason, "player unavailable or profile mismatch");
                return null;
            }

            return CaptureInventory(_player.Profile.Inventory?.Equipment, reason, "player");
        }
        catch (Exception ex)
        {
            TraceReadFailure(reason, "player " + ex.GetType().Name);
            return null;
        }
    }

    private InventorySnapshot CaptureInventory(InventoryEquipment equipment, SnapshotReason reason, string source)
    {
        if (equipment == null || equipment.Id != _equipmentId)
        {
            TraceReadFailure(reason, "equipment missing or mismatched");
            return null;
        }

        var snapshot = new InventorySnapshot(equipment, Generation, _profileId, reason, _calculator.InitialEquipment);
        TraceSnapshot(snapshot, source);
        return snapshot;
    }

    /// <summary>
    /// Returns false for duplicate or unrelated raid results so the patch can skip delivery.
    /// </summary>
    internal bool Finish(LocalRaidSettings settings, SessionResult result, bool enabled)
    {
        if (_isRaidProcessed)
            return false;

        // A missing start should not prevent the rest of the raid statistics from being sent.
        if (!_isRaidActive)
        {
            _isRaidProcessed = true;
            if (enabled)
                TraceMissingStart();

            return true;
        }

        if (!IsCurrentRaid(settings, result))
        {
            Trace("end", "raid or profile mismatch");
            return false;
        }

        _isRaidProcessed = true;
        _isRaidActive = false;

        try
        {
            if (enabled)
                CalculateRevenue(result.result);
        }
        catch (Exception ex)
        {
            TraceCalculationFailure(ex);
        }
        finally
        {
            ClearInventory();
        }

        return true;
    }

    private bool IsCurrentRaid(LocalRaidSettings settings, SessionResult result)
    {
        if (settings.playerSide != _side || settings.location != _location)
            return false;

        if (!string.IsNullOrEmpty(_serverId) && !string.IsNullOrEmpty(settings.serverId) && settings.serverId != _serverId)
            return false;

        return string.IsNullOrEmpty(result.ProfileId) || _profileId == null || result.ProfileId == _profileId;
    }

    private void CalculateRevenue(ExitStatus status)
    {
        var survived = status is ExitStatus.Survived or ExitStatus.Runner or ExitStatus.Transit;
        var isScav = _side == ESideType.Savage;
        var inventory = GetFinalInventory(survived);

        if (survived && _calculator.InitialInventory != null)
        {
            if (inventory != null)
                _calculator.AddExtractedLoot(_revenueItems, inventory, isScav);
            else
                AddLootFromEvents(isScav);
        }
        else if (!survived && !isScav)
        {
            _calculator.AddLostEquipment(_revenueItems, inventory);
        }

        TraceResult(status, inventory, survived, isScav);
    }

    private InventorySnapshot GetFinalInventory(bool survived)
    {
        if (_finalInventory != null)
        {
            var samePlayer = _finalInventory.Generation == Generation && _finalInventory.ProfileId == _profileId;
            var expectedReason = survived ? SnapshotReason.Extraction : SnapshotReason.Death;
            if (samePlayer && _finalInventory.Reason == expectedReason)
                return _finalInventory;

            Trace("end", "terminal identity or outcome mismatch");
        }

        if (survived && !_hasPlayerDied)
            return ReadInventory(SnapshotReason.RaidEnd);

        return null;
    }

    private void AddLootFromEvents(bool isScav)
    {
        if (isScav)
            _revenueItems.AddRange(_calculator.InitialEquipment);

        foreach (var item in _lootFromEvents.Values)
            _revenueItems.Add(item.ToItemData(item.Amount));
    }

    internal List<ItemData> GetRevenueItems()
    {
        return _revenueItems.Select(item => new ItemData(item.Id, item.TemplateId, item.Amount, item.Color)).ToList();
    }

    private void DetachPlayer()
    {
        var player = _player;
        var controller = _inventoryController;
        var fikaEvents = _fikaEvents;
        _player = null;
        _inventoryController = null;
        _fikaEvents = null;

        fikaEvents?.Unsubscribe();
        TryDetach(() =>
        {
            if (player)
                player.OnPlayerDead -= OnPlayerDead;
        }, "death");

        if (controller != null)
        {
            TryDetach(() => controller.AddItemEvent -= OnItemAdded, "add");
            TryDetach(() => controller.RemoveItemEvent -= OnItemRemoved, "remove");
        }
    }

    private void TryDetach(Action unsubscribe, string eventName)
    {
        try
        {
            unsubscribe();
        }
        catch (Exception ex)
        {
            Trace("detach " + eventName, ex.GetType().Name);
        }
    }

    private void ClearInventory()
    {
        DetachPlayer();
        _lootFromEvents.Clear();
        _finalInventory = null;
        _calculator = null;
    }

    internal void Unsubscribe()
    {
        Generation++;
        _isRaidActive = false;
        _isRaidProcessed = false;
        _hasPlayerDied = false;
        ClearInventory();
        _revenueItems.Clear();
        _profileId = null;
        _equipmentId = null;
    }
}
