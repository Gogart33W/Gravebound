using Godot;

namespace Gravebound.Combat;

[GlobalClass]
public partial class Skill_WhirlwindCleave : Skill_MeleeCleave
{
    public Skill_WhirlwindCleave()
    {
        SkillName = "Whirlwind Cleave";
        RequiredLevel = 1;
        Cooldown = 3.0f;
        ResourceCost = 20.0f;
        Range = 3.2f;
        Damage = 45.0f;
        ArcDegrees = 360.0f;
    }
}
