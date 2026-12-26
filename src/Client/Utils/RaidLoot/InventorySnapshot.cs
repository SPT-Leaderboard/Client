using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using SPTLeaderboard.Data;

namespace SPTLeaderboard.Utils;

internal enum SnapshotReason
{
    Start,
    Extraction,
    Death,
    RaidEnd
}

// Copy values while the player is available. The game can change or destroy the items afterwards.
internal sealed record InventoryItemSnapshot(
    string Id, string TemplateId, int Amount, string Color, bool IsStackable, bool IsProtected)
{
    internal static InventoryItemSnapshot FromItem(Item item, bool isProtected = false)
    {
        return new InventoryItemSnapshot(item.Id, item.TemplateId.ToString(), item.StackObjectsCount,
            item.BackgroundColor.ToString(), item.StackMaxSize != 1, isProtected);
    }

    internal ItemData ToItemData(int amount) => new(Id, TemplateId, amount, Color);
}

internal sealed class InventorySnapshot
{
    internal int Generation { get; }
    internal string ProfileId { get; }
    internal SnapshotReason Reason { get; }
    internal Dictionary<string, InventoryItemSnapshot> Items { get; } = new();

#if DEBUG
    internal string Source { get; set; }
    internal long Sequence { get; set; }
#endif

    internal InventorySnapshot(InventoryEquipment equipment, int generation, string profileId,
        SnapshotReason reason, List<ItemData> initialEquipment)
    {
        Generation = generation;
        ProfileId = profileId;
        Reason = reason;

        var secureContainer = equipment.GetSlot(EquipmentSlot.SecuredContainer)?.ContainedItem?.Id;
        var scabbard = equipment.GetSlot(EquipmentSlot.Scabbard)?.ContainedItem?.Id;
        var armband = equipment.GetSlot(EquipmentSlot.ArmBand)?.ContainedItem?.Id;

        foreach (var item in equipment.GetAllItems())
        {
            if (item.Id == equipment.Id || item.StackObjectsCount <= 0)
                continue;

            var isProtected = reason == SnapshotReason.Death &&
                              initialEquipment?.Any(x => x.Id == item.Id) == true &&
                              IsInProtectedSlot(item, secureContainer, scabbard, armband);

            Items[item.Id] = InventoryItemSnapshot.FromItem(item, isProtected);
        }
    }

    // The server decides what actually survives death. Check ancestors for nested items here.
    private static bool IsInProtectedSlot(Item item, string secureContainer, string scabbard, string armband)
    {
        foreach (var address in item.GetAllParentLocations())
        {
            if (address.IsSpecialSlotAddress())
                return true;

            var parentId = address.Container?.ParentItem?.Id;
            if (parentId != null && (parentId == secureContainer || parentId == scabbard || parentId == armband))
                return true;
        }

        return false;
    }
}
