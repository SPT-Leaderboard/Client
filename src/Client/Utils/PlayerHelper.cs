using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using SPTushonka.Reflection.Utils;
using SPTLeaderboard.Data;
using SPTLeaderboard.Enums;
using SPTLeaderboard.Services;
using UnityEngine;

namespace SPTLeaderboard.Utils;

public class PlayerHelper
{
    private static PlayerHelper _instance;

    public static PlayerHelper Instance => _instance ??= new PlayerHelper();
    
    private static readonly EquipmentSlot[] SlotsToSearch = [
        EquipmentSlot.FirstPrimaryWeapon,
        EquipmentSlot.SecondPrimaryWeapon,
        EquipmentSlot.Holster,
        EquipmentSlot.Backpack,
        EquipmentSlot.TacticalVest,
        EquipmentSlot.ArmorVest,
        EquipmentSlot.Pockets,
        EquipmentSlot.Eyewear,
        EquipmentSlot.FaceCover,
        EquipmentSlot.Earpiece];
    
    private static readonly EquipmentSlot[] AllSlotsToSearch = [
        EquipmentSlot.FirstPrimaryWeapon,
        EquipmentSlot.SecondPrimaryWeapon,
        EquipmentSlot.Holster,
        EquipmentSlot.Backpack,
        EquipmentSlot.TacticalVest,
        EquipmentSlot.ArmorVest,
        EquipmentSlot.Eyewear,
        EquipmentSlot.FaceCover,
        EquipmentSlot.Headwear,
        EquipmentSlot.Earpiece];
    
    public static IEftSession GetSession(bool throwIfNull = false)
    {
        var session = ClientAppUtils.GetClientApp().Session;

        if (throwIfNull && session is null)
        {
            Logger.LogWarning("[GetSession] Trying to access the Session when it's null");
        }

        return session;
    }
    
    public static Profile GetProfile(bool throwIfNull = false)
    {
        var profile = GetSession()?.Profile;

        if (throwIfNull && profile is null)
        {
            Logger.LogWarning("[GetProfile] Trying to access the Profile when it's null");
        }
        
        return GetSession()?.Profile;
    }
    
    public static bool HasRaidStarted()
    {
        bool? inRaid = Singleton<AbstractGame>.Instance?.InRaid;
        return inRaid.HasValue && inRaid.Value;
    }
    
    public Player Player { get; set; }

    public Vector3 LastDeathPosition { get; set; } = Vector3.zero;

    public Vector3 CurrentPosition => Instance.Player.PlayerBones.transform.position;

    public static ActionState LastActionState
    {
        get
        {
            if (DataUtils.CurrentTimestamp - LastActionStateTimestamp < 59)
            {
                return field;
            }

            return ActionState.EMPTY;
        }
        set
        {
            Logger.LogDebugWarning($"[LastActionState] SET {value.ToString()}");
            field = value; 
            LastActionStateTimestamp = DataUtils.CurrentTimestamp;
        }
    } = ActionState.EMPTY;

    private static long LastActionStateTimestamp { get; set; }
    
    public static Vector3 ConvertToMapPosition(Vector3 unityPosition)
    {
        return new Vector3(unityPosition.x, unityPosition.z, unityPosition.y);
    }
    
    public static List<ItemData> GetEquipmentItems(ESideType sideType){
        var session = GetSession();
        var pmcData = session?.GetProfileBySide(sideType);
        var listEquipment = SlotsToSearch.Select(slot => pmcData.Inventory.Equipment.GetSlot(slot)?.ContainedItem);

        return listEquipment.Where(i => i is not null).Where(i => !i.Parent.IsSpecialSlotAddress()).Select(item => new ItemData(item.Id, item.TemplateId.ToString(), item.StackObjectsCount, item.BackgroundColor.ToString())).ToList();
    }
    
    public static Dictionary<string, List<ItemDataWithLocale>> GetAllEquipmentItems(ESideType sideType)
    {
        var session = GetSession();
        var pmcData = session?.GetProfileBySide(sideType);
        Dictionary<string, List<ItemDataWithLocale>> result = new();
        
        foreach (var slotSearch in AllSlotsToSearch)
        {
            var listEquipment = new[] { pmcData.Inventory.Equipment.GetSlot(slotSearch)?.ContainedItem };
            
            List<ItemDataWithLocale> filtered = new();
            foreach (var equipment in listEquipment)
            {
                if (equipment is null) continue;
                
                if (equipment.Parent.IsSpecialSlotAddress()) continue;
                
                var equipmentName = LocalizationService.GetLocaleName(equipment.TemplateId + " Name");
                var equipmentShortName = LocalizationService.GetLocaleName(equipment.TemplateId + " ShortName");
                
                filtered.Add(new ItemDataWithLocale(equipment.Id, equipment.TemplateId.ToString(), equipment.StackObjectsCount, equipmentShortName, equipmentName));
            }
            result.Add(slotSearch.ToString(), filtered);
        }

        return result;
    }
    
    #region Equipment

    /// <summary>
    /// Calculate capacity for each main equipment items
    /// </summary>
    /// <returns></returns>
    public static EquipmentData GetEquipmentData()
    {
        var equipmentData = new EquipmentData();

        var pmcData = GetSession().GetProfileBySide(ESideType.Pmc);
        if (pmcData == null)
            return equipmentData;

        equipmentData.TacticalVest = GetSlotCapacity(pmcData, EquipmentSlot.TacticalVest);
        equipmentData.Pockets = GetSlotCapacity(pmcData, EquipmentSlot.Pockets);
        equipmentData.Backpack = GetSlotCapacity(pmcData, EquipmentSlot.Backpack);
        equipmentData.SecuredContainer = GetSlotCapacity(pmcData, EquipmentSlot.SecuredContainer);
        equipmentData.Stash = GetStashCapacity(pmcData);

        return equipmentData;
    }

    /// <summary>
    /// Get capacity slot
    /// </summary>
    /// <param name="pmcData"></param>
    /// <param name="slot"></param>
    /// <returns></returns>
    private static int GetSlotCapacity(Profile pmcData, EquipmentSlot slot)
    {
        var item = pmcData.Inventory.Equipment.GetSlot(slot).ContainedItem as CompoundItem;
        if (item == null)
            return 0;

        var capacity = item.Grids.Sum(grid => grid.GridWidth * grid.GridHeight);
#if DEBUG || BETA
        Logger.LogWarning($"Size {slot.ToString()} {capacity}");
#endif
        return capacity;
    }
    
    /// <summary>
    /// Get capacity stash player
    /// </summary>
    /// <param name="pmcData"></param>
    /// <param name="slot"></param>
    /// <returns></returns>
    private static int GetStashCapacity(Profile pmcData)
    {
        var item = pmcData.Inventory.Stash as CompoundItem;
        if (item == null)
            return 0;

        var capacity = item.Grids.Sum(grid => grid.GridWidth * grid.GridHeight);
#if DEBUG || BETA
        Logger.LogWarning($"Size Stash {capacity}");
#endif
        return capacity;
    }
    
    /// <summary>
    /// Check limit violation capacity
    /// </summary>
    /// <param name="input"></param>
    public static void GetLimitViolations(EquipmentData input)
    {
        if (input.TacticalVest > GlobalData.EquipmentLimits.TacticalVest)
            LocalizationService.NotificationWarning(
                LocalizationService.Instance.GetLocaleErrorText(ErrorType.CAPACITY, "TacticalVest"));

        if (input.Pockets > GlobalData.EquipmentLimits.Pockets)
            LocalizationService.NotificationWarning(
                LocalizationService.Instance.GetLocaleErrorText(ErrorType.CAPACITY, "Pockets"));

        if (input.Backpack > GlobalData.EquipmentLimits.Backpack)
            LocalizationService.NotificationWarning(
                LocalizationService.Instance.GetLocaleErrorText(ErrorType.CAPACITY, "Backpack"));

        if (input.SecuredContainer > GlobalData.EquipmentLimits.SecuredContainer)
            LocalizationService.NotificationWarning(
                LocalizationService.Instance.GetLocaleErrorText(ErrorType.CAPACITY, "SecuredContainer"));
        
        if (input.Stash > GlobalData.EquipmentLimits.Stash)
            LocalizationService.NotificationWarning(
                LocalizationService.Instance.GetLocaleErrorText(ErrorType.CAPACITY, "STASH"));
    }
    
    /// <summary>
    /// Check limit violation capacity silent
    /// </summary>
    /// <param name="input"></param>
    public static bool GetLimitViolationsSilent(EquipmentData input)
    {
        if (input.TacticalVest > GlobalData.EquipmentLimits.TacticalVest) { return true; }

        if (input.Pockets > GlobalData.EquipmentLimits.Pockets) { return true; }

        if (input.Backpack > GlobalData.EquipmentLimits.Backpack) { return true; }

        if (input.SecuredContainer > GlobalData.EquipmentLimits.SecuredContainer) { return true; }
        
        return false;
    }
    
    #endregion

    public static string TryGetAgressorName(Profile profile)
    {
        string nameKiller = "";
        AggressorStats agressorData = profile.EftStats.Aggressor;
        if (agressorData != null)
        {
                    
            if (((IProfileDataContainer)agressorData).ProfileId != profile.Id)
            {
                if (((IProfileDataContainer)agressorData).ProfileId == "66f3fad50ec64d74847d049d")
                {
                    nameKiller = LocalizationService.GetLocaleName(agressorData.Name, false);
                }
                else
                {
                    nameKiller = LocalizationService.GetCorrectedNickname(agressorData);
                }
            }
                    
            Logger.LogDebugWarning($"Agressor Name {nameKiller}\n");
            return nameKiller;
        }

        Logger.LogDebugWarning("Aggressor Data is null");
        return nameKiller;
    }
    
    public static string TryGetBodyPartKilled(Profile profile)
    {
        string BodyPart = "";
        AggressorStats agressorData = profile.EftStats.Aggressor;
        if (agressorData != null)
        {
            if (((IProfileDataContainer)agressorData).ProfileId != profile.Id)
            {
                BodyPart = agressorData.ColliderType.ToString();
            }
                    
            Logger.LogDebugWarning($"Body part {BodyPart}\n");
            return BodyPart;
        }

        Logger.LogDebugWarning("Aggressor Data is null");
        return BodyPart;
    }
    
    public static string TryGetCategoryKiller(Profile profile)
    {
        string CategoryKiller = "";
        AggressorStats agressorData = profile.EftStats.Aggressor;
        if (agressorData != null)
        {
            if (((IProfileDataContainer)agressorData).ProfileId != profile.Id)
            {
                CategoryKiller = agressorData.Category.ToString();
            }
                    
            Logger.LogDebugWarning($"Category killer {CategoryKiller}\n");
            return CategoryKiller;
        }

        Logger.LogDebugWarning("Aggressor Data is null");
        return CategoryKiller;
    }
}

