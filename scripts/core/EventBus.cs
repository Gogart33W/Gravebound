using Godot;

namespace Gravebound.Core;

public partial class EventBus : Node
{
    public static EventBus? Instance { get; private set; }

    [Signal] public delegate void EnemyKilledEventHandler(string enemyTypeId, bool isBoss);
    [Signal] public delegate void ItemPickedUpEventHandler(string itemId);
    [Signal] public delegate void ItemEquippedEventHandler(string itemId);
    [Signal] public delegate void ZoneEnteredEventHandler(string zoneId);
    [Signal] public delegate void ObeliskActivatedEventHandler(string obeliskId, string regionId);
    [Signal] public delegate void BossDefeatedEventHandler(string bossId);
    [Signal] public delegate void LoreCollectedEventHandler(string loreId);
    [Signal] public delegate void PlayerDiedEventHandler();

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void EmitEnemyKilled(string enemyTypeId, bool isBoss = false)
    {
        EmitSignal(SignalName.EnemyKilled, enemyTypeId, isBoss);
    }

    public void EmitItemPickedUp(string itemId)
    {
        EmitSignal(SignalName.ItemPickedUp, itemId);
    }

    public void EmitItemEquipped(string itemId)
    {
        EmitSignal(SignalName.ItemEquipped, itemId);
    }

    public void EmitZoneEntered(string zoneId)
    {
        EmitSignal(SignalName.ZoneEntered, zoneId);
    }

    public void EmitObeliskActivated(string obeliskId, string regionId)
    {
        EmitSignal(SignalName.ObeliskActivated, obeliskId, regionId);
    }

    public void EmitBossDefeated(string bossId)
    {
        EmitSignal(SignalName.BossDefeated, bossId);
    }

    public void EmitLoreCollected(string loreId)
    {
        EmitSignal(SignalName.LoreCollected, loreId);
    }

    public void EmitPlayerDied()
    {
        EmitSignal(SignalName.PlayerDied);
    }
}
