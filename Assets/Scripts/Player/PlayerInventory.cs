using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [SerializeField] private int bagSize = 6;
    [SerializeField] private GameObject[] carriedItemPrefabs;
    [SerializeField, Range(0f, 1f)] private float normalDropChance = 0.05f;
    [SerializeField, Range(0f, 1f)] private float rareDropChance = 0.25f;
    [SerializeField, Range(0f, 1f)] private float advancedDropChance = 0.4f;
    [SerializeField, Range(0f, 1f)] private float midDropChance = 0.3f;
    [SerializeField] private float dropRadius = 0.8f;
    private readonly List<WeaponData> weapons = new List<WeaponData>();
    private readonly List<WeaponData> storage = new List<WeaponData>();
    private readonly List<ConsumableData> consumables = new List<ConsumableData>();
    private readonly List<ConsumableData> storedConsumables = new List<ConsumableData>();
    private readonly List<string> bagSlotLayout = new List<string>();
    private readonly List<string> storageSlotLayout = new List<string>();
    private PlayerStats stats;
    public int BagSize => stats != null ? stats.BagSize : Mathf.Max(1, bagSize);
    public IReadOnlyList<WeaponData> Weapons => weapons;
    public IReadOnlyList<WeaponData> Storage => storage;
    public IReadOnlyList<ConsumableData> Consumables => consumables;
    public IReadOnlyList<ConsumableData> StoredConsumables => storedConsumables;
    public IReadOnlyList<string> BagSlotLayout => bagSlotLayout;
    public IReadOnlyList<string> StorageSlotLayout => storageSlotLayout;
    public int ItemCount => weapons.Count + consumables.Count;
    public event Action Changed;
    private void Awake() { stats = GetComponent<PlayerStats>(); }

    public static string GetSlotKey(WeaponData weapon)
    {
        if (weapon == null) return string.Empty;
        string id = !string.IsNullOrEmpty(weapon.WeaponId) ? weapon.WeaponId : weapon.name;
        return $"W:{id}:{(int)weapon.WeaponGrade}";
    }

    public static string GetSlotKey(ConsumableData item)
    {
        if (item == null) return string.Empty;
        string id = !string.IsNullOrEmpty(item.ItemId) ? item.ItemId : item.name;
        return $"C:{id}";
    }

    public bool TryGetSlotEntry(
        bool isStorage,
        int slotIndex,
        out WeaponData weapon,
        out ConsumableData consumable,
        out int firstIndex,
        out int count)
    {
        weapon = null;
        consumable = null;
        firstIndex = -1;
        count = 0;

        SyncSlotLayouts();
        List<string> layout = isStorage ? storageSlotLayout : bagSlotLayout;
        if (slotIndex < 0 || slotIndex >= layout.Count) return false;

        string key = layout[slotIndex];
        if (string.IsNullOrEmpty(key)) return false;

        if (key.StartsWith("W:", StringComparison.Ordinal))
        {
            List<WeaponData> list = isStorage ? storage : weapons;
            for (int i = 0; i < list.Count; i++)
            {
                if (GetSlotKey(list[i]) == key)
                {
                    if (firstIndex < 0)
                    {
                        firstIndex = i;
                        weapon = list[i];
                    }
                    count++;
                }
            }
            return count > 0;
        }

        List<ConsumableData> cList = isStorage ? storedConsumables : consumables;
        for (int i = 0; i < cList.Count; i++)
        {
            if (GetSlotKey(cList[i]) == key)
            {
                if (firstIndex < 0)
                {
                    firstIndex = i;
                    consumable = cList[i];
                }
                count++;
            }
        }
        return count > 0;
    }

    public int GetHighestOccupiedSlot(bool isStorage)
    {
        SyncSlotLayouts();
        List<string> layout = isStorage ? storageSlotLayout : bagSlotLayout;
        for (int i = layout.Count - 1; i >= 0; i--)
        {
            if (!string.IsNullOrEmpty(layout[i])) return i;
        }
        return -1;
    }

    public void SetWeapons(IEnumerable<WeaponData> data)
    {
        weapons.Clear();
        if (data != null) foreach (WeaponData weapon in data) if (weapon != null) weapons.Add(weapon);
        MoveOverflowToStorage();
    }

    public bool TryAddWeapon(WeaponData weapon)
    {
        var health = GetComponent<PlayerHealth>();
        if (weapon == null || ItemCount >= BagSize || (health != null && health.IsDead)) return false;
        weapons.Add(weapon);
        SyncSlotLayouts();
        Changed?.Invoke();
        return true;
    }

    public void SortWeapons(bool byGrade)
    {
        weapons.Sort((a, b) => byGrade ? CompareGrade(a, b) : CompareName(a, b));
        storage.Sort((a, b) => byGrade ? CompareGrade(a, b) : CompareName(a, b));
        consumables.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal));
        storedConsumables.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal));
        bagSlotLayout.Clear();
        storageSlotLayout.Clear();
        SyncSlotLayouts();
        Changed?.Invoke();
        PlayerRunSession session = GetComponent<PlayerRunSession>();
        if (session != null && session.State == PlayerRunState.Lobby && session.Progression != null)
        {
            SavePersistentWeapons(session.Progression);
        }
    }
    private static int CompareName(WeaponData a, WeaponData b)
    {
        int result = string.Compare(a.DisplayName,b.DisplayName,StringComparison.Ordinal);
        return result != 0 ? result : a.WeaponGrade.CompareTo(b.WeaponGrade);
    }
    private static int CompareGrade(WeaponData a, WeaponData b)
    {
        int result = a.WeaponGrade.CompareTo(b.WeaponGrade);
        return result != 0 ? result : CompareName(a,b);
    }

    public float GetDropChance(WeaponGrade grade)
    {
        switch (grade)
        {
            case WeaponGrade.Rare: return rareDropChance;
            case WeaponGrade.Legendary: return advancedDropChance;
            case WeaponGrade.Mid: return midDropChance;
            default: return normalDropChance;
        }
    }

    public List<WeaponData> DropWeaponsOnDeath(Func<float> roll = null)
    {
        var dropped = new List<WeaponData>();
        for (int i = weapons.Count - 1; i >= 0; i--)
        {
            WeaponData weapon = weapons[i];
            float chance = Mathf.Clamp01(GetDropChance(weapon.WeaponGrade));
            if (chance <= 0f || (chance < 1f && (roll != null ? roll() : UnityEngine.Random.value) >= chance)) continue;
            dropped.Add(weapon);
            weapons.RemoveAt(i);
            WorldPickup.SpawnWeapon(weapon, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * dropRadius);
        }
        SyncSlotLayouts();
        Changed?.Invoke();
        return dropped;
    }

    public void DropItemsOnDeath()
    {
        DropWeaponsOnDeath();
        if (carriedItemPrefabs == null) return;
        for (int i = 0; i < carriedItemPrefabs.Length && i < BagSize; i++)
        {
            GameObject prefab = carriedItemPrefabs[i];
            if (prefab == null) continue;
            DroppableItem item = prefab.GetComponent<DroppableItem>();
            float chance = item == null ? normalDropChance : item.ItemGrade == ItemGrade.Rare ? rareDropChance :
                item.ItemGrade == ItemGrade.Advanced ? advancedDropChance : item.ItemGrade == ItemGrade.Mid ? midDropChance : normalDropChance;
            if (UnityEngine.Random.value < chance) Instantiate(prefab, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * dropRadius, Quaternion.identity);
        }
    }

    public void LoadPersistentWeapons(PlayerProgression progression, IEnumerable<WeaponData> catalog, IEnumerable<ConsumableData> consumableCatalog = null)
    {
        var known = new Dictionary<string, WeaponData>();
        foreach (WeaponData weapon in catalog) if (weapon != null) known[weapon.WeaponId] = weapon;
        var knownConsumables = new Dictionary<string, ConsumableData>();
        if (consumableCatalog != null) foreach (ConsumableData item in consumableCatalog) if (item != null) knownConsumables[item.ItemId] = item;
        weapons.Clear(); storage.Clear(); consumables.Clear(); storedConsumables.Clear();
        bagSlotLayout.Clear(); storageSlotLayout.Clear();

        bool preserveSavedSlots = progression.Data.inventoryInitialized && progression.Data.layoutVersion >= 1;
        if (!progression.Data.inventoryInitialized)
        {
            if (known.TryGetValue("AK47", out WeaponData starterAk))
            {
                weapons.Add(starterAk);
                foreach (WeaponData weapon in known.Values)
                {
                    if (weapon != starterAk) storage.Add(weapon);
                }
                progression.Data.layoutVersion = 1;
            }
            else
            {
                foreach (WeaponData weapon in known.Values) weapons.Add(weapon);
            }
            foreach (ConsumableData item in knownConsumables.Values) consumables.Add(item);
            progression.Data.inventoryInitialized = true;
        }
        else
        {
            foreach (string id in progression.Data.weaponIds) if (known.TryGetValue(id, out WeaponData weapon)) weapons.Add(weapon);
            foreach (string id in progression.Data.storedWeaponIds) if (known.TryGetValue(id, out WeaponData weapon)) storage.Add(weapon);
            foreach (string id in progression.Data.consumableIds) if (knownConsumables.TryGetValue(id, out ConsumableData item)) consumables.Add(item);
            foreach (string id in progression.Data.storedConsumableIds) if (knownConsumables.TryGetValue(id, out ConsumableData item)) storedConsumables.Add(item);

            if (progression.Data.layoutVersion < 1 && known.ContainsKey("AK47"))
            {
                bool hasAkInBag = false;
                for (int i = weapons.Count - 1; i >= 0; i--)
                {
                    if (weapons[i].WeaponId == "AK47" && !hasAkInBag)
                    {
                        hasAkInBag = true;
                    }
                    else
                    {
                        storage.Add(weapons[i]);
                        weapons.RemoveAt(i);
                    }
                }

                if (!hasAkInBag)
                {
                    int akInStorage = storage.FindIndex(w => w.WeaponId == "AK47");
                    if (akInStorage >= 0)
                    {
                        weapons.Insert(0, storage[akInStorage]);
                        storage.RemoveAt(akInStorage);
                    }
                    else
                    {
                        weapons.Insert(0, known["AK47"]);
                    }
                }
                progression.Data.layoutVersion = 1;
            }
            else if (preserveSavedSlots)
            {
                if (progression.Data.bagSlotLayout != null) bagSlotLayout.AddRange(progression.Data.bagSlotLayout);
                if (progression.Data.storageSlotLayout != null) storageSlotLayout.AddRange(progression.Data.storageSlotLayout);
            }
        }
        MoveOverflowToStorage();
        ReorderBagWeaponsBySlotLayout();
        SyncSlotLayouts();
        Changed?.Invoke();
        SavePersistentWeapons(progression);
    }

    public void SavePersistentWeapons(PlayerProgression progression)
    {
        SyncSlotLayouts();
        progression.Data.weaponIds.Clear(); progression.Data.storedWeaponIds.Clear();
        progression.Data.consumableIds.Clear(); progression.Data.storedConsumableIds.Clear();
        progression.Data.bagSlotLayout.Clear(); progression.Data.storageSlotLayout.Clear();
        foreach (WeaponData weapon in weapons) progression.Data.weaponIds.Add(weapon.WeaponId);
        foreach (WeaponData weapon in storage) progression.Data.storedWeaponIds.Add(weapon.WeaponId);
        foreach (ConsumableData item in consumables) progression.Data.consumableIds.Add(item.ItemId);
        foreach (ConsumableData item in storedConsumables) progression.Data.storedConsumableIds.Add(item.ItemId);
        progression.Data.bagSlotLayout.AddRange(bagSlotLayout);
        progression.Data.storageSlotLayout.AddRange(storageSlotLayout);
        progression.Save();
    }

    public void MoveOverflowToStorage()
    {
        while (ItemCount > BagSize && consumables.Count > 0) { storedConsumables.Add(consumables[consumables.Count - 1]); consumables.RemoveAt(consumables.Count - 1); }
        while (ItemCount > BagSize) { storage.Add(weapons[weapons.Count - 1]); weapons.RemoveAt(weapons.Count - 1); }
        SyncSlotLayouts();
        Changed?.Invoke();
    }

    public bool Transfer(int index, bool fromStorage)
    {
        PlayerRunSession session = GetComponent<PlayerRunSession>();
        if (session == null || session.State != PlayerRunState.Lobby) return false;
        List<WeaponData> source = fromStorage ? storage : weapons;
        List<WeaponData> destination = fromStorage ? weapons : storage;
        if (index < 0 || index >= source.Count || (fromStorage && ItemCount >= BagSize)) return false;
        destination.Add(source[index]); source.RemoveAt(index);
        SyncSlotLayouts();
        Changed?.Invoke();
        SavePersistentWeapons(session.Progression);
        return true;
    }

    public bool TryAddConsumable(ConsumableData item)
    {
        var health = GetComponent<PlayerHealth>();
        if (item == null || ItemCount >= BagSize || (health != null && health.IsDead)) return false;
        consumables.Add(item);
        SyncSlotLayouts();
        Changed?.Invoke();
        return true;
    }

    public bool UseConsumable(int index)
    {
        PlayerRunSession session = GetComponent<PlayerRunSession>();
        if (session == null || session.State != PlayerRunState.Running || index < 0 || index >= consumables.Count) return false;
        ConsumableData item = consumables[index];
        if (item.Effect == ConsumableEffect.Heal)
        {
            var health = GetComponent<PlayerHealth>();
            if (health == null || health.IsDead || health.CurrentHealth >= health.MaxHealth) return false;
            health.Heal(item.Amount);
        }
        else
        {
            var mana = GetComponent<PlayerMana>();
            if (mana == null || !mana.RestoreMana(item.Amount)) return false;
        }
        consumables.RemoveAt(index);
        SyncSlotLayouts();
        Changed?.Invoke();
        return true;
    }

    public bool TransferConsumable(int index, bool fromStorage)
    {
        PlayerRunSession session = GetComponent<PlayerRunSession>();
        if (session == null || session.State != PlayerRunState.Lobby) return false;
        var source = fromStorage ? storedConsumables : consumables;
        var destination = fromStorage ? consumables : storedConsumables;
        if (index < 0 || index >= source.Count || (fromStorage && ItemCount >= BagSize)) return false;
        destination.Add(source[index]); source.RemoveAt(index);
        SyncSlotLayouts();
        Changed?.Invoke();
        SavePersistentWeapons(session.Progression);
        return true;
    }

    public bool TryMoveSlot(bool isStorage, int fromSlot, int toSlot)
    {
        PlayerRunSession session = GetComponent<PlayerRunSession>();
        if (session != null && session.State == PlayerRunState.Dead) return false;
        if (isStorage && session != null && session.State != PlayerRunState.Lobby) return false;

        SyncSlotLayouts();
        List<string> layout = isStorage ? storageSlotLayout : bagSlotLayout;
        if (fromSlot < 0 || fromSlot >= layout.Count || toSlot < 0 || fromSlot == toSlot) return false;
        if (!isStorage && toSlot >= BagSize) return false;

        string fromKey = layout[fromSlot];
        if (string.IsNullOrEmpty(fromKey)) return false;

        EnsureLayoutLength(layout, toSlot + 1);
        layout[fromSlot] = layout[toSlot];
        layout[toSlot] = fromKey;

        if (!isStorage) ReorderBagWeaponsBySlotLayout();
        SyncSlotLayouts();
        Changed?.Invoke();
        if (session != null && session.State == PlayerRunState.Lobby && session.Progression != null)
        {
            SavePersistentWeapons(session.Progression);
        }
        return true;
    }

    public bool TryTransferToSlot(bool fromStorage, int fromSlot, int toSlot)
    {
        PlayerRunSession session = GetComponent<PlayerRunSession>();
        if (session == null || session.State != PlayerRunState.Lobby) return false;

        SyncSlotLayouts();
        List<string> srcLayout = fromStorage ? storageSlotLayout : bagSlotLayout;
        List<string> dstLayout = fromStorage ? bagSlotLayout : storageSlotLayout;
        if (fromSlot < 0 || fromSlot >= srcLayout.Count || toSlot < 0) return false;
        if (fromStorage && toSlot >= BagSize) return false;

        string srcKey = srcLayout[fromSlot];
        if (string.IsNullOrEmpty(srcKey)) return false;

        int srcCount = CountKey(srcKey, fromStorage);
        if (srcCount <= 0) return false;

        EnsureLayoutLength(dstLayout, toSlot + 1);
        string dstKey = dstLayout[toSlot];

        if (string.IsNullOrEmpty(dstKey))
        {
            if (fromStorage)
            {
                if (ItemCount >= BagSize) return false;
                MoveKeyInstances(srcKey, fromStorage: true, maxToMove: 1);
                if (srcCount <= 1) srcLayout[fromSlot] = string.Empty;
                PlaceOrReplaceAtSlot(dstLayout, toSlot, srcKey, BagSize);
            }
            else
            {
                MoveKeyInstances(srcKey, fromStorage: false, maxToMove: int.MaxValue);
                srcLayout[fromSlot] = string.Empty;
                PlaceOrReplaceAtSlot(dstLayout, toSlot, srcKey, 0);
            }
        }
        else if (dstKey == srcKey)
        {
            if (fromStorage)
            {
                if (ItemCount >= BagSize) return false;
                MoveKeyInstances(srcKey, fromStorage: true, maxToMove: 1);
                if (srcCount <= 1) srcLayout[fromSlot] = string.Empty;
            }
            else
            {
                MoveKeyInstances(srcKey, fromStorage: false, maxToMove: int.MaxValue);
                srcLayout[fromSlot] = string.Empty;
            }
        }
        else
        {
            int dstCount = CountKey(dstKey, !fromStorage);
            if (dstCount <= 0) return false;

            if (fromStorage)
            {
                if (ItemCount - dstCount + 1 > BagSize) return false;
                MoveKeyInstances(srcKey, fromStorage: true, maxToMove: 1);
                MoveKeyInstances(dstKey, fromStorage: false, maxToMove: dstCount);
                PlaceOrReplaceAtSlot(dstLayout, toSlot, srcKey, BagSize);
                if (srcCount <= 1)
                {
                    if (srcLayout.IndexOf(dstKey) < 0) srcLayout[fromSlot] = dstKey;
                    else srcLayout[fromSlot] = string.Empty;
                }
            }
            else
            {
                if (ItemCount - srcCount + 1 > BagSize) return false;
                MoveKeyInstances(srcKey, fromStorage: false, maxToMove: srcCount);
                MoveKeyInstances(dstKey, fromStorage: true, maxToMove: 1);
                PlaceOrReplaceAtSlot(srcLayout, fromSlot, dstKey, BagSize);
                if (dstCount <= 1)
                {
                    if (dstLayout.IndexOf(srcKey) < 0) dstLayout[toSlot] = srcKey;
                    else dstLayout[toSlot] = string.Empty;
                }
            }
        }

        ReorderBagWeaponsBySlotLayout();
        SyncSlotLayouts();
        Changed?.Invoke();
        SavePersistentWeapons(session.Progression);
        return true;
    }

    private void SyncSlotLayouts()
    {
        SyncContainerLayout(bagSlotLayout, weapons, consumables, BagSize, BagSize);
        SyncContainerLayout(storageSlotLayout, storage, storedConsumables, 0, -1);
    }

    private static void SyncContainerLayout(
        List<string> layout,
        List<WeaponData> weaponList,
        List<ConsumableData> consumableList,
        int minSlots,
        int maxSlots)
    {
        var presentOrder = new List<string>();
        var presentSet = new HashSet<string>();
        for (int i = 0; i < weaponList.Count; i++)
        {
            string k = GetSlotKey(weaponList[i]);
            if (!string.IsNullOrEmpty(k) && presentSet.Add(k)) presentOrder.Add(k);
        }
        for (int i = 0; i < consumableList.Count; i++)
        {
            string k = GetSlotKey(consumableList[i]);
            if (!string.IsNullOrEmpty(k) && presentSet.Add(k)) presentOrder.Add(k);
        }

        var placed = new HashSet<string>();
        for (int i = 0; i < layout.Count; i++)
        {
            if (maxSlots > 0 && i >= maxSlots)
            {
                layout[i] = string.Empty;
                continue;
            }
            string k = layout[i];
            if (!string.IsNullOrEmpty(k) && presentSet.Contains(k) && placed.Add(k)) continue;
            layout[i] = string.Empty;
        }

        EnsureLayoutLength(layout, minSlots);

        for (int i = 0; i < presentOrder.Count; i++)
        {
            string key = presentOrder[i];
            if (placed.Contains(key)) continue;

            int limit = maxSlots > 0 ? Mathf.Min(maxSlots, layout.Count) : layout.Count;
            int freeSlot = -1;
            for (int s = 0; s < limit; s++)
            {
                if (string.IsNullOrEmpty(layout[s])) { freeSlot = s; break; }
            }
            if (freeSlot >= 0) layout[freeSlot] = key;
            else layout.Add(key);
        }

        TrimTrailingEmptySlots(layout, minSlots);
    }

    private void ReorderBagWeaponsBySlotLayout()
    {
        if (weapons.Count <= 1 || bagSlotLayout.Count == 0) return;

        var reordered = new List<WeaponData>(weapons.Count);
        var used = new bool[weapons.Count];
        for (int s = 0; s < bagSlotLayout.Count; s++)
        {
            string key = bagSlotLayout[s];
            if (string.IsNullOrEmpty(key) || !key.StartsWith("W:", StringComparison.Ordinal)) continue;
            for (int i = 0; i < weapons.Count; i++)
            {
                if (!used[i] && GetSlotKey(weapons[i]) == key)
                {
                    reordered.Add(weapons[i]);
                    used[i] = true;
                }
            }
        }
        for (int i = 0; i < weapons.Count; i++)
        {
            if (!used[i]) reordered.Add(weapons[i]);
        }

        weapons.Clear();
        weapons.AddRange(reordered);
    }

    private int CountKey(string key, bool inStorage)
    {
        int count = 0;
        if (key.StartsWith("W:", StringComparison.Ordinal))
        {
            List<WeaponData> list = inStorage ? storage : weapons;
            for (int i = 0; i < list.Count; i++) if (GetSlotKey(list[i]) == key) count++;
        }
        else
        {
            List<ConsumableData> list = inStorage ? storedConsumables : consumables;
            for (int i = 0; i < list.Count; i++) if (GetSlotKey(list[i]) == key) count++;
        }
        return count;
    }

    private int MoveKeyInstances(string key, bool fromStorage, int maxToMove)
    {
        int moved = 0;
        if (key.StartsWith("W:", StringComparison.Ordinal))
        {
            List<WeaponData> src = fromStorage ? storage : weapons;
            List<WeaponData> dst = fromStorage ? weapons : storage;
            for (int i = src.Count - 1; i >= 0 && moved < maxToMove; i--)
            {
                if (GetSlotKey(src[i]) == key)
                {
                    dst.Add(src[i]);
                    src.RemoveAt(i);
                    moved++;
                }
            }
        }
        else
        {
            List<ConsumableData> src = fromStorage ? storedConsumables : consumables;
            List<ConsumableData> dst = fromStorage ? consumables : storedConsumables;
            for (int i = src.Count - 1; i >= 0 && moved < maxToMove; i--)
            {
                if (GetSlotKey(src[i]) == key)
                {
                    dst.Add(src[i]);
                    src.RemoveAt(i);
                    moved++;
                }
            }
        }
        return moved;
    }

    private static void ClearKeyFromLayout(List<string> layout, string key)
    {
        for (int i = 0; i < layout.Count; i++)
        {
            if (layout[i] == key) layout[i] = string.Empty;
        }
    }

    private static void EnsureLayoutLength(List<string> layout, int targetLength)
    {
        while (layout.Count < targetLength) layout.Add(string.Empty);
    }

    private static void TrimTrailingEmptySlots(List<string> layout, int minSlots)
    {
        while (layout.Count > minSlots && string.IsNullOrEmpty(layout[layout.Count - 1]))
        {
            layout.RemoveAt(layout.Count - 1);
        }
    }

    private static void PlaceOrReplaceAtSlot(List<string> layout, int slotIndex, string key, int minSlots)
    {
        ClearKeyFromLayout(layout, key);
        EnsureLayoutLength(layout, Mathf.Max(minSlots, slotIndex + 1));
        layout[slotIndex] = key;
    }
}
