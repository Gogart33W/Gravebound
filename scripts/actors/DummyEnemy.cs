using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.Actors;

public partial class DummyEnemy : CharacterBody3D, IDamageable
{
    private const string ArmorShaderPath = "res://scenes/items/visuals/armor_metal_variant.gdshader";
    private const string HitFlashShaderPath = "res://assets/shaders/hit_flash_overlay.gdshader";
    private const string HitImpactVfxPath = "res://scenes/vfx/HitImpactVFX.tscn";
    private const string EnemyDeathVfxPath = "res://scenes/vfx/EnemyDeathVFX.tscn";
    private const string AnimationsGltfPath = "res://assets/models/hero/hero_animations.glb";
    private const string LocomotionFbxPath = "res://assets/models/hero/hero_locomotion.fbx";

    private const string IdleClip = "Zombie_Idle";
    private const string HitClip = "Hit_Chest";
    private const double HitFlashDuration = 0.20;

    private static readonly string[] UndeadArmorPartPaths =
    {
        "res://assets/models/equipment/modular_outfits/Male_Ranger_Body.gltf",
        "res://assets/models/equipment/modular_outfits/Male_Ranger_Acc_Pauldron.gltf",
        "res://assets/models/equipment/modular_outfits/Male_Ranger_Arms.gltf",
        "res://assets/models/equipment/modular_outfits/Male_Ranger_Arms_Bracer.gltf",
        "res://assets/models/equipment/modular_outfits/Male_Ranger_Legs.gltf",
        "res://assets/models/equipment/modular_outfits/Male_Ranger_Feet_Boots.gltf",
    };

    private sealed class UndeadArmorTemplate
    {
        public string Name = string.Empty;
        public bool IsCloth;
        public Mesh Mesh = null!;
        public Skin Skin = null!;
        public Material? MaterialOverride;
        public Material?[] SurfaceOverrides = Array.Empty<Material?>();
    }

    private static PackedScene? _hitImpactVfxScene;
    private static PackedScene? _enemyDeathVfxScene;
    private static Shader? _hitFlashShader;
    private static ArrayMesh? _cachedBodySubsetMesh;
    private static StandardMaterial3D? _cachedEyesMat;
    private static StandardMaterial3D? _cachedHelmetDomeMat;
    private static StandardMaterial3D? _cachedHelmetTrimMat;
    private static List<UndeadArmorTemplate>? _cachedArmorTemplates;
    private static Dictionary<StringName, Animation>? _cachedEnemyAnims;

    [Export] public bool ResetsOnDeath { get; set; } = true;
    [Export] public float ResetDelay { get; set; } = 1.0f;
    [Export] public string EnemyTypeId { get; set; } = "skeleton_warrior";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public bool IsBoss { get; set; } = false;
    [Export] public int XpReward { get; set; } = 35;
    [Export] public int GoldDropMin { get; set; } = 0;
    [Export] public int GoldDropMax { get; set; } = 0;
    [Export] public float Armor { get; set; } = 0.0f;
    [Export] public float MaxHealthOverride { get; set; } = -1.0f;
    [Export] public bool CanHitStagger { get; set; } = true;
    [Export] public float HitStaggerDuration { get; set; } = 0.18f;
    [Export] public LootTable? DropTable { get; set; }
    [Export] public PackedScene? WorldItemScene { get; set; }

    [ExportGroup("Visuals & Animations")]
    [Export] public string IdleAnimName { get; set; } = "Zombie_Idle";
    [Export] public string WalkAnimName { get; set; } = "Zombie_Walk_Fwd";
    [Export] public string AttackAnimName { get; set; } = "Punch_Jab";
    [Export] public string HitAnimName { get; set; } = "Hit_Chest";
    [Export] public string DeathAnimName { get; set; } = "Death01";
    [Export] public bool AttachUndeadModularArmor { get; set; } = true;
    [Export] public bool AttachTatteredClothOnly { get; set; } = false;
    [Export] public Color BodyTint { get; set; } = new Color(0.42f, 0.45f, 0.44f);
    [Export] public Color ArmorTint { get; set; } = new Color(0.32f, 0.15f, 0.14f);
    [Export] public Color EyeGlowColor { get; set; } = new Color(1.0f, 0.22f, 0.06f);
    [Export] public Color KayKitTint { get; set; } = Colors.White;

    [ExportGroup("Session Spawning")]
    [Export] public string SpawnId { get; set; } = "";
    [Export] public bool IsGuaranteedSpawn { get; set; } = true;
    [Export(PropertyHint.Range, "0.0,1.0,0.05")] public float SpawnChance { get; set; } = 1.0f;
    [Export] public bool PersistSessionDeath { get; set; } = true;

    public string ResolveSessionSpawnKey()
    {
        if (!PersistSessionDeath || ResetsOnDeath)
        {
            return string.Empty;
        }

        SceneTree? tree = IsInsideTree() ? GetTree() : null;
        Node? sceneRoot = tree?.CurrentScene;
        string scenePath = sceneRoot?.SceneFilePath ?? "";
        if (!string.IsNullOrWhiteSpace(SpawnId))
        {
            return string.IsNullOrEmpty(scenePath) ? SpawnId : $"{scenePath}::{SpawnId}";
        }

        if (sceneRoot != null && IsInsideTree())
        {
            string relPath = sceneRoot.GetPathTo(this).ToString();
            return string.IsNullOrEmpty(scenePath) ? relPath : $"{scenePath}::{relPath}";
        }

        return Name.ToString();
    }

    public bool IsDead => _health?.IsDead ?? false;
    public bool IsStunned => _stunTimer > 0.0f;
    public bool IsBurning => _burnTimer > 0.0f;
    public bool IsHibernated { get; private set; }
    public AnimationPlayer? AnimPlayer => _animPlayer;

    public void SetHibernated(bool hibernated, bool hideVisuals)
    {
        if (IsDead)
        {
            return;
        }

        if (hibernated && (IsBoss || GetNodeOrNull<BossController>("BossController") != null))
        {
            if (IsHibernated || !Visible)
            {
                SetHibernated(false, false);
            }
            return;
        }

        var ai = GetNodeOrNull<EnemyAI>("EnemyAI");
        if (hibernated)
        {
            if (IsBurning || IsStunned || _hitFlashTimer > 0.0 || (ai != null && ai.IsStaggered))
            {
                return;
            }
            if (ai != null && ai.CurrentState != EnemyAI.State.Idle)
            {
                return;
            }
            IsHibernated = true;
            ai?.SetHibernated(true);
            SetProcess(false);
            if (_animPlayer != null && IsInstanceValid(_animPlayer))
            {
                _animPlayer.Active = false;
            }
            Visible = !hideVisuals;
        }
        else
        {
            bool wasHidden = !Visible;
            if (!IsHibernated && !wasHidden)
            {
                return;
            }
            IsHibernated = false;
            Visible = true;
            SetProcess(true);
            if (_animPlayer != null && IsInstanceValid(_animPlayer))
            {
                _animPlayer.Active = true;
            }
            ai?.SetHibernated(false);
            ResetPhysicsInterpolation();
        }
    }

    private HealthComponent _health = null!;
    private AnimationPlayer? _animPlayer;
    private Skeleton3D? _skeleton;
    private readonly List<MeshInstance3D> _visualMeshes = new();
    private ShaderMaterial? _hitOverlayMat;
    private double _hitFlashTimer;
    private float _stunTimer;
    private float _burnTimer;
    private float _burnDps;
    private float _burnTickAccum;
    private string _currentAnimName = "";

    public override void _Ready()
    {
        var gm = Core.GameManager.Instance;
        if (gm != null && PersistSessionDeath && !ResetsOnDeath)
        {
            string spawnKey = ResolveSessionSpawnKey();
            if (!string.IsNullOrEmpty(spawnKey) && !gm.ShouldSpawnInSession(spawnKey, IsGuaranteedSpawn, SpawnChance))
            {
                Visible = false;
                CollisionLayer = 0;
                CollisionMask = 0;
                var col = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
                if (col != null)
                {
                    col.Disabled = true;
                }
                SetProcess(false);
                SetPhysicsProcess(false);
                QueueFree();
                return;
            }
        }

        AddToGroup("Enemies");
        _health = GetNode<HealthComponent>("HealthComponent");
        if (MaxHealthOverride > 0.0f)
        {
            _health.SetMaxHealth(MaxHealthOverride, preserveRatio: false);
            _health.ResetHealth();
        }
        _health.Died += OnDied;

        if (!string.IsNullOrEmpty(DisplayName) && GetNodeOrNull<UI.EnemyHealthBar3D>("EnemyHealthBar3D") is UI.EnemyHealthBar3D bar)
        {
            bar.SetEnemyName(DisplayName);
        }

        if (DropTable == null)
        {
            DropTable = Core.GameManager.LoadLootTable("res://data/loot/dummy_loot_table.tres");
        }

        SetupHitFlashMaterial();
        SetupEnemyVisuals();
        SetupAnimations();
    }

    private static readonly Dictionary<(string Key, int R, int G, int B), ArrayMesh> _cachedCustomBodyMeshes = new();

    public static void ClearStaticCaches()
    {
        _hitImpactVfxScene = null;
        _enemyDeathVfxScene = null;
        _hitFlashShader = null;
        _cachedBodySubsetMesh = null;
        _cachedCustomBodyMeshes.Clear();
        _cachedEyesMat = null;
        _cachedHelmetDomeMat = null;
        _cachedHelmetTrimMat = null;
        _cachedArmorTemplates = null;
        _cachedEnemyAnims = null;
    }

    public override void _ExitTree()
    {
        if (_health != null && IsInstanceValid(_health))
        {
            _health.Died -= OnDied;
        }

        if (_animPlayer != null && IsInstanceValid(_animPlayer))
        {
            _animPlayer.AnimationFinished -= OnAnimationFinished;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        if (_stunTimer > 0.0f)
        {
            _stunTimer = Mathf.Max(0.0f, _stunTimer - dt);
        }

        if (!IsDead && _burnTimer > 0.0f)
        {
            _burnTimer -= dt;
            _burnTickAccum += dt;
            const float tickInterval = 0.25f;
            while (_burnTickAccum >= tickInterval && !IsDead)
            {
                _burnTickAccum -= tickInterval;
                float tickDmg = _burnDps * tickInterval;
                if (tickDmg > 0.0f)
                {
                    _health.TakeDamage(tickDmg);
                    TriggerHitFlash(0.35f);
                }
            }

            if (_burnTimer <= 0.0f)
            {
                _burnTimer = 0.0f;
                _burnDps = 0.0f;
                _burnTickAccum = 0.0f;
            }
        }

        if (_hitFlashTimer > 0.0)
        {
            _hitFlashTimer -= delta;
            if (_hitFlashTimer <= 0.0)
            {
                _hitFlashTimer = 0.0;
                ClearHitFlashOverlay();
            }
            else if (_hitOverlayMat != null)
            {
                float amount = Mathf.Clamp((float)(_hitFlashTimer / HitFlashDuration), 0.0f, 1.0f);
                _hitOverlayMat.SetShaderParameter("flash_amount", amount);
            }
        }
    }

    public void ApplyStun(float seconds)
    {
        if (IsDead || seconds <= 0.0f)
        {
            return;
        }

        if (IsHibernated || !Visible) SetHibernated(false, false);
        _stunTimer = Mathf.Max(_stunTimer, seconds);
        GetNodeOrNull<EnemyAI>("EnemyAI")?.ApplyStun(seconds);
        GD.Print($"[DummyEnemy] {Name} stunned for {seconds:0.0}s");
    }

    public void ApplyBurn(float dps, float duration)
    {
        if (IsDead || dps <= 0.0f || duration <= 0.0f)
        {
            return;
        }

        if (IsHibernated || !Visible) SetHibernated(false, false);
        _burnDps = Mathf.Max(_burnDps, dps);
        _burnTimer = Mathf.Max(_burnTimer, duration);
        GD.Print($"[DummyEnemy] {Name} burning ({dps:0} dps for {duration:0.0}s)");
    }

    public void ClearStatusEffects()
    {
        _stunTimer = 0.0f;
        _burnTimer = 0.0f;
        _burnDps = 0.0f;
        _burnTickAccum = 0.0f;
        _hitFlashTimer = 0.0;
        ClearHitFlashOverlay();
    }

    private void TriggerHitFlash(float initialStrength = 1.0f)
    {
        if (_hitOverlayMat == null)
        {
            return;
        }

        _hitFlashTimer = HitFlashDuration * Mathf.Clamp(initialStrength, 0.2f, 1.0f);
        _hitOverlayMat.SetShaderParameter("flash_amount", initialStrength);
        foreach (var mesh in _visualMeshes)
        {
            if (IsInstanceValid(mesh) && mesh.Visible)
            {
                mesh.MaterialOverlay = _hitOverlayMat;
            }
        }
    }

    public void TriggerVisualFlash(float initialStrength = 1.0f) => TriggerHitFlash(initialStrength);

    public string GetEffectiveDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(DisplayName))
        {
            return DisplayName;
        }
        var bar = GetNodeOrNull<UI.EnemyHealthBar3D>("EnemyHealthBar3D");
        if (bar != null && !string.IsNullOrWhiteSpace(bar.EnemyName))
        {
            return bar.EnemyName;
        }
        return "Training Dummy";
    }

    public void PlayAnimation(string animName, bool force = false, double blend = 0.12)
    {
        if (_animPlayer == null || !IsInstanceValid(_animPlayer) || string.IsNullOrEmpty(animName))
        {
            return;
        }
        if (!_animPlayer.HasAnimation(animName))
        {
            return;
        }
        if (!force && _currentAnimName == animName && _animPlayer.IsPlaying())
        {
            return;
        }

        _currentAnimName = animName;
        if (force && _animPlayer.IsPlaying() && _animPlayer.CurrentAnimation == animName)
        {
            _animPlayer.Seek(0.0, true);
        }
        _animPlayer.Play(animName, customBlend: blend);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0.0f)
        {
            return;
        }

        if (IsHibernated || !Visible) SetHibernated(false, false);

        float effectiveDamage = Armor > 0.0f
            ? CombatMath.CalculateMitigatedDamage(amount, DamageType.Physical, Armor, 0.0f, 0.0f, 0.0f)
            : amount;

        _health.TakeDamage(effectiveDamage);
        GD.Print($"[DummyEnemy] Hit for {effectiveDamage:0.0} damage! Current HP: {_health.CurrentHealth:0.0}/{_health.MaxHealth:0.0}");
        Core.AudioManager.Instance?.PlaySfx("sfx_enemy_hit");

        TriggerHitFlash(1.0f);

        if (!IsDead)
        {
            var ai = GetNodeOrNull<EnemyAI>("EnemyAI");
            if (CanHitStagger && HitStaggerDuration > 0.0f && ai != null)
            {
                ai.ApplyHitStagger(HitStaggerDuration);
            }
            else if (CanHitStagger && _animPlayer != null)
            {
                string hitAnim = !string.IsNullOrEmpty(HitAnimName) && _animPlayer.HasAnimation(HitAnimName)
                    ? HitAnimName
                    : HitClip;
                if (_animPlayer.HasAnimation(hitAnim))
                {
                    _animPlayer.Seek(0.0, true);
                    _animPlayer.Play(hitAnim, customBlend: 0.05);
                }
            }
        }

        SpawnHitImpactVfx();
    }

    private void SetupHitFlashMaterial()
    {
        if (_hitFlashShader == null || !IsInstanceValid(_hitFlashShader))
        {
            _hitFlashShader = Core.GameManager.GetOrLoadPinnedResource<Shader>(HitFlashShaderPath);
        }

        if (_hitFlashShader != null)
        {
            _hitOverlayMat = new ShaderMaterial
            {
                Shader = _hitFlashShader
            };
            _hitOverlayMat.SetShaderParameter("flash_amount", 0.0f);
        }
    }

    private void SetupEnemyVisuals()
    {
        _visualMeshes.Clear();
        _skeleton = GetNodeOrNull<Skeleton3D>("CharacterModel/Armature/Skeleton3D");
        if (_skeleton == null)
        {
            // KayKit Skeletons or other non-Quaternius models
            var kaykitSkel = GetNodeOrNull<Skeleton3D>("CharacterModel/Rig/Skeleton3D");
            if (kaykitSkel != null)
            {
                _skeleton = kaykitSkel;
                ApplyKayKitVisualCustomizations(kaykitSkel);
            }

            var modelNode = GetNodeOrNull<Node>("CharacterModel");
            if (modelNode != null)
            {
                CollectAllMeshes(modelNode, _visualMeshes);
            }
            foreach (Node child in GetChildren())
            {
                if (child is BoneAttachment3D)
                {
                    CollectAllMeshes(child, _visualMeshes);
                }
            }
            return;
        }

        // 1. Subset SuperHero_Male strictly to [0:head_neck, 4:hands] (or keep torso+feet [0,1,4,6] for tattered Ghoul, full for bare Ghoul)
        var bodyMesh = _skeleton.GetNodeOrNull<MeshInstance3D>("SuperHero_Male");
        if (bodyMesh?.Mesh != null)
        {
            bool useCustomBodyTint = !BodyTint.IsEqualApprox(new Color(0.42f, 0.45f, 0.44f));
            bool isGhoulBareBody = !AttachUndeadModularArmor && !AttachTatteredClothOnly;
            bool isGhoulTattered = !AttachUndeadModularArmor && AttachTatteredClothOnly;

            if (!isGhoulBareBody && !isGhoulTattered && !useCustomBodyTint)
            {
                if (_cachedBodySubsetMesh == null || !IsInstanceValid(_cachedBodySubsetMesh))
                {
                    _cachedBodySubsetMesh = BuildBodySubsetMesh(bodyMesh.Mesh, new[] { 0, 4 }, BodyTint);
                }
                if (_cachedBodySubsetMesh != null)
                {
                    bodyMesh.Mesh = _cachedBodySubsetMesh;
                }
            }
            else
            {
                string subsetKey = isGhoulBareBody ? "bare" : (isGhoulTattered ? "tattered" : "armored");
                var cacheKey = (
                    subsetKey,
                    Mathf.RoundToInt(BodyTint.R * 255.0f),
                    Mathf.RoundToInt(BodyTint.G * 255.0f),
                    Mathf.RoundToInt(BodyTint.B * 255.0f));
                if (!_cachedCustomBodyMeshes.TryGetValue(cacheKey, out var customMesh) || !IsInstanceValid(customMesh))
                {
                    int[] kept = isGhoulBareBody
                        ? new[] { 0, 1, 2, 3, 4, 5, 6 }
                        : (isGhoulTattered ? new[] { 0, 1, 4, 6 } : new[] { 0, 4 });
                    customMesh = BuildBodySubsetMesh(bodyMesh.Mesh, kept, BodyTint);
                    if (customMesh != null)
                    {
                        _cachedCustomBodyMeshes[cacheKey] = customMesh;
                    }
                }
                if (customMesh != null)
                {
                    bodyMesh.Mesh = customMesh;
                }
            }
        }

        // 2. Hide Eyebrows & WarriorHair (helmeted undead) and make Eyes glow
        var eyebrows = _skeleton.GetNodeOrNull<MeshInstance3D>("Eyebrows");
        if (eyebrows != null)
        {
            eyebrows.Visible = false;
        }

        var hair = _skeleton.GetNodeOrNull<MeshInstance3D>("WarriorHair");
        if (hair != null)
        {
            hair.Visible = false;
        }

        var eyes = _skeleton.GetNodeOrNull<MeshInstance3D>("Eyes");
        if (eyes != null)
        {
            bool defaultEyes = EyeGlowColor.IsEqualApprox(new Color(1.0f, 0.22f, 0.06f));
            if (defaultEyes)
            {
                if (_cachedEyesMat == null || !IsInstanceValid(_cachedEyesMat))
                {
                    _cachedEyesMat = CreateEyeGlowMaterial(EyeGlowColor);
                }
                eyes.MaterialOverride = _cachedEyesMat;
            }
            else
            {
                eyes.MaterialOverride = CreateEyeGlowMaterial(EyeGlowColor);
            }
        }

        // 3. Attach cached M2/M6-refitted modular armor + tattered Arms/Legs onto Skeleton3D
        if (AttachUndeadModularArmor || AttachTatteredClothOnly)
        {
            EnsureUndeadArmorTemplates();
            if (_cachedArmorTemplates != null)
            {
                bool customArmorTint = !ArmorTint.IsEqualApprox(new Color(0.32f, 0.15f, 0.14f));
                foreach (var tmpl in _cachedArmorTemplates)
                {
                    if (AttachTatteredClothOnly && !tmpl.IsCloth)
                    {
                        continue;
                    }

                    var attached = new MeshInstance3D
                    {
                        Name = tmpl.Name,
                        Mesh = tmpl.Mesh,
                        Skin = tmpl.Skin,
                        MaterialOverride = tmpl.MaterialOverride
                    };
                    for (int i = 0; i < tmpl.SurfaceOverrides.Length; i++)
                    {
                        if (tmpl.SurfaceOverrides[i] != null)
                        {
                            Material mat = tmpl.SurfaceOverrides[i]!;
                            if (customArmorTint && !tmpl.IsCloth && mat is ShaderMaterial sm)
                            {
                                var tinted = (ShaderMaterial)sm.Duplicate();
                                tinted.SetShaderParameter("tint_color", ArmorTint);
                                mat = tinted;
                            }
                            attached.SetSurfaceOverrideMaterial(i, mat);
                        }
                    }
                    _skeleton.AddChild(attached);
                    attached.Skeleton = new NodePath("..");
                }
            }
        }

        // 4. Override Slot_Head/Helmet (helmet_crusader.glb) to dark charred iron + tarnished blood-bronze
        var helmetRoot = GetNodeOrNull<Node3D>("Slot_Head/Helmet");
        if (helmetRoot != null)
        {
            var helmetMeshes = new List<MeshInstance3D>();
            CollectAllMeshes(helmetRoot, helmetMeshes);
            foreach (var hm in helmetMeshes)
            {
                if (hm.Mesh == null)
                {
                    continue;
                }

                if (hm.Mesh.GetSurfaceCount() > 0)
                {
                    if (_cachedHelmetDomeMat == null || !IsInstanceValid(_cachedHelmetDomeMat))
                    {
                        StandardMaterial3D domeMat = hm.GetActiveMaterial(0) is BaseMaterial3D base0
                            ? (StandardMaterial3D)base0.Duplicate()
                            : new StandardMaterial3D();
                        domeMat.AlbedoColor = new Color(0.20f, 0.19f, 0.22f);
                        domeMat.Metallic = 0.84f;
                        domeMat.Roughness = 0.44f;
                        _cachedHelmetDomeMat = domeMat;
                    }
                    hm.SetSurfaceOverrideMaterial(0, _cachedHelmetDomeMat);
                }

                if (hm.Mesh.GetSurfaceCount() > 1)
                {
                    if (_cachedHelmetTrimMat == null || !IsInstanceValid(_cachedHelmetTrimMat))
                    {
                        StandardMaterial3D trimMat = hm.GetActiveMaterial(1) is BaseMaterial3D base1
                            ? (StandardMaterial3D)base1.Duplicate()
                            : new StandardMaterial3D();
                        trimMat.AlbedoColor = new Color(0.55f, 0.20f, 0.14f);
                        trimMat.Metallic = 0.88f;
                        trimMat.Roughness = 0.34f;
                        _cachedHelmetTrimMat = trimMat;
                    }
                    hm.SetSurfaceOverrideMaterial(1, _cachedHelmetTrimMat);
                }
            }
        }

        // 5. Collect all visible meshes for MaterialOverlay hit-flash
        var charModel = GetNodeOrNull<Node>("CharacterModel");
        if (charModel != null)
        {
            CollectAllMeshes(charModel, _visualMeshes);
        }
        foreach (Node child in GetChildren())
        {
            if (child is BoneAttachment3D)
            {
                CollectAllMeshes(child, _visualMeshes);
            }
        }
    }

    private static StandardMaterial3D CreateEyeGlowMaterial(Color glowColor)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = new Color(glowColor.R * 0.2f, glowColor.G * 0.2f, glowColor.B * 0.2f),
            EmissionEnabled = true,
            Emission = glowColor,
            EmissionEnergyMultiplier = 4.0f,
            Roughness = 0.2f
        };
    }

    private static ArrayMesh? BuildBodySubsetMesh(Mesh sourceMesh, int[] surfaceIndices, Color bodyTint)
    {
        int surfCount = sourceMesh.GetSurfaceCount();
        if (surfCount == 0)
        {
            return null;
        }

        var subsetMesh = new ArrayMesh();
        foreach (int idx in surfaceIndices)
        {
            if (idx < 0 || idx >= surfCount)
            {
                continue;
            }
            int targetIdx = subsetMesh.GetSurfaceCount();
            subsetMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, sourceMesh.SurfaceGetArrays(idx));
            Material? origMat = sourceMesh.SurfaceGetMaterial(idx);
            var mat = new StandardMaterial3D
            {
                AlbedoColor = bodyTint,
                Roughness = 0.88f,
                Metallic = 0.0f,
                MetallicSpecular = 0.22f
            };
            if (origMat is BaseMaterial3D baseOrig && baseOrig.NormalTexture != null)
            {
                mat.NormalEnabled = true;
                mat.NormalTexture = baseOrig.NormalTexture;
            }
            subsetMesh.SurfaceSetMaterial(targetIdx, mat);
        }
        return subsetMesh.GetSurfaceCount() > 0 ? subsetMesh : null;
    }

    private void ApplyKayKitVisualCustomizations(Skeleton3D skel)
    {
        bool hasCustomTint = !KayKitTint.IsEqualApprox(Colors.White);
        bool hasCustomEyes = !EyeGlowColor.IsEqualApprox(new Color(1.0f, 0.22f, 0.06f));
        if (!hasCustomTint && !hasCustomEyes)
        {
            return;
        }

        var meshes = new List<MeshInstance3D>();
        CollectAllMeshes(skel, meshes);
        foreach (var mesh in meshes)
        {
            string mName = mesh.Name.ToString();
            if (mName.Contains("Eyes", StringComparison.OrdinalIgnoreCase))
            {
                if (hasCustomEyes)
                {
                    mesh.MaterialOverride = CreateEyeGlowMaterial(EyeGlowColor);
                }
                continue;
            }

            if (hasCustomTint && mesh.Mesh != null)
            {
                for (int s = 0; s < mesh.Mesh.GetSurfaceCount(); s++)
                {
                    if (mesh.GetActiveMaterial(s) is StandardMaterial3D std)
                    {
                        var dup = (StandardMaterial3D)std.Duplicate();
                        dup.AlbedoColor = dup.AlbedoColor * KayKitTint;
                        mesh.SetSurfaceOverrideMaterial(s, dup);
                    }
                }
            }
        }
    }

    private static void EnsureUndeadArmorTemplates()
    {
        if (_cachedArmorTemplates != null)
        {
            return;
        }

        var list = new List<UndeadArmorTemplate>();
        foreach (string partPath in UndeadArmorPartPaths)
        {
            var partScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(partPath);
            if (partScene == null)
            {
                continue;
            }

            bool isCloth = partPath.Contains("Male_Ranger_Arms.gltf", StringComparison.OrdinalIgnoreCase) ||
                           partPath.Contains("Male_Ranger_Legs.gltf", StringComparison.OrdinalIgnoreCase);

            var tempRoot = partScene.Instantiate<Node3D>();
            var skinnedMeshes = new List<MeshInstance3D>();
            CollectSkinnedMeshes(tempRoot, skinnedMeshes);

            foreach (var srcMesh in skinnedMeshes)
            {
                int surfCount = srcMesh.Mesh?.GetSurfaceCount() ?? 0;
                var overrides = new Material?[surfCount];

                if (srcMesh.MaterialOverride == null &&
                    srcMesh.Mesh != null &&
                    !srcMesh.Name.ToString().Contains("Belt", StringComparison.OrdinalIgnoreCase))
                {
                    Color tint = isCloth ? new Color(0.14f, 0.13f, 0.15f) : new Color(0.32f, 0.15f, 0.14f);
                    float met = isCloth ? 0.06f : 0.78f;
                    float rough = isCloth ? 0.92f : 0.65f;
                    float boost = isCloth ? 1.30f : 1.50f;
                    float bias = isCloth ? 0.06f : 0.12f;

                    for (int i = 0; i < surfCount; i++)
                    {
                        if (srcMesh.GetActiveMaterial(i) is BaseMaterial3D baseMat)
                        {
                            overrides[i] = EquipmentVisuals.GetOrCreateArmorShaderMaterial(
                                baseMat, tint, met, rough, boost, bias);
                        }
                    }
                }

                list.Add(new UndeadArmorTemplate
                {
                    Name = srcMesh.Name.ToString(),
                    IsCloth = isCloth,
                    Mesh = srcMesh.Mesh!,
                    Skin = srcMesh.Skin!,
                    MaterialOverride = srcMesh.MaterialOverride,
                    SurfaceOverrides = overrides
                });
            }

            tempRoot.QueueFree();
        }

        _cachedArmorTemplates = list;
    }

    private void SetupAnimations()
    {
        _animPlayer = GetNodeOrNull<AnimationPlayer>("AnimationPlayer")
                   ?? GetNodeOrNull<AnimationPlayer>("CharacterModel/AnimationPlayer");
        if (_animPlayer == null)
        {
            return;
        }

        _animPlayer.AnimationFinished += OnAnimationFinished;

        bool isQuaterniusRig = GetNodeOrNull<Skeleton3D>("CharacterModel/Armature/Skeleton3D") != null;
        if (isQuaterniusRig)
        {
            var targetLib = _animPlayer.HasAnimationLibrary("")
                ? _animPlayer.GetAnimationLibrary("")
                : new AnimationLibrary();
            if (!_animPlayer.HasAnimationLibrary(""))
            {
                _animPlayer.AddAnimationLibrary("", targetLib);
            }

            EnsureCachedAnimations();
            if (_cachedEnemyAnims != null)
            {
                foreach (var kv in _cachedEnemyAnims)
                {
                    if (targetLib.HasAnimation(kv.Key))
                    {
                        targetLib.RemoveAnimation(kv.Key);
                    }
                    targetLib.AddAnimation(kv.Key, kv.Value);
                }
            }
        }
        else
        {
            foreach (StringName libName in _animPlayer.GetAnimationLibraryList())
            {
                var lib = _animPlayer.GetAnimationLibrary(libName);
                foreach (StringName animName in lib.GetAnimationList())
                {
                    string s = animName.ToString();
                    if (s == "Idle" || s == "Idle_B" || s == "Idle_Combat" ||
                        s.StartsWith("Walking_", StringComparison.Ordinal) ||
                        s.StartsWith("Running_", StringComparison.Ordinal))
                    {
                        var anim = lib.GetAnimation(animName);
                        if (anim != null && anim.LoopMode == Animation.LoopModeEnum.None)
                        {
                            anim.LoopMode = Animation.LoopModeEnum.Linear;
                        }
                    }
                }
            }
        }

        string startIdle = !string.IsNullOrEmpty(IdleAnimName) && _animPlayer.HasAnimation(IdleAnimName)
            ? IdleAnimName
            : IdleClip;
        if (_animPlayer.HasAnimation(startIdle))
        {
            _currentAnimName = startIdle;
            _animPlayer.Play(startIdle);
            double offset = GD.RandRange(0.0, 1.3);
            _animPlayer.Seek(offset, true);
        }
    }

    private static void EnsureCachedAnimations()
    {
        if (_cachedEnemyAnims != null)
        {
            return;
        }

        var cache = new Dictionary<StringName, Animation>();

        void TryAdd(string key, string path, string sourceClip, bool isFbx, bool loop)
        {
            var anim = ExtractClipFromSource(path, sourceClip, isFbx, loop);
            if (anim != null)
            {
                cache[key] = anim;
            }
        }

        TryAdd(IdleClip, AnimationsGltfPath, IdleClip, false, true);
        TryAdd("Zombie_Walk_Fwd", AnimationsGltfPath, "Zombie_Walk_Fwd", false, true);
        TryAdd("Zombie_Scratch", AnimationsGltfPath, "Zombie_Scratch", false, false);
        TryAdd("Idle_Shield", AnimationsGltfPath, "Idle_Shield", false, true);
        TryAdd("Idle_Lantern", AnimationsGltfPath, "Idle_Lantern", false, true);
        TryAdd("Sword_Regular_A", AnimationsGltfPath, "Sword_Regular_A", false, false);
        TryAdd("Sword_Regular_B", AnimationsGltfPath, "Sword_Regular_B", false, false);
        TryAdd("Sword_Regular_C", AnimationsGltfPath, "Sword_Regular_C", false, false);
        TryAdd("Melee_Hook", AnimationsGltfPath, "Melee_Hook", false, false);
        TryAdd("Shield_OneShot", AnimationsGltfPath, "Shield_OneShot", false, false);
        TryAdd("OverhandThrow", AnimationsGltfPath, "OverhandThrow", false, false);
        TryAdd("Jog_Fwd", "res://assets/models/hero/hero_arpg_anims.glb", "Jog_Fwd", false, true);
        TryAdd("Punch_Jab", LocomotionFbxPath, "Rig|Punch_Jab", true, false);
        TryAdd("Death01", LocomotionFbxPath, "Rig|Death01", true, false);
        TryAdd(HitClip, LocomotionFbxPath, "Rig|Hit_Chest", true, false);

        _cachedEnemyAnims = cache;
    }

    private static Animation? ExtractClipFromSource(
        string scenePath,
        string sourceClipName,
        bool isFbx,
        bool loop)
    {
        var sourceScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(scenePath);
        if (sourceScene == null)
        {
            return null;
        }

        Animation? extracted = null;
        var animInst = sourceScene.Instantiate();
        var sourcePlayer = animInst.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
        if (sourcePlayer != null)
        {
            foreach (StringName libName in sourcePlayer.GetAnimationLibraryList())
            {
                var sourceLib = sourcePlayer.GetAnimationLibrary(libName);
                if (!sourceLib.HasAnimation(sourceClipName))
                {
                    continue;
                }

                var anim = (Animation)sourceLib.GetAnimation(sourceClipName).Duplicate();
                for (int t = 0; t < anim.GetTrackCount(); t++)
                {
                    string trackPath = HeroAnimator.ClipHelper.RetargetTrackPath(anim.TrackGetPath(t).ToString(), out bool isRigTrack);
                    if (isRigTrack)
                    {
                        anim.TrackSetPath(t, new NodePath(trackPath));
                    }

                    if (isFbx && anim.TrackGetType(t) == Animation.TrackType.Position3D)
                    {
                        for (int k = 0; k < anim.TrackGetKeyCount(t); k++)
                        {
                            Vector3 pos = (Vector3)anim.TrackGetKeyValue(t, k);
                            anim.TrackSetKeyValue(t, k, pos * 100.0f);
                        }
                    }

                    if (trackPath.EndsWith(":root", StringComparison.Ordinal) &&
                        anim.TrackGetType(t) == Animation.TrackType.Position3D)
                    {
                        for (int k = 0; k < anim.TrackGetKeyCount(t); k++)
                        {
                            anim.TrackSetKeyValue(t, k, Vector3.Zero);
                        }
                    }
                }

                anim.LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
                extracted = anim;
                break;
            }
        }

        animInst.QueueFree();
        return extracted;
    }

    private void OnAnimationFinished(StringName animName)
    {
        string hitName = string.IsNullOrEmpty(HitAnimName) ? HitClip : HitAnimName;
        string idleName = string.IsNullOrEmpty(IdleAnimName) ? IdleClip : IdleAnimName;
        if (!IsDead && (animName == HitClip || animName == hitName) &&
            _animPlayer != null && IsInstanceValid(_animPlayer))
        {
            if (_animPlayer.HasAnimation(idleName))
            {
                _currentAnimName = idleName;
                _animPlayer.Play(idleName, customBlend: 0.12);
            }
            else if (_animPlayer.HasAnimation(IdleClip))
            {
                _currentAnimName = IdleClip;
                _animPlayer.Play(IdleClip, customBlend: 0.12);
            }
        }
    }

    private void ClearHitFlashOverlay()
    {
        foreach (var mesh in _visualMeshes)
        {
            if (IsInstanceValid(mesh))
            {
                mesh.MaterialOverlay = null;
            }
        }
    }

    private void SpawnHitImpactVfx()
    {
        if (!IsInsideTree())
        {
            return;
        }

        SceneTree tree = GetTree();
        if (tree.CurrentScene == null)
        {
            return;
        }

        if (_hitImpactVfxScene == null || !GodotObject.IsInstanceValid(_hitImpactVfxScene))
        {
            _hitImpactVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(HitImpactVfxPath);
        }

        if (_hitImpactVfxScene == null)
        {
            return;
        }

        var vfx = _hitImpactVfxScene.Instantiate<Node3D>();
        vfx.Position = GlobalPosition + new Vector3(0.0f, 1.05f, 0.0f);
        tree.CurrentScene.AddChild(vfx);

        var sparks = vfx.GetNodeOrNull<GpuParticles3D>("Sparks");
        if (sparks != null)
        {
            sparks.Emitting = true;
        }

        var flashRing = vfx.GetNodeOrNull<MeshInstance3D>("FlashRing");
        if (flashRing != null)
        {
            flashRing.SetInstanceShaderParameter("progress", 0.0f);
            flashRing.SetInstanceShaderParameter("fade_alpha", 1.0f);

            var tween = vfx.CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(flashRing, "instance_shader_parameters/progress", 1.0f, 0.24f)
                 .SetTrans(Tween.TransitionType.Cubic)
                 .SetEase(Tween.EaseType.Out);
            tween.TweenProperty(flashRing, "instance_shader_parameters/fade_alpha", 0.0f, 0.24f);
            tween.Chain().TweenInterval(0.16f);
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
            var timer = tree.CreateTimer(0.40f);
            timer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(vfx))
                {
                    vfx.QueueFree();
                }
            };
        }
    }

    private void SpawnEnemyDeathVfx()
    {
        if (!IsInsideTree())
        {
            return;
        }

        SceneTree tree = GetTree();
        if (tree.CurrentScene == null)
        {
            return;
        }

        if (_enemyDeathVfxScene == null || !GodotObject.IsInstanceValid(_enemyDeathVfxScene))
        {
            _enemyDeathVfxScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(EnemyDeathVfxPath);
        }

        if (_enemyDeathVfxScene == null)
        {
            return;
        }

        var vfx = _enemyDeathVfxScene.Instantiate<Node3D>();
        vfx.Position = GlobalPosition;
        tree.CurrentScene.AddChild(vfx);

        var ash = vfx.GetNodeOrNull<GpuParticles3D>("AshEmbers");
        if (ash != null)
        {
            ash.Emitting = true;
        }

        var dissolveRing = vfx.GetNodeOrNull<MeshInstance3D>("DissolveRing");
        if (dissolveRing != null)
        {
            dissolveRing.SetInstanceShaderParameter("dissolve_amount", 0.05f);

            var tween = vfx.CreateTween();
            tween.TweenProperty(dissolveRing, "instance_shader_parameters/dissolve_amount", 1.0f, 0.50f)
                 .SetTrans(Tween.TransitionType.Quad)
                 .SetEase(Tween.EaseType.In);
            tween.TweenInterval(0.20f);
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
            var timer = tree.CreateTimer(0.70f);
            timer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(vfx))
                {
                    vfx.QueueFree();
                }
            };
        }
    }

    private void OnDied()
    {
        GD.Print($"[DummyEnemy] {GetEffectiveDisplayName()} defeated!");
        IsHibernated = false;
        Visible = true;
        if (_animPlayer != null && IsInstanceValid(_animPlayer))
        {
            _animPlayer.Active = true;
        }
        _stunTimer = 0.0f;
        _burnTimer = 0.0f;
        _burnDps = 0.0f;
        _burnTickAccum = 0.0f;
        Core.AudioManager.Instance?.PlaySfx("sfx_enemy_death");
        ClearHitFlashOverlay();
        SpawnEnemyDeathVfx();
        SpawnLoot();

        if (!ResetsOnDeath)
        {
            if (IsInsideTree())
            {
                var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
                if (hero != null)
                {
                    if (XpReward > 0)
                    {
                        hero.Stats?.AddXp(XpReward);
                    }
                    if (GoldDropMax > 0)
                    {
                        int minGold = Mathf.Clamp(GoldDropMin, 0, GoldDropMax);
                        int gold = (int)GD.RandRange(minGold, GoldDropMax);
                        if (gold > 0)
                        {
                            hero.Inventory?.AddGold(gold);
                        }
                    }
                }
            }
            if (PersistSessionDeath)
            {
                string spawnKey = ResolveSessionSpawnKey();
                Core.GameManager.Instance?.MarkEnemyKilledInSession(spawnKey, EnemyTypeId);
            }
            Core.EventBus.Instance?.EmitEnemyKilled(EnemyTypeId, IsBoss);
        }

        var bossCtrl = GetNodeOrNull<BossController>("BossController");
        bossCtrl?.OnBossDied();

        if (ResetsOnDeath)
        {
            Visible = false;
            SetPhysicsProcess(false);
            var collider = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            if (collider != null)
            {
                collider.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
            }

            if (IsInsideTree())
            {
                var timer = GetTree().CreateTimer(Mathf.Max(0.05f, ResetDelay));
                timer.Timeout += () =>
                {
                    if (IsInstanceValid(this))
                    {
                        OnRespawnTimeout();
                    }
                };
            }
        }
        else if ((GetNodeOrNull<EnemyAI>("EnemyAI") != null || bossCtrl != null) && IsInsideTree())
        {
            SetPhysicsProcess(false);
            var collider = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            if (collider != null)
            {
                collider.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
            }

            string deathClip = !string.IsNullOrEmpty(DeathAnimName) ? DeathAnimName : "Death01";
            if (_animPlayer != null && _animPlayer.HasAnimation(deathClip))
            {
                PlayAnimation(deathClip, force: true, blend: 0.10);
            }
            else if (_animPlayer != null && _animPlayer.HasAnimation("Death_A"))
            {
                PlayAnimation("Death_A", force: true, blend: 0.10);
            }

            StartDeathDissolve();

            float freeDelay = bossCtrl != null ? 1.8f : 1.4f;
            var timer = GetTree().CreateTimer(freeDelay);
            timer.Timeout += () =>
            {
                if (IsInstanceValid(this))
                {
                    QueueFree();
                }
            };
        }
        else
        {
            QueueFree();
        }
    }

    private void StartDeathDissolve()
    {
        if (!IsInsideTree())
        {
            return;
        }

        var tween = CreateTween();
        tween.TweenInterval(0.55);
        tween.SetParallel(true);
        tween.TweenProperty(this, "position:y", Position.Y - 1.15f, 0.80)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenProperty(this, "scale", Scale * 0.88f, 0.80)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    private void OnRespawnTimeout()
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || _health == null || !IsInstanceValid(_health))
        {
            return;
        }

        IsHibernated = false;
        _hitFlashTimer = 0.0;
        _stunTimer = 0.0f;
        _burnTimer = 0.0f;
        _burnDps = 0.0f;
        _burnTickAccum = 0.0f;
        ClearHitFlashOverlay();

        _health.ResetHealth();
        Visible = true;
        SetProcess(true);
        SetPhysicsProcess(true);
        if (_animPlayer != null && IsInstanceValid(_animPlayer))
        {
            _animPlayer.Active = true;
        }
        ResetPhysicsInterpolation();
        var collider = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (collider != null)
        {
            collider.Disabled = false;
        }

        if (_animPlayer != null && _animPlayer.HasAnimation(IdleClip))
        {
            _animPlayer.Play(IdleClip);
        }

        GD.Print("[DummyEnemy] Target dummy respawned and ready for combat.");
    }

    private void SpawnLoot()
    {
        if (DropTable == null || !IsInsideTree())
        {
            return;
        }

        var drops = DropTable.RollDrops();
        if (drops.Count == 0)
        {
            return;
        }

        var itemScene = WorldItemScene ?? Core.GameManager.GetOrLoadPinnedResource<PackedScene>("res://scenes/items/WorldItem.tscn");
        if (itemScene == null)
        {
            return;
        }

        SceneTree tree = GetTree();
        Node lootParent = tree.CurrentScene ?? tree.Root;

        foreach (var item in drops)
        {
            var worldItem = itemScene.Instantiate<WorldItem>();
            float angle = (float)GD.RandRange(0.0f, Mathf.Tau);
            float dist = (float)GD.RandRange(0.8f, 1.8f);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, 0.0f, Mathf.Sin(angle) * dist);

            worldItem.Position = GlobalPosition + offset;
            lootParent.AddChild(worldItem);
            worldItem.Initialize(item);

            // Pop-up bounce animation
            float targetY = worldItem.Position.Y;
            worldItem.Position += Vector3.Up * 0.6f;
            var tween = worldItem.CreateTween();
            tween.SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(worldItem, "position:y", targetY, 0.35f);
        }
    }

    private static void CollectSkinnedMeshes(Node node, List<MeshInstance3D> results)
    {
        if (node is MeshInstance3D meshInst && meshInst.Mesh != null && meshInst.Skin != null)
        {
            results.Add(meshInst);
        }
        foreach (Node child in node.GetChildren())
        {
            CollectSkinnedMeshes(child, results);
        }
    }

    private static void CollectAllMeshes(Node node, List<MeshInstance3D> results)
    {
        if (node is MeshInstance3D meshInst && meshInst.Mesh != null)
        {
            results.Add(meshInst);
        }
        foreach (Node child in node.GetChildren())
        {
            CollectAllMeshes(child, results);
        }
    }
}
