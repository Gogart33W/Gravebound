using Godot;
using Gravebound.Items;

namespace Gravebound.Combat;

[GlobalClass]
public partial class StatsComponent : Node
{
    public const int MaxLevel = 20;

    [Signal] public delegate void StatsChangedEventHandler();
    [Signal] public delegate void LevelUpEventHandler(int newLevel);
    [Signal] public delegate void XpChangedEventHandler(int currentXp, int xpToNext, int level);

    [Export] public int Level { get; private set; } = 1;
    [Export] public int CurrentXp { get; private set; } = 0;
    [Export] public int AttributePoints { get; private set; } = 0;

    [Export] public int Strength { get; private set; } = 10;
    [Export] public int Dexterity { get; private set; } = 10;
    [Export] public int Intelligence { get; private set; } = 10;
    [Export] public int Vitality { get; private set; } = 10;

    public int XpToNextLevel => Level >= MaxLevel ? 0 : 100 + (Level - 1) * 75;

    public float TotalAttackPower { get; private set; }
    public float TotalMaxHealth { get; private set; }
    public float TotalMaxMana { get; private set; }
    public float TotalArmor { get; private set; }
    public float TotalMoveSpeed { get; private set; }

    public void AddXp(int amount)
    {
        if (amount <= 0 || Level >= MaxLevel) return;

        CurrentXp += amount;
        bool leveled = false;

        while (Level < MaxLevel && CurrentXp >= XpToNextLevel)
        {
            CurrentXp -= XpToNextLevel;
            Level++;
            AttributePoints += 3;
            leveled = true;
            EmitSignal(SignalName.LevelUp, Level);
            GD.Print($"[StatsComponent] LEVEL UP! Level {Level} (+3 Attribute Points)");
        }

        if (Level >= MaxLevel)
        {
            CurrentXp = 0;
        }

        EmitSignal(SignalName.XpChanged, CurrentXp, XpToNextLevel, Level);
        if (leveled)
        {
            EmitSignal(SignalName.StatsChanged);
        }
    }

    public bool TrySpendAttributePoint(string attribute)
    {
        if (AttributePoints <= 0) return false;

        switch (attribute.ToLowerInvariant())
        {
            case "strength":
            case "str":
                Strength++;
                break;
            case "dexterity":
            case "dex":
                Dexterity++;
                break;
            case "intelligence":
            case "int":
                Intelligence++;
                break;
            case "vitality":
            case "vit":
                Vitality++;
                break;
            default:
                return false;
        }

        AttributePoints--;
        EmitSignal(SignalName.StatsChanged);
        return true;
    }

    public void Recalculate(EquipmentComponent? equipment, float baseAtk, float baseHp, float baseMp, float baseSpeed)
    {
        float eqAtk = equipment?.GetTotalStatModifier("attack_power") ?? 0.0f;
        float eqHp = equipment?.GetTotalStatModifier("max_health") ?? 0.0f;
        float eqMp = equipment?.GetTotalStatModifier("max_mana") ?? 0.0f;
        float eqArmor = equipment?.GetTotalStatModifier("armor") ?? 0.0f;
        float eqSpeed = equipment?.GetTotalStatModifier("move_speed") ?? 0.0f;

        int bonusStr = Strength - 10;
        int bonusDex = Dexterity - 10;
        int bonusInt = Intelligence - 10;
        int bonusVit = Vitality - 10;

        TotalAttackPower = baseAtk + eqAtk + bonusStr * 2.0f;
        TotalMaxHealth = baseHp + eqHp + bonusVit * 10.0f + (Level - 1) * 12.0f;
        TotalMaxMana = baseMp + eqMp + bonusInt * 5.0f + (Level - 1) * 4.0f;
        TotalArmor = eqArmor + bonusDex * 1.0f;
        TotalMoveSpeed = baseSpeed + eqSpeed + bonusDex * 0.04f;
    }

    public float MitigateDamage(float rawDamage)
    {
        if (TotalArmor <= 0.0f) return rawDamage;
        return Mathf.Max(1.0f, rawDamage * (100.0f / (100.0f + TotalArmor)));
    }

    public void SetState(int level, int currentXp, int attributePoints, int strength, int dexterity, int intelligence, int vitality)
    {
        Level = Mathf.Clamp(level, 1, MaxLevel);
        CurrentXp = Level >= MaxLevel ? 0 : Mathf.Max(0, currentXp);
        AttributePoints = Mathf.Max(0, attributePoints);
        Strength = Mathf.Max(1, strength);
        Dexterity = Mathf.Max(1, dexterity);
        Intelligence = Mathf.Max(1, intelligence);
        Vitality = Mathf.Max(1, vitality);

        EmitSignal(SignalName.XpChanged, CurrentXp, XpToNextLevel, Level);
        EmitSignal(SignalName.StatsChanged);
    }
}
