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
    private List<string> _preRaidIdItems = new();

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
        // Check if item with this ID already exists in PreRaidItems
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
        if (_preRaidIdItems.Contains(item.Id))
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
        _preRaidIdItems.Clear();
        LootedItems.Clear();
    }

    public void OnStartRaid(ESideType sideType)
    {
        Clear();
        PreRaidItems = PlayerHelper.GetEquipmentItems(sideType);
        _preRaidIdItems = PreRaidItems.Select(item => item.Id).ToList();
    }
}
