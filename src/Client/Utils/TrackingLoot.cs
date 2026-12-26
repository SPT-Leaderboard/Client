using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;
using SPTLeaderboard.Configuration;
using SPTLeaderboard.Data;

namespace SPTLeaderboard.Utils;

public class TrackingLoot
{
    public List<ItemData> LootedItems = new();
    public List<ItemData> PreRaidItems = new();
    private readonly HashSet<string> _startingIds = new();
    private readonly HashSet<string> _startingSlotIds = new();
    private string _profileId;

    private InventoryController _inventory;

    internal void Subscribe(InventoryController inventory)
    {
        Unsubscribe();
        if (inventory == null) return;

        _inventory = inventory;
        inventory.AddItemEvent += OnAdded;
        inventory.RemoveItemEvent += OnRemoved;
        Logger.LogDebugInfo("[TrackingLoot] Subscribed to local inventory events");
    }

    internal void Unsubscribe()
    {
        if (_inventory == null) return;

        _inventory.AddItemEvent -= OnAdded;
        _inventory.RemoveItemEvent -= OnRemoved;
        _inventory = null;
    }

    private void OnAdded(AddItemEventArgs args)
    {
        if (!Settings.CanSend) return;

        foreach (var item in args.Item.GetAllItems())
            Add(item);
    }

    private void OnRemoved(RemoveItemEventArgs args)
    {
        if (!Settings.CanSend) return;

        foreach (var item in args.Item.GetAllItems())
            Remove(item);
    }

    public void Add(Item item)
    {
        // Nested starting items are neither loot nor separately priced equipment.
        if (_startingIds.Contains(item.Id) && !_startingSlotIds.Contains(item.Id))
            return;

        var existingPreRaidItem = PreRaidItems.FirstOrDefault(x => x.Id == item.Id);
        if (existingPreRaidItem != null)
        {
            existingPreRaidItem.Amount = item.StackObjectsCount;
            Logger.LogDebugInfo($"[TrackingLoot][Update][PreRaidEquipment] Item TemplateId: {existingPreRaidItem.TemplateId}, Id: {existingPreRaidItem.Id}, New Amount: {existingPreRaidItem.Amount}");

            return;
        }
        
        // Check if item with this ID already exists in LootedItems
        var existingLootedItem = LootedItems.FirstOrDefault(x => x.Id == item.Id);
        if (existingLootedItem != null)
        {
            existingLootedItem.Amount = item.StackObjectsCount;
            Logger.LogDebugInfo($"[TrackingLoot][Update] Item TemplateId: {existingLootedItem.TemplateId}, Id: {existingLootedItem.Id}, New Amount: {existingLootedItem.Amount}");

            return;
        }
        
        // If item not found, add new one
        if (_startingSlotIds.Contains(item.Id))
        {
            var preItemData = new ItemData(
                item.Id,
                item.TemplateId.ToString(),
                item.StackObjectsCount,
                item.BackgroundColor.ToString()
            );
            
            PreRaidItems.Add(preItemData);
            
            Logger.LogDebugInfo($"[TrackingLoot][Add][PreRaidEquipment] Item TemplateId: {preItemData.TemplateId}, Id: {preItemData.Id}, Amount: {preItemData.Amount}");
        }
        else
        {
            var itemData = new ItemData(
                item.Id,
                item.TemplateId.ToString(),
                item.StackObjectsCount,
                item.BackgroundColor.ToString()
            );

            LootedItems.Add(itemData);

            Logger.LogDebugInfo($"[TrackingLoot][Add] Item TemplateId: {itemData.TemplateId}, Id: {itemData.Id}, Amount: {itemData.Amount}");
        }
    }

    public void Remove(Item item)
    {
        var preRaidItem = PreRaidItems.FirstOrDefault(x => x.Id == item.Id);
        if (preRaidItem != null)
        {
            PreRaidItems.Remove(preRaidItem);
            Logger.LogDebugInfo($"[TrackingLoot][Remove][PreRaidEquipment] Item TemplateId: {preRaidItem.TemplateId}, Id: {preRaidItem.Id}");
            
            return;
        }
        
        var lootedItem = LootedItems.FirstOrDefault(x => x.Id == item.Id);
        if (lootedItem != null)
        {
            LootedItems.Remove(lootedItem);
            Logger.LogDebugInfo($"[TrackingLoot][Remove] Item TemplateId: {lootedItem.TemplateId}, Id: {lootedItem.Id}");
        }
    }

    private void Clear()
    {
        PreRaidItems.Clear();
        _startingIds.Clear();
        _startingSlotIds.Clear();
        _profileId = null;
        LootedItems.Clear();
    }

    public void OnStartRaid(ESideType sideType)
    {
        Clear();
        var profile = PlayerHelper.GetSession()?.GetProfileBySide(sideType);
        var equipment = profile?.Inventory?.Equipment;
        if (equipment == null) return;

        _profileId = profile.Id;
        PreRaidItems = PlayerHelper.GetEquipmentItems(equipment);
        foreach (var item in PreRaidItems)
            _startingSlotIds.Add(item.Id);

        foreach (var item in equipment.GetAllItems())
            _startingIds.Add(item.Id);
    }

    internal void ReconcileLoot()
    {
        if (LootedItems.Count == 0) return;

        var player = PlayerHelper.Instance.Player;
        var profile = player ? player.Profile : null;
        var equipment = profile?.Inventory?.Equipment;
        if (equipment == null || _profileId == null || profile.Id != _profileId)
        {
            Logger.LogWarning("[TrackingLoot] Missing local raid inventory, keeping event counts");
            return;
        }

        var amounts = new Dictionary<string, int>();
        foreach (var item in equipment.GetAllItems())
            amounts[item.Id] = item.StackObjectsCount;

        LootedItems.RemoveAll(item => !amounts.ContainsKey(item.Id) || amounts[item.Id] <= 0);
        foreach (var item in LootedItems)
            item.Amount = amounts[item.Id];
    }
}
