using Godot;
using Gravebound.Actors;

namespace Gravebound.Combat;

[GlobalClass]
public partial class Skill_MeleeCleave : SkillBase
{
    [Export] public float Damage { get; set; } = 45.0f;
    [Export] public float ArcDegrees { get; set; } = 150.0f;
    [Export] public uint TargetLayerMask { get; set; } = 4u; // Layer 3 (Enemies = 4)

    private const string CleaveVfxPath = "res://scenes/vfx/CleaveSlashVFX.tscn";
    private static PackedScene? _cleaveVfxScene;

    public static void ClearStaticCaches()
    {
        _cleaveVfxScene = null;
    }

    public Skill_MeleeCleave()
    {
        SkillName = "Cleave";
        Cooldown = 2.5f;
        ResourceCost = 25.0f;
        Range = 3.5f;
    }

    public override bool Cast(Node3D caster, Vector3 targetPosition, Node3D? targetNode = null)
    {
        if (caster == null || !caster.IsInsideTree())
        {
            return false;
        }

        // Aim towards targetNode if present, otherwise targetPosition
        Vector3 casterPos = caster.GlobalPosition;
        Vector3 aimTarget = (targetNode != null && GodotObject.IsInstanceValid(targetNode))
            ? targetNode.GlobalPosition
            : targetPosition;
        Vector3 aimDir = aimTarget - casterPos;
        aimDir.Y = 0.0f;

        Vector3 forward;
        if (aimDir.LengthSquared() > 0.001f)
        {
            forward = aimDir.Normalized();
            if (caster is HeroController heroController)
            {
                heroController.RequestFacingDirection(forward);
            }
            else
            {
                float targetAngle = Mathf.Atan2(forward.X, forward.Z);
                caster.Rotation = new Vector3(caster.Rotation.X, targetAngle, caster.Rotation.Z);
            }
        }
        else
        {
            forward = caster.GlobalTransform.Basis.Z;
            forward.Y = 0.0f;
            forward = forward.LengthSquared() > 0.001f ? forward.Normalized() : Vector3.Forward;
        }

        // Trigger dynamic standing horizontal cleave animation at 1.25x speed (~0.68s total)
        var animator = caster.GetNodeOrNull<HeroAnimator>("HeroAnimator");
        if (animator != null)
        {
            animator.PlayOneShot("Sword_Regular_C", 0.05, 1.25f);
        }

        SpawnCleaveSlashVfx(caster, casterPos, forward);

        int hitCount = 0;
        var hitTargets = new System.Collections.Generic.HashSet<IDamageable>();
        float bonusAtk = caster is HeroController hero ? hero.BonusAttackPower : 0.0f;
        float totalDamage = Damage + bonusAtk;

        // 1. Check all enemies in "Enemies" group within arc (accounting for enemy radius and overlap)
        var enemyNodes = caster.GetTree().GetNodesInGroup("Enemies");
        foreach (var node in enemyNodes)
        {
            if (node is Node3D enemyNode && GodotObject.IsInstanceValid(enemyNode) && node != caster)
            {
                if (enemyNode is DummyEnemy dummy && (dummy.IsDead || !dummy.Visible))
                {
                    continue;
                }

                float enemyRadius = GetColliderHorizontalRadius(enemyNode);
                if (CombatMath.IsWithinCleaveArc(casterPos, forward, enemyNode.GlobalPosition, Range, ArcDegrees, enemyRadius))
                {
                    IDamageable? damageable = enemyNode as IDamageable
                                           ?? enemyNode.GetNodeOrNull<HealthComponent>("HealthComponent") as IDamageable;

                    if (damageable != null && hitTargets.Add(damageable))
                    {
                        damageable.TakeDamage(totalDamage);
                        hitCount++;
                    }
                }
            }
        }

        // 2. Also query physics shape for any other IDamageables (e.g. breakable props)
        var spaceState = caster.GetWorld3D().DirectSpaceState;
        var shapeQuery = new PhysicsShapeQueryParameters3D();
        var sphere = new SphereShape3D { Radius = Range };
        shapeQuery.Shape = sphere;
        shapeQuery.Transform = new Transform3D(Basis.Identity, casterPos);
        shapeQuery.CollisionMask = TargetLayerMask;

        var hits = spaceState.IntersectShape(shapeQuery, 16);
        foreach (var hit in hits)
        {
            if (hit.TryGetValue("collider", out Variant colliderVar))
            {
                var colliderObj = colliderVar.AsGodotObject();
                if (colliderObj != null && colliderObj != caster && GodotObject.IsInstanceValid(colliderObj))
                {
                    IDamageable? damageable = FindDamageable(colliderObj, out Node3D? targetRoot);
                    if (damageable != null && targetRoot != null && targetRoot != caster && hitTargets.Add(damageable))
                    {
                        float targetRadius = GetColliderHorizontalRadius(targetRoot);
                        if (CombatMath.IsWithinCleaveArc(casterPos, forward, targetRoot.GlobalPosition, Range, ArcDegrees, targetRadius))
                        {
                            damageable.TakeDamage(totalDamage);
                            hitCount++;
                        }
                    }
                }
            }
        }

        Core.AudioManager.Instance?.PlaySfx("sfx_swing");
        if (hitCount > 0)
        {
            Core.AudioManager.Instance?.PlaySfx("sfx_hit");
        }

        GD.Print($"[Skill_MeleeCleave] Cast Spin Cleave! Enemies hit: {hitCount}");
        return true;
    }

    private void SpawnCleaveSlashVfx(Node3D caster, Vector3 casterPos, Vector3 forward)
    {
        if ((_cleaveVfxScene == null || !GodotObject.IsInstanceValid(_cleaveVfxScene)) &&
            ResourceLoader.Exists(CleaveVfxPath))
        {
            _cleaveVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(CleaveVfxPath);
        }

        if (_cleaveVfxScene == null)
        {
            return;
        }

        var vfx = _cleaveVfxScene.Instantiate<Node3D>();
        vfx.Position = casterPos + (Vector3.Up * 0.95f);
        vfx.Rotation = new Vector3(0.0f, Mathf.Atan2(forward.X, forward.Z), 0.0f);

        SceneTree tree = caster.GetTree();
        Node parentNode = tree.CurrentScene ?? tree.Root;
        parentNode.AddChild(vfx);

        var sparks = vfx.GetNodeOrNull<GpuParticles3D>("Sparks");
        if (sparks != null)
        {
            sparks.Emitting = true;
        }

        var arcMesh = vfx.GetNodeOrNull<MeshInstance3D>("ArcMesh");
        if (arcMesh != null)
        {
            float radiusScale = Mathf.Max(0.25f, Range / 3.5f);
            arcMesh.Scale = new Vector3(radiusScale, 1.0f, radiusScale);
            arcMesh.SetInstanceShaderParameter("arc_angle_rad", Mathf.DegToRad(ArcDegrees));
            arcMesh.SetInstanceShaderParameter("sweep_progress", 0.0f);
            arcMesh.SetInstanceShaderParameter("fade_alpha", 1.0f);

            var tween = vfx.CreateTween();
            tween.TweenProperty(arcMesh, "instance_shader_parameters/sweep_progress", 1.0f, 0.24f)
                 .SetTrans(Tween.TransitionType.Cubic)
                 .SetEase(Tween.EaseType.Out);
            tween.TweenProperty(arcMesh, "instance_shader_parameters/fade_alpha", 0.0f, 0.18f);
            tween.TweenInterval(0.13f);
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

    private static IDamageable? FindDamageable(GodotObject obj, out Node3D? targetRoot)
    {
        Node? current = obj as Node;
        for (int i = 0; i < 8 && current != null; i++)
        {
            if (current is IDamageable dmg && current is Node3D n3d)
            {
                targetRoot = n3d;
                return dmg;
            }
            current = current.GetParent();
        }

        targetRoot = obj as Node3D;
        return null;
    }

    private static float GetColliderHorizontalRadius(Node3D node)
    {
        var colShape = node.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (colShape?.Shape == null)
        {
            return 0.0f;
        }

        return colShape.Shape switch
        {
            CapsuleShape3D cap => cap.Radius,
            CylinderShape3D cyl => cyl.Radius,
            SphereShape3D sph => sph.Radius,
            BoxShape3D box => Mathf.Max(box.Size.X, box.Size.Z) * 0.5f,
            _ => 0.0f
        };
    }
}
