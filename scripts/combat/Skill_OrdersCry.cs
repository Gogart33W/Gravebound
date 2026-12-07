using Godot;
using Gravebound.Actors;

namespace Gravebound.Combat;

[GlobalClass]
public partial class Skill_OrdersCry : SkillBase
{
    [Export] public float ArmorBonus { get; set; } = 25.0f;
    [Export] public float MoveSpeedPercentBonus { get; set; } = 0.20f;
    [Export] public float Duration { get; set; } = 8.0f;

    private const string OrderCryVfxPath = "res://scenes/vfx/OrderCryVFX.tscn";
    private static PackedScene? _cryVfxScene;

    public static void ClearStaticCaches()
    {
        _cryVfxScene = null;
    }

    public Skill_OrdersCry()
    {
        SkillName = "Order's Cry";
        RequiredLevel = 8;
        Cooldown = 14.0f;
        ResourceCost = 30.0f;
        Range = 0.0f;
    }

    public override bool Cast(Node3D caster, Vector3 targetPosition, Node3D? targetNode = null)
    {
        if (caster == null || !caster.IsInsideTree())
        {
            return false;
        }

        if (caster is HeroController hero)
        {
            hero.ApplyWarcryBuff(ArmorBonus, MoveSpeedPercentBonus, Duration);
        }

        SpawnOrderCryVfx(caster);
        Core.AudioManager.Instance?.PlaySfx("sfx_cry");
        GD.Print($"[Skill_OrdersCry] Activated Order's Cry (+{ArmorBonus} Armor, +{MoveSpeedPercentBonus * 100f:0}% MoveSpeed for {Duration:0}s)");
        return true;
    }

    private static void SpawnOrderCryVfx(Node3D caster)
    {
        if ((_cryVfxScene == null || !GodotObject.IsInstanceValid(_cryVfxScene)) &&
            ResourceLoader.Exists(OrderCryVfxPath))
        {
            _cryVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(OrderCryVfxPath);
        }

        if (_cryVfxScene == null)
        {
            return;
        }

        SceneTree tree = caster.GetTree();
        Node parent = tree.CurrentScene ?? tree.Root;
        var vfx = _cryVfxScene.Instantiate<Node3D>();
        vfx.Position = caster.GlobalPosition + (Vector3.Up * 0.12f);
        parent.AddChild(vfx);

        var sparks = vfx.GetNodeOrNull<GpuParticles3D>("AuraSparks");
        if (sparks != null)
        {
            sparks.Emitting = true;
        }

        var auraRing = vfx.GetNodeOrNull<MeshInstance3D>("AuraRing");
        if (auraRing != null)
        {
            auraRing.SetInstanceShaderParameter("progress", 0.0f);
            auraRing.SetInstanceShaderParameter("fade_alpha", 1.0f);

            var tween = vfx.CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(auraRing, "instance_shader_parameters/progress", 1.0f, 0.55f)
                 .SetTrans(Tween.TransitionType.Cubic)
                 .SetEase(Tween.EaseType.Out);
            tween.TweenProperty(auraRing, "instance_shader_parameters/fade_alpha", 0.0f, 0.55f);
            tween.Chain().TweenInterval(0.25f);
            tween.TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(vfx))
                {
                    vfx.QueueFree();
                }
            }));
        }
        else
        {
            var timer = tree.CreateTimer(0.8f);
            timer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(vfx))
                {
                    vfx.QueueFree();
                }
            };
        }
    }
}
