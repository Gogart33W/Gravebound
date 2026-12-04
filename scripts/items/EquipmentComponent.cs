using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.Items;

[GlobalClass]
public partial class EquipmentComponent : Node
{
    public sealed class EquipmentState<T> where T : class
    {
        private readonly Dictionary<int, T> _equipped = new();
        private readonly Func<T, ItemType> _getType;
        private readonly Func<T, string, float> _getStat;

        public EquipmentState(Func<T, ItemType> getType, Func<T, string, float> getStat)
        {
            _getType = getType ?? throw new ArgumentNullException(nameof(getType));
            _getStat = getStat ?? throw new ArgumentNullException(nameof(getStat));
        }

        public T? GetEquipped(EquipmentSlot slot)
        {
            return _equipped.TryGetValue((int)slot, out var item) ? item : null;
        }

        public T? GetEquipped(ItemType slot)
        {
            return _equipped.TryGetValue((int)slot, out var item) ? item : null;
        }

        public static bool IsItemCompatibleWithSlot(ItemType itemType, EquipmentSlot slot)
        {
            if (itemType == ItemType.Consumable)
            {
                return false;
            }

            if (slot == EquipmentSlot.Ring1 || slot == EquipmentSlot.Ring2)
            {
                return itemType == ItemType.Ring || itemType == ItemType.Ring2;
            }

            return (int)itemType == (int)slot;
        }

        public bool Equip(T? item, out T? previousItem)
        {
            return Equip(item, out previousItem, out _);
        }

        public bool Equip(T? item, out T? previousItem, out int equippedSlotKey)
        {
            previousItem = null;
            equippedSlotKey = -1;
            if (item == null)
            {
                return false;
            }

            ItemType type = _getType(item);
            if (type == ItemType.Consumable)
            {
                return false;
            }

            int slotKey;
            if (type == ItemType.Ring || type == ItemType.Ring2)
            {
                if (!_equipped.ContainsKey((int)EquipmentSlot.Ring1))
                {
                    slotKey = (int)EquipmentSlot.Ring1;
                }
                else if (!_equipped.ContainsKey((int)EquipmentSlot.Ring2))
                {
                    slotKey = (int)EquipmentSlot.Ring2;
                }
                else
                {
                    slotKey = (int)EquipmentSlot.Ring1;
                }
            }
            else
            {
                slotKey = (int)type;
            }

            if (_equipped.TryGetValue(slotKey, out var oldItem))
            {
                previousItem = oldItem;
            }

            _equipped[slotKey] = item;
            equippedSlotKey = slotKey;
            return true;
        }

        public bool EquipToSlot(EquipmentSlot slot, T? item, out T? previousItem)
        {
            previousItem = null;
            if (item == null)
            {
                return false;
            }

            ItemType type = _getType(item);
            if (!IsItemCompatibleWithSlot(type, slot))
            {
                return false;
            }

            int slotKey = (int)slot;
            if (_equipped.TryGetValue(slotKey, out var oldItem))
            {
                previousItem = oldItem;
            }

            _equipped[slotKey] = item;
            return true;
        }

        public T? Unequip(EquipmentSlot slot)
        {
            int slotKey = (int)slot;
            if (_equipped.TryGetValue(slotKey, out var item))
            {
                _equipped.Remove(slotKey);
                return item;
            }
            return null;
        }

        public T? Unequip(ItemType slot)
        {
            return Unequip((EquipmentSlot)(int)slot);
        }

        public float GetTotalStatModifier(string statKey)
        {
            if (string.IsNullOrEmpty(statKey))
            {
                return 0.0f;
            }

            float total = 0.0f;
            foreach (var item in _equipped.Values)
            {
                total += _getStat(item, statKey);
            }
            return total;
        }

        public IReadOnlyDictionary<int, T> AllEquipped => _equipped;
    }

    [Signal]
    public delegate void ItemEquippedEventHandler(int slotType, ItemData item);

    [Signal]
    public delegate void ItemUnequippedEventHandler(int slotType);

    [Signal]
    public delegate void EquipmentUpdatedEventHandler();

    private readonly EquipmentState<ItemData> _state = new(
        item => item.Type,
        (item, key) => (item.StatModifiers != null && item.StatModifiers.TryGetValue(key, out float val)) ? val : 0.0f);

    private readonly Godot.Collections.Dictionary<int, ItemData> _equipped = new();

    public ItemData? GetEquipped(EquipmentSlot slot)
    {
        return _state.GetEquipped(slot);
    }

    public ItemData? GetEquipped(ItemType slot)
    {
        return _state.GetEquipped(slot);
    }

    public bool Equip(ItemData? item, out ItemData? previousItem)
    {
        previousItem = null;
        if (item == null)
        {
            return false;
        }

        if (!_state.Equip(item, out previousItem, out int slotKey))
        {
            GD.Print($"[EquipmentComponent] Cannot equip consumable: {item.ItemName}");
            return false;
        }

        if (previousItem != null)
        {
            EmitSignal(SignalName.ItemUnequipped, slotKey);
        }

        _equipped[slotKey] = item;
        EmitSignal(SignalName.ItemEquipped, slotKey, item);
        EmitSignal(SignalName.EquipmentUpdated);
        GD.Print($"[EquipmentComponent] Equipped {item.ItemName} in slot {(EquipmentSlot)slotKey}");
        return true;
    }

    public bool Equip(ItemData? item)
    {
        return Equip(item, out _);
    }

    public bool EquipToSlot(int slotKey, ItemData? item, out ItemData? previousItem)
    {
        previousItem = null;
        if (item == null || !Enum.IsDefined(typeof(EquipmentSlot), slotKey))
        {
            return false;
        }

        var slot = (EquipmentSlot)slotKey;
        if (!_state.EquipToSlot(slot, item, out previousItem))
        {
            return false;
        }

        if (previousItem != null)
        {
            EmitSignal(SignalName.ItemUnequipped, slotKey);
        }

        _equipped[slotKey] = item;
        EmitSignal(SignalName.ItemEquipped, slotKey, item);
        EmitSignal(SignalName.EquipmentUpdated);
        return true;
    }

    public bool EquipToSlot(int slotKey, ItemData? item)
    {
        return EquipToSlot(slotKey, item, out _);
    }

    public ItemData? Unequip(EquipmentSlot slot)
    {
        var item = _state.Unequip(slot);
        if (item != null)
        {
            int slotKey = (int)slot;
            _equipped.Remove(slotKey);
            EmitSignal(SignalName.ItemUnequipped, slotKey);
            EmitSignal(SignalName.EquipmentUpdated);
            GD.Print($"[EquipmentComponent] Unequipped {item.ItemName} from slot {slot}");
            return item;
        }
        return null;
    }

    public ItemData? Unequip(ItemType slot)
    {
        return Unequip((EquipmentSlot)(int)slot);
    }

    public float GetTotalStatModifier(string statKey)
    {
        return _state.GetTotalStatModifier(statKey);
    }

    public Godot.Collections.Dictionary<int, ItemData> GetAllEquipped() => _equipped;

    public void ClearAll()
    {
        var keys = new List<int>(_equipped.Keys);
        foreach (int slotKey in keys)
        {
            _state.Unequip((EquipmentSlot)slotKey);
            _equipped.Remove(slotKey);
            EmitSignal(SignalName.ItemUnequipped, slotKey);
        }
        if (keys.Count > 0)
        {
            EmitSignal(SignalName.EquipmentUpdated);
        }
    }
}
