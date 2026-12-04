using System.Collections.Generic;
using Gravebound.Items;
using Xunit;

namespace Gravebound.Tests;

public class InventoryAndEquipmentTests
{
    private sealed record TestItem(string Name, ItemType Type, Dictionary<string, float> Stats);

    private static EquipmentComponent.EquipmentState<TestItem> CreateEquipment()
    {
        return new EquipmentComponent.EquipmentState<TestItem>(
            item => item.Type,
            (item, key) => item.Stats.TryGetValue(key, out float val) ? val : 0.0f);
    }

    [Fact]
    public void Inventory_TryAddItem_FillsSequentiallyAndRejectsWhenFull()
    {
        var inv = new InventoryComponent.InventoryState<TestItem>(capacity: 2);
        var sword = new TestItem("Rusty Sword", ItemType.MainHand, new());
        var shield = new TestItem("Wooden Shield", ItemType.OffHand, new());
        var helm = new TestItem("Knight Helm", ItemType.Helmet, new());

        Assert.Equal(0, inv.TryAddItem(sword));
        Assert.Equal(1, inv.TryAddItem(shield));
        Assert.Equal(-1, inv.TryAddItem(helm));
        Assert.Equal(-1, inv.FindFirstEmptySlot());
    }

    [Fact]
    public void Inventory_RemoveItem_FreesSlotForReuse()
    {
        var inv = new InventoryComponent.InventoryState<TestItem>(capacity: 2);
        var a = new TestItem("A", ItemType.MainHand, new());
        var b = new TestItem("B", ItemType.OffHand, new());
        var c = new TestItem("C", ItemType.Helmet, new());

        inv.TryAddItem(a);
        inv.TryAddItem(b);
        var removed = inv.RemoveItem(0);

        Assert.Same(a, removed);
        Assert.Null(inv.GetItem(0));
        Assert.Equal(0, inv.TryAddItem(c));
        Assert.Same(c, inv.GetItem(0));
    }

    [Fact]
    public void Inventory_SetItem_OutOfBoundsAndNull_HandledSafely()
    {
        var inv = new InventoryComponent.InventoryState<TestItem>(capacity: 3);
        var item = new TestItem("Sword", ItemType.MainHand, new());

        Assert.False(inv.SetItem(-1, item));
        Assert.False(inv.SetItem(3, item));
        Assert.Equal(-1, inv.TryAddItem(null));
    }

    [Fact]
    public void Equipment_EquipConsumable_IsRejected()
    {
        var equip = CreateEquipment();
        var potion = new TestItem("Health Draught", ItemType.Consumable, new() { ["heal_amount"] = 50.0f });

        Assert.False(equip.Equip(potion, out var prev));
        Assert.Null(prev);
        Assert.Null(equip.GetEquipped(ItemType.Consumable));
    }

    [Fact]
    public void Equipment_EquipSameSlot_SwapsAndReturnsPreviousItem()
    {
        var equip = CreateEquipment();
        var rusty = new TestItem("Rusty Sword", ItemType.MainHand, new() { ["attack_power"] = 5.0f });
        var obsidian = new TestItem("Obsidian Blade", ItemType.MainHand, new() { ["attack_power"] = 20.0f });

        Assert.True(equip.Equip(rusty, out var prev1));
        Assert.Null(prev1);

        Assert.True(equip.Equip(obsidian, out var prev2));
        Assert.Same(rusty, prev2);
        Assert.Same(obsidian, equip.GetEquipped(ItemType.MainHand));
        Assert.Equal(20.0f, equip.GetTotalStatModifier("attack_power"), 3);
    }

    [Fact]
    public void Equipment_GetTotalStatModifier_SumsAcrossSlotsIncludingArmor()
    {
        var equip = CreateEquipment();
        var armor = new TestItem("Steel Plate", ItemType.BodyArmor, new() { ["armor"] = 35.0f, ["max_health"] = 50.0f });
        var helm = new TestItem("Knight Helm", ItemType.Helmet, new() { ["armor"] = 15.0f });
        var boots = new TestItem("Steel Greaves", ItemType.Boots, new() { ["armor"] = 10.0f, ["move_speed"] = 0.5f });

        equip.Equip(armor, out _);
        equip.Equip(helm, out _);
        equip.Equip(boots, out _);

        Assert.Equal(60.0f, equip.GetTotalStatModifier("armor"), 3);
        Assert.Equal(50.0f, equip.GetTotalStatModifier("max_health"), 3);
        Assert.Equal(0.5f, equip.GetTotalStatModifier("move_speed"), 3);
        Assert.Equal(0.0f, equip.GetTotalStatModifier(""), 3);
    }

    [Fact]
    public void Equipment_Unequip_RemovesItemAndClearsStats()
    {
        var equip = CreateEquipment();
        var helm = new TestItem("Knight Helm", ItemType.Helmet, new() { ["armor"] = 20.0f });
        equip.Equip(helm, out _);

        var removed = equip.Unequip(ItemType.Helmet);
        Assert.Same(helm, removed);
        Assert.Null(equip.GetEquipped(ItemType.Helmet));
        Assert.Equal(0.0f, equip.GetTotalStatModifier("armor"), 3);
    }

    [Fact]
    public void InventoryAndEquipment_UnequipRejectedWhenBagFull()
    {
        var inv = new InventoryComponent.InventoryState<TestItem>(capacity: 1);
        var equip = CreateEquipment();
        var equippedHelm = new TestItem("Equipped Helm", ItemType.Helmet, new());
        var bagItem = new TestItem("Bag Sword", ItemType.MainHand, new());

        equip.Equip(equippedHelm, out _);
        inv.TryAddItem(bagItem);

        // Simulate InventoryUI unequip guard: only unequip if inventory accepts item
        if (inv.TryAddItem(equip.GetEquipped(ItemType.Helmet)) != -1)
        {
            equip.Unequip(ItemType.Helmet);
        }

        Assert.Same(equippedHelm, equip.GetEquipped(ItemType.Helmet));
        Assert.Same(bagItem, inv.GetItem(0));
    }

    [Fact]
    public void Equipment_TwoRingSlots_AutoFillsEmptyRingSlotAndSumsStats()
    {
        var equip = CreateEquipment();
        var ring1 = new TestItem("Iron Band", ItemType.Ring, new() { ["attack_power"] = 6.0f });
        var ring2 = new TestItem("Flame Ring", ItemType.Ring, new() { ["fire_resist"] = 25.0f, ["attack_power"] = 10.0f });
        var ring3 = new TestItem("Ember Ring", ItemType.Ring, new() { ["cold_resist"] = 15.0f });

        Assert.True(equip.Equip(ring1, out var prev1));
        Assert.Null(prev1);
        Assert.Same(ring1, equip.GetEquipped(EquipmentSlot.Ring1));
        Assert.Null(equip.GetEquipped(EquipmentSlot.Ring2));

        Assert.True(equip.Equip(ring2, out var prev2));
        Assert.Null(prev2);
        Assert.Same(ring1, equip.GetEquipped(EquipmentSlot.Ring1));
        Assert.Same(ring2, equip.GetEquipped(EquipmentSlot.Ring2));
        Assert.Equal(16.0f, equip.GetTotalStatModifier("attack_power"), 3);
        Assert.Equal(25.0f, equip.GetTotalStatModifier("fire_resist"), 3);

        // When both slots full, equipping a 3rd ring swaps Ring1 while keeping Ring2 intact
        Assert.True(equip.Equip(ring3, out var prev3));
        Assert.Same(ring1, prev3);
        Assert.Same(ring3, equip.GetEquipped(EquipmentSlot.Ring1));
        Assert.Same(ring2, equip.GetEquipped(EquipmentSlot.Ring2));

        // Unequip Ring2 specifically
        var removed2 = equip.Unequip(EquipmentSlot.Ring2);
        Assert.Same(ring2, removed2);
        Assert.Null(equip.GetEquipped(EquipmentSlot.Ring2));
        Assert.Same(ring3, equip.GetEquipped(EquipmentSlot.Ring1));
    }

    [Fact]
    public void Skills_LevelUnlockGating_MatchesGddSchedule()
    {
        Assert.True(Gravebound.Combat.SkillBase.IsLevelUnlocked(1, 1));
        Assert.False(Gravebound.Combat.SkillBase.IsLevelUnlocked(4, 5));
        Assert.True(Gravebound.Combat.SkillBase.IsLevelUnlocked(5, 5));
        Assert.False(Gravebound.Combat.SkillBase.IsLevelUnlocked(7, 8));
        Assert.True(Gravebound.Combat.SkillBase.IsLevelUnlocked(8, 8));
    }
}
