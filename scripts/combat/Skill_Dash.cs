using Godot;
using Gravebound.Actors;

namespace Gravebound.Combat;

[GlobalClass]
public partial class Skill_Dash : SkillBase
{
    [Export] public float DashSpeed { get; set; } = 15.0f;
    [Export] public float DashDuration { get; set; } = 0.38f;
    [Export] public float InvulnerableDuration { get; set; } = 0.40f;
    [Export] public float ImpactDamage { get; set; } = 25.0f;
    [Export] public float StunDuration { get; set; } = 1.5f;
    [Export] public float ImpactRadius { get; set; } = 1.35f;

    private const string DashVfxPath = "res://scenes/vfx/DashTrailVFX.tscn";
    private static PackedScene? _dashVfxScene;

    public static void ClearStaticCaches()
    {
        _dashVfxScene = null;
    }

    public Skill_Dash()
    {
        SkillName = "Shield Dash";
        RequiredLevel = 1;
        Cooldown = 2.0f;
        ResourceCost = 15.0f;
        Range = 5.7f;
    }

    public override bool Cast(Node3D caster, Vector3 targetPosition, Node3D? targetNode = null)
    {
        if (caster == null || !caster.IsInsideTree())
        {
            return false;
        }

        Vector3 casterPos = caster.GlobalPosition;
        Vector3 dashDir = targetPosition - casterPos;
        dashDir.Y = 0.0f;

        if (dashDir.LengthSquared() < 0.01f)
        {
            dashDir = caster.GlobalTransform.Basis.Z;
            dashDir.Y = 0.0f;
        }

        if (dashDir.LengthSquared() < 0.001f)
        {
            dashDir = Vector3.Forward;
        }
        else
        {
            dashDir = dashDir.Normalized();
        }

        // Rotate caster in physics step so physics interpolation stays smooth
        if (caster is HeroController heroController)
        {
            heroController.RequestFacingDirection(dashDir);
        }
        else
        {
            float targetAngle = Mathf.Atan2(dashDir.X, dashDir.Z);
            caster.Rotation = new Vector3(caster.Rotation.X, targetAngle, caster.Rotation.Z);
        }

        // Trigger shield-charge dash animation at 1.15x speed (~0.39s lunge)
        var animator = caster.GetNodeOrNull<HeroAnimator>("HeroAnimator");
        if (animator != null)
        {
            animator.PlayOneShot("Roll", 0.05, 1.15f);
        }

        // Delegate physical dash, invulnerability, and shield-bash impact/stun to HeroController
        if (caster is HeroController hero)
        {
            hero.StartDash(dashDir, DashSpeed, DashDuration, InvulnerableDuration, ImpactDamage, StunDuration, ImpactRadius);
        }

        Core.AudioManager.Instance?.PlaySfx("sfx_swing");
        SpawnDashDustPuff(caster, casterPos, dashDir);
        GD.Print($"[Skill_Dash] Shield Dash towards {dashDir} (Impact: {ImpactDamage}, Stun: {StunDuration}s)");
        return true;
    }

    private void SpawnDashDustPuff(Node3D caster, Vector3 startPos, Vector3 dashDir)
    {
        if ((_dashVfxScene == null || !GodotObject.IsInstanceValid(_dashVfxScene)) &&
            ResourceLoader.Exists(DashVfxPath))
        {
            _dashVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(DashVfxPath);
        }

        SceneTree tree = caster.GetTree();
        Node parentNode = tree.CurrentScene ?? tree.Root;

        if (_dashVfxScene == null)
        {
            return;
        }

        var vfx = _dashVfxScene.Instantiate<Node3D>();
        vfx.Position = startPos + (Vector3.Up * 0.08f);
        vfx.Rotation = new Vector3(0.0f, Mathf.Atan2(dashDir.X, dashDir.Z), 0.0f);
        parentNode.AddChild(vfx);

        var wake = vfx.GetNodeOrNull<GpuParticles3D>("WakeParticles");
        if (wake != null)
        {
            wake.Emitting = true;
        }

        var ringDisc = vfx.GetNodeOrNull<MeshInstance3D>("RingDisc");
        if (ringDisc != null)
        {
            ringDisc.SetInstanceShaderParameter("progress", 0.0f);
            ringDisc.SetInstanceShaderParameter("fade_alpha", 1.0f);

            var tween = vfx.CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(ringDisc, "instance_shader_parameters/progress", 1.0f, 0.38f)
                 .SetTrans(Tween.TransitionType.Cubic)
                 .SetEase(Tween.EaseType.Out);
            tween.TweenProperty(ringDisc, "instance_shader_parameters/fade_alpha", 0.0f, 0.38f);
            tween.Chain().TweenInterval(0.17f);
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
            var timer = tree.CreateTimer(0.55f);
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
