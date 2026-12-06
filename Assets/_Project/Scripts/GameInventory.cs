using System;
using System.Collections.Generic;
using UnityEngine;

public enum MaterialType
{
    Charcoal,
    FilterCloth,
    WaterPipe,
    Lamp,
    Wiring,
    Compressor,
    EngineParts,
    Fuel
}

public enum RaidResult { None, Extracted, Died }

public static class ItemInfo
{
    public static string GetName(MaterialType t)
    {
        switch (t)
        {
            case MaterialType.Charcoal:    return "Activated Charcoal";
            case MaterialType.FilterCloth: return "Micro-Filter Cloth";
            case MaterialType.WaterPipe:   return "PVC Water Pipe";
            case MaterialType.Lamp:        return "Industrial Work Lamp";
            case MaterialType.Wiring:      return "Wiring";
            case MaterialType.Compressor:  return "Compressor";
            case MaterialType.EngineParts: return "Engine Parts";
            case MaterialType.Fuel:        return "Fuel";
            default:                       return t.ToString();
        }
    }

    public static int GetSellPrice(MaterialType t)
    {
        switch (t)
        {
            case MaterialType.Charcoal:    return 17500;
            case MaterialType.FilterCloth: return 20000;
            case MaterialType.WaterPipe:   return 25000;
            case MaterialType.Lamp:        return 12500;
            case MaterialType.Wiring:      return 30000;
            case MaterialType.Compressor:  return 90000;
            case MaterialType.EngineParts: return 110000;
            case MaterialType.Fuel:        return 40000;
            default:                       return 10000;
        }
    }

    public static int GetBuyPrice(MaterialType t) => GetSellPrice(t) * 2;
}

public class GameInventory : MonoBehaviour
{
    public static GameInventory Instance { get; private set; }

    private Dictionary<MaterialType, int> stash = new Dictionary<MaterialType, int>();
    private Dictionary<MaterialType, int> raidBackpack = new Dictionary<MaterialType, int>();
    private Dictionary<MaterialType, int> lastRaidItems = new Dictionary<MaterialType, int>();

    public int Currency { get; private set; } = 1000000;

    public bool IsFiltrationBuilt { get; private set; }
    public bool IsLampBuilt { get; private set; }

    public string EquippedScopeName { get; private set; } = "Iron Sight";
    public float EquippedScopeMultiplier { get; private set; } = 1.0f;

    public bool HasEquippedHelmet { get; private set; } = false;
    public float EquippedHelmetSaveChance { get; private set; } = 0.45f;

    public bool HasEquippedBodyArmor { get; private set; } = false;
    public float EquippedBodyArmorReduction { get; private set; } = 0.40f;

    public RaidResult LastRaidResult { get; private set; } = RaidResult.None;

    public int BackpackCapacity = 10;

    public string CurrentSeed { get; private set; } = "SEC11-1042";

    public event Action OnChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        foreach (MaterialType type in Enum.GetValues(typeof(MaterialType)))
        {
            stash[type] = 0;
            raidBackpack[type] = 0;
            lastRaidItems[type] = 0;
        }
    }

    public static GameInventory EnsureExists()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("GameInventoryManager");
        return go.AddComponent<GameInventory>();
    }

    public void SetSeed(string newSeed)
    {
        CurrentSeed = string.IsNullOrWhiteSpace(newSeed) ? "SEC11-0001" : newSeed.Trim().ToUpper();
    }

    public void GenerateRandomSeed()
    {
        CurrentSeed = $"SEC11-{UnityEngine.Random.Range(1000, 9999)}";
    }

    public int GetSeedHash()
    {
        return string.IsNullOrEmpty(CurrentSeed) ? 11042 : CurrentSeed.GetHashCode();
    }

    public bool TrySpendMoney(int amount)
    {
        if (amount < 0 || Currency < amount) return false;
        Currency -= amount;
        OnChanged?.Invoke();
        return true;
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0) return;
        Currency += amount;
        OnChanged?.Invoke();
    }

    public void AddStashItem(MaterialType type, int amount = 1)
    {
        if (amount <= 0) return;
        stash[type] += amount;
        OnChanged?.Invoke();
    }

    public bool TryTakeFromStash(MaterialType type, int amount = 1)
    {
        if (amount <= 0 || stash[type] < amount) return false;
        stash[type] -= amount;
        OnChanged?.Invoke();
        return true;
    }

    public bool TrySellFromStash(MaterialType type, int amount = 1)
    {
        if (amount <= 0 || stash[type] < amount) return false;
        stash[type] -= amount;
        Currency += ItemInfo.GetSellPrice(type) * amount;
        OnChanged?.Invoke();
        return true;
    }

    public bool TryBuyToStash(MaterialType type, int amount = 1)
    {
        if (amount <= 0) return false;
        int cost = ItemInfo.GetBuyPrice(type) * amount;
        if (Currency < cost) return false;
        Currency -= cost;
        stash[type] += amount;
        OnChanged?.Invoke();
        return true;
    }

    public void EquipScope(string scopeName, float multiplier)
    {
        EquippedScopeName = scopeName;
        EquippedScopeMultiplier = Mathf.Max(1.0f, multiplier);
        OnChanged?.Invoke();
    }

    public void EquipHelmetGear(float saveChance)
    {
        HasEquippedHelmet = true;
        EquippedHelmetSaveChance = Mathf.Clamp01(saveChance);
        OnChanged?.Invoke();
    }

    public void EquipBodyArmorGear(float reduction)
    {
        HasEquippedBodyArmor = true;
        EquippedBodyArmorReduction = Mathf.Clamp(reduction, 0f, 0.9f);
        OnChanged?.Invoke();
    }

    public void ActivateBaseMaterialCheat()
    {
        foreach (MaterialType type in Enum.GetValues(typeof(MaterialType)))
        {
            if (stash[type] < 1)
                stash[type] = 1;
            else
                stash[type] += 1;
        }
        OnChanged?.Invoke();
        Debug.Log("[CHEAT] Granted +1 of all materials.");
    }

    public void AddRaidLoot(MaterialType type, int amount = 1)
    {
        if (amount <= 0) return;
        raidBackpack[type] += amount;
        OnChanged?.Invoke();
    }

    public bool TryAddRaidLoot(MaterialType type, int amount = 1)
    {
        if (amount <= 0 || !CanCarry(amount)) return false;
        AddRaidLoot(type, amount);
        return true;
    }

    public int GetBackpackTotal()
    {
        int total = 0;
        foreach (var kv in raidBackpack) total += kv.Value;
        return total;
    }

    public bool CanCarry(int amount = 1) => GetBackpackTotal() + amount <= BackpackCapacity;

    public void SecureRaidLootToStash()
    {
        foreach (MaterialType type in Enum.GetValues(typeof(MaterialType)))
        {
            lastRaidItems[type] = raidBackpack[type];
            stash[type] += raidBackpack[type];
            raidBackpack[type] = 0;
        }
        LastRaidResult = RaidResult.Extracted;
        OnChanged?.Invoke();
    }

    public void LoseRaidLootOnDeath()
    {
        foreach (MaterialType type in Enum.GetValues(typeof(MaterialType)))
        {
            lastRaidItems[type] = raidBackpack[type];
            raidBackpack[type] = 0;
        }
        LastRaidResult = RaidResult.Died;
        OnChanged?.Invoke();
    }

    public int GetStashCount(MaterialType type) => stash[type];
    public int GetBackpackCount(MaterialType type) => raidBackpack[type];
    public int GetLastRaidCount(MaterialType type) => lastRaidItems[type];

    public void ClearRaidSummary()
    {
        foreach (MaterialType type in Enum.GetValues(typeof(MaterialType)))
            lastRaidItems[type] = 0;
        LastRaidResult = RaidResult.None;
    }

    public bool CanCraftWaterFiltration()
    {
        if (IsFiltrationBuilt) return false;
        return stash[MaterialType.Charcoal] >= 1 &&
               stash[MaterialType.FilterCloth] >= 1 &&
               stash[MaterialType.WaterPipe] >= 1;
    }

    public bool TryCraftWaterFiltration()
    {
        if (!CanCraftWaterFiltration()) return false;

        stash[MaterialType.Charcoal] -= 1;
        stash[MaterialType.FilterCloth] -= 1;
        stash[MaterialType.WaterPipe] -= 1;
        IsFiltrationBuilt = true;
        OnChanged?.Invoke();
        return true;
    }

    public bool CanCraftLamp()
    {
        if (IsLampBuilt) return false;
        return stash[MaterialType.Lamp] >= 1;
    }

    public bool TryCraftLamp()
    {
        if (!CanCraftLamp()) return false;

        stash[MaterialType.Lamp] -= 1;
        IsLampBuilt = true;
        OnChanged?.Invoke();
        return true;
    }
}