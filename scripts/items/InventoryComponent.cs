using System;
using System.Collections.Generic;
using Godot;

namespace Gravebound.Items;

[GlobalClass]
public partial class InventoryComponent : Node
{
    public sealed class InventoryState<T> where T : class
    {
        private readonly List<T?> _slots = new();
        private int _capacity;

        public int Capacity
        {
            get => _capacity;
            set
            {
                _capacity = Math.Max(0, value);
                EnsureSlots();
            }
        }

        public InventoryState(int capacity = 40)
        {
            _capacity = Math.Max(0, capacity);
            EnsureSlots();
        }

        public void EnsureSlots()
        {
            while (_slots.Count < _capacity)
            {
                _slots.Add(null);
            }
        }

        public T? GetItem(int slot)
        {
            EnsureSlots();
            if (slot >= 0 && slot < _slots.Count)
            {
                return _slots[slot];
            }
            return null;
        }

        public int FindFirstEmptySlot()
        {
            EnsureSlots();
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i] == null)
                {
                    return i;
                }
            }
            return -1;
        }

        public int TryAddItem(T? item)
        {
            if (item == null)
            {
                return -1;
            }

            int slot = FindFirstEmptySlot();
            if (slot == -1)
            {
                return -1;
            }

            _slots[slot] = item;
            return slot;
        }

        public bool SetItem(int slot, T? item)
        {
            EnsureSlots();
            if (slot < 0 || slot >= _slots.Count)
            {
                return false;
            }

            _slots[slot] = item;
            return true;
        }

        public T? RemoveItem(int slot)
        {
            EnsureSlots();
            if (slot >= 0 && slot < _slots.Count && _slots[slot] != null)
            {
                var removed = _slots[slot];
                _slots[slot] = null;
                return removed;
            }
            return null;
        }

        public IReadOnlyList<T?> Slots
        {
            get
            {
                EnsureSlots();
                return _slots;
            }
        }
    }

    [Signal]
    public delegate void ItemAddedEventHandler(ItemData item, int slot);

    [Signal]
    public delegate void ItemRemovedEventHandler(int slot);

    [Signal]
    public delegate void InventoryUpdatedEventHandler();

    [Signal]
    public delegate void GoldChangedEventHandler(int newGold);

    [Export]
    public int Gold { get; private set; } = 100;

    private readonly InventoryState<ItemData> _state = new(40);
    private readonly Godot.Collections.Array<ItemData?> _slots = new();

    [Export]
    public int Capacity
    {
        get => _state.Capacity;
        set
        {
            _state.Capacity = value;
            SyncGodotSlots();
        }
    }

    public void SetGold(int amount)
    {
        Gold = Math.Max(0, amount);
        EmitSignal(SignalName.GoldChanged, Gold);
    }

    public void AddGold(int amount)
    {
        if (amount <= 0) return;
        Gold += amount;
        EmitSignal(SignalName.GoldChanged, Gold);
    }

    public bool TrySpendGold(int amount)
    {
        if (amount < 0 || Gold < amount) return false;
        Gold -= amount;
        EmitSignal(SignalName.GoldChanged, Gold);
        return true;
    }

    public int CountItemById(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return 0;
        EnsureSlots();
        int count = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (GetItem(i)?.Id == itemId)
            {
                count++;
            }
        }
        return count;
    }

    public bool TryConsumeItemsById(string itemId, int amount)
    {
        if (amount <= 0) return true;
        if (string.IsNullOrEmpty(itemId) || CountItemById(itemId) < amount) return false;

        int remaining = amount;
        for (int i = 0; i < Capacity && remaining > 0; i++)
        {
            if (GetItem(i)?.Id == itemId)
            {
                _state.RemoveItem(i);
                remaining--;
                EmitSignal(SignalName.ItemRemoved, i);
            }
        }
        SyncGodotSlots();
        EmitSignal(SignalName.InventoryUpdated);
        return true;
    }

    public void ClearAll()
    {
        EnsureSlots();
        for (int i = 0; i < Capacity; i++)
        {
            _state.SetItem(i, null);
        }
        SyncGodotSlots();
        EmitSignal(SignalName.InventoryUpdated);
    }

    public override void _Ready()
    {
        EnsureSlots();
    }

    public void EnsureSlots()
    {
        _state.EnsureSlots();
        SyncGodotSlots();
    }

    private void SyncGodotSlots()
    {
        var stateSlots = _state.Slots;
        while (_slots.Count < stateSlots.Count)
        {
            _slots.Add(null);
        }
        for (int i = 0; i < stateSlots.Count; i++)
        {
            _slots[i] = stateSlots[i];
        }
    }

    public ItemData? GetItem(int slot)
    {
        return _state.GetItem(slot);
    }

    public int FindFirstEmptySlot()
    {
        return _state.FindFirstEmptySlot();
    }

    public bool TryAddItem(ItemData? item)
    {
        if (item == null)
        {
            return false;
        }

        int slot = _state.TryAddItem(item);
        if (slot == -1)
        {
            GD.Print($"[InventoryComponent] Inventory is full! Could not add {item.ItemName}");
            return false;
        }

        SyncGodotSlots();
        EmitSignal(SignalName.ItemAdded, item, slot);
        EmitSignal(SignalName.InventoryUpdated);
        GD.Print($"[InventoryComponent] Added {item.ItemName} to slot {slot}");
        return true;
    }

    public bool SetItem(int slot, ItemData? item)
    {
        if (!_state.SetItem(slot, item))
        {
            return false;
        }

        SyncGodotSlots();
        if (item != null)
        {
            EmitSignal(SignalName.ItemAdded, item, slot);
        }
        else
        {
            EmitSignal(SignalName.ItemRemoved, slot);
        }
        EmitSignal(SignalName.InventoryUpdated);
        return true;
    }

    public void RemoveItem(int slot)
    {
        var item = _state.RemoveItem(slot);
        if (item != null)
        {
            SyncGodotSlots();
            EmitSignal(SignalName.ItemRemoved, slot);
            EmitSignal(SignalName.InventoryUpdated);
            GD.Print($"[InventoryComponent] Removed {item.ItemName} from slot {slot}");
        }
    }

    public Godot.Collections.Array<ItemData?> GetSlots()
    {
        EnsureSlots();
        return _slots;
    }
}
