using System;
using System.Collections.Generic;
using System.Linq;
using SPTLeaderboard.Data;

namespace SPTLeaderboard.Utils;

/// <summary>
/// Compares the player's pre-raid possessions with the equipment they carried out.
/// </summary>
internal sealed class RaidLootCalculator
{
    private readonly HashSet<(string Id, string TemplateId)> _ownedItems = new();
    private readonly Dictionary<(string Id, string TemplateId), int> _stacksOutsideEquipment = new();

    internal List<ItemData> InitialEquipment { get; set; }
    internal InventorySnapshot InitialInventory { get; set; }
#if DEBUG
    internal Action<string, int> TraceStackIncrease { get; set; }
#endif

    internal void RegisterOwnedItem(string id, string templateId) => _ownedItems.Add((id, templateId));

    internal bool WasOwned(string id, string templateId) => _ownedItems.Contains((id, templateId));

    internal void RegisterOutsideItem(string id, string templateId, bool isStackable, int amount)
    {
        if (_ownedItems.Add((id, templateId)) && isStackable)
            _stacksOutsideEquipment[(id, templateId)] = amount;
    }

    internal void AddLostEquipment(List<ItemData> revenueItems, InventorySnapshot deathInventory)
    {
        if (InitialEquipment == null)
            return;

        foreach (var item in InitialEquipment)
        {
            var lostAmount = item.Amount;
            if (deathInventory != null && deathInventory.Items.TryGetValue(item.Id, out var savedItem) &&
                savedItem.IsProtected && savedItem.TemplateId == item.TemplateId)
            {
                lostAmount -= savedItem.Amount;
            }

            if (lostAmount > 0)
                revenueItems.Add(new ItemData(item.Id, item.TemplateId, lostAmount, item.Color));
        }
    }

    internal void AddExtractedLoot(List<ItemData> revenueItems, InventorySnapshot finalInventory, bool isScav)
    {
        var initialAmounts = InitialInventory.Items.Values.GroupBy(item => item.TemplateId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Amount));
        var initialEquipment = InitialEquipment.ToDictionary(item => item.Id);

        foreach (var group in finalInventory.Items.Values.GroupBy(item => item.TemplateId))
        {
            var isStackable = group.Any(item => item.IsStackable);
            var remainingAmount = 0;
            if (isStackable)
            {
                remainingAmount = GetStackIncrease(group, initialAmounts.GetValueOrDefault(group.Key));
#if DEBUG
                if (remainingAmount > 0)
                    TraceStackIncrease?.Invoke(group.Key, remainingAmount);
#endif
            }

            // Assign the increase to new stacks first, using a stable order for the report.
            var orderedItems = group.OrderBy(item => WasOwned(item.Id, item.TemplateId))
                .ThenBy(item => item.Id, StringComparer.Ordinal);

            foreach (var item in orderedItems)
            {
                var retainedAmount = isScav ? GetRetainedAmount(item, initialEquipment) : 0;
                var lootedAmount = 0;

                if (isStackable)
                {
                    lootedAmount = Math.Min(remainingAmount, item.Amount - retainedAmount);
                    remainingAmount -= lootedAmount;
                }
                else if (!WasOwned(item.Id, item.TemplateId))
                {
                    lootedAmount = item.Amount;
                }

                var totalAmount = retainedAmount + lootedAmount;
                if (totalAmount > 0)
                    revenueItems.Add(item.ToItemData(totalAmount));
            }
        }
    }

    // Splitting a stack creates new IDs. Only the net increase is safe to count as loot.
    private int GetStackIncrease(IEnumerable<InventoryItemSnapshot> items, int initialAmount)
    {
        var finalAmount = 0;
        var transferredAmount = 0;
        foreach (var item in items)
        {
            finalAmount += item.Amount;
            transferredAmount += _stacksOutsideEquipment.GetValueOrDefault((item.Id, item.TemplateId));
        }

        return Math.Max(0, finalAmount - initialAmount - transferredAmount);
    }

    private static int GetRetainedAmount(InventoryItemSnapshot item, Dictionary<string, ItemData> initialEquipment)
    {
        if (!initialEquipment.TryGetValue(item.Id, out var original) || original.TemplateId != item.TemplateId)
            return 0;

        return Math.Min(original.Amount, item.Amount);
    }
}
