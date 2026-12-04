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

        public T? GetEquipped(ItemType slot)
        {
            return _equipped.TryGetValue((int)slot, out var item) ? item : null;
        }

        public bool Equip(T? item, out T? previousItem)
        {
            previousItem = null;
            if (item == null)
            {
                return false;
            }

            ItemType type = _getType(item);
            if (type == ItemType.Consumable)
            {
                return false;
            }

            int slotKey = (int)type;
            if (_equipped.TryGetValue(slotKey, out var oldItem))
            {
                previousItem = oldItem;
            }

            _equipped[slotKey] = item;
            return true;
        }

        public T? Unequip(ItemType slot)
        {
            int slotKey = (int)slot;
            if (_equipped.TryGetValue(slotKey, out var item))
            {
                _equipped.Remove(slotKey);
                return item;
            }
            return null;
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

        if (!_state.Equip(item, out previousItem))
        {
            GD.Print($"[EquipmentComponent] Cannot equip consumable: {item.ItemName}");
            return false;
        }

        int slotKey = (int)item.Type;
        if (previousItem != null)
        {
            EmitSignal(SignalName.ItemUnequipped, slotKey);
        }

        _equipped[slotKey] = item;
        EmitSignal(SignalName.ItemEquipped, slotKey, item);
        EmitSignal(SignalName.EquipmentUpdated);
        GD.Print($"[EquipmentComponent] Equipped {item.ItemName} in slot {item.Type}");
        return true;
    }

    public bool Equip(ItemData? item)
    {
        return Equip(item, out _);
    }

    public ItemData? Unequip(ItemType slot)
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
            _state.Unequip((ItemType)slotKey);
            _equipped.Remove(slotKey);
            EmitSignal(SignalName.ItemUnequipped, slotKey);
        }
        if (keys.Count > 0)
        {
            EmitSignal(SignalName.EquipmentUpdated);
        }
    }
}
