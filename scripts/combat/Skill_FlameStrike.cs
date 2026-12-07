using Godot;
using Gravebound.Actors;

namespace Gravebound.Combat;

[GlobalClass]
public partial class Skill_FlameStrike : SkillBase
{
    [Export] public float ImpactDamage { get; set; } = 35.0f;
    [Export] public float BurnDps { get; set; } = 12.0f;
    [Export] public float BurnDuration { get; set; } = 4.0f;
    [Export] public float ExplosionRadius { get; set; } = 2.5f;

    private const string FlameProjectilePath = "res://scenes/vfx/FlameProjectile.tscn";
    private static PackedScene? _projectileScene;

    public static void ClearStaticCaches()
    {
        _projectileScene = null;
    }

    public Skill_FlameStrike()
    {
        SkillName = "Flame Strike";
        RequiredLevel = 5;
        Cooldown = 4.0f;
        ResourceCost = 25.0f;
        Range = 12.0f;
    }

    public override bool Cast(Node3D caster, Vector3 targetPosition, Node3D? targetNode = null)
    {
        if (caster == null || !caster.IsInsideTree())
        {
            return false;
        }

        Vector3 casterPos = caster.GlobalPosition;
        Vector3 aimTarget = (targetNode != null && GodotObject.IsInstanceValid(targetNode))
            ? targetNode.GlobalPosition
            : targetPosition;
        Vector3 dir = aimTarget - casterPos;
        dir.Y = 0.0f;

        if (dir.LengthSquared() < 0.001f)
        {
            dir = caster.GlobalTransform.Basis.Z;
            dir.Y = 0.0f;
        }
        dir = dir.LengthSquared() > 0.001f ? dir.Normalized() : Vector3.Forward;

        if (caster is HeroController heroController)
        {
            heroController.RequestFacingDirection(dir);
        }
        else
        {
            caster.Rotation = new Vector3(caster.Rotation.X, Mathf.Atan2(dir.X, dir.Z), caster.Rotation.Z);
        }

        var animator = caster.GetNodeOrNull<HeroAnimator>("HeroAnimator");
        animator?.PlayOneShot("Sword_Regular_A", 0.05, 1.35f);

        if ((_projectileScene == null || !GodotObject.IsInstanceValid(_projectileScene)) &&
            ResourceLoader.Exists(FlameProjectilePath))
        {
            _projectileScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(FlameProjectilePath);
        }

        float bonusAtk = caster is HeroController hero ? hero.BonusAttackPower : 0.0f;
        float totalImpactDamage = ImpactDamage + bonusAtk * 0.6f;

        if (_projectileScene != null)
        {
            SceneTree tree = caster.GetTree();
            Node parent = tree.CurrentScene ?? tree.Root;
            var proj = _projectileScene.Instantiate<FlameProjectile>();
            proj.Position = casterPos + (Vector3.Up * 1.0f) + (dir * 0.7f);
            parent.AddChild(proj);
            proj.Initialize(caster, dir, totalImpactDamage, BurnDps, BurnDuration, ExplosionRadius, Range);
        }

        Core.AudioManager.Instance?.PlaySfx("sfx_fireball");
        GD.Print($"[Skill_FlameStrike] Fired Flame Strike towards {dir} (Dmg: {totalImpactDamage}, Burn: {BurnDps} dps/{BurnDuration}s)");
        return true;
    }
}
