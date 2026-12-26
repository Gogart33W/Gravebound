using Godot;

namespace Gravebound.World;

public partial class TestArena : Node3D
{
    [Export] public string ZoneId { get; set; } = "";
    [Export] public string ZoneDisplayName { get; set; } = "";

    private const string CleaveVfxPath = "res://scenes/vfx/CleaveSlashVFX.tscn";
    private const string DashVfxPath = "res://scenes/vfx/DashTrailVFX.tscn";
    private const string HitImpactVfxPath = "res://scenes/vfx/HitImpactVFX.tscn";
    private const string EnemyDeathVfxPath = "res://scenes/vfx/EnemyDeathVFX.tscn";
    private const string FlameProjectilePath = "res://scenes/vfx/FlameProjectile.tscn";
    private const string OrderCryVfxPath = "res://scenes/vfx/OrderCryVFX.tscn";
    private const string WorldItemPath = "res://scenes/items/WorldItem.tscn";
    private const string LootPillarShaderPath = "res://assets/shaders/loot_pillar.gdshader";
    private const string ArmorShaderPath = "res://scenes/items/visuals/armor_metal_variant.gdshader";
    private const string HitFlashShaderPath = "res://assets/shaders/hit_flash_overlay.gdshader";
    private const string RangerAlbedoPath = "res://assets/models/equipment/modular_outfits/T_Ranger_BaseColor.png";
    private const string RangerNormalPath = "res://assets/models/equipment/modular_outfits/T_Ranger_Normal.png";
    private const string RangerOrmPath = "res://assets/models/equipment/modular_outfits/T_Ranger_ORM.png";

    private static bool _resourcesPrewarmed;

    private Node3D? _prewarmRoot;
    private int _prewarmFramesRemaining;

    public static void ClearStaticCaches()
    {
        _resourcesPrewarmed = false;
    }

    public string GetEffectiveZoneId()
    {
        if (!string.IsNullOrEmpty(ZoneId)) return ZoneId;
        string path = SceneFilePath ?? "";
        if (path.EndsWith("ValgardOverworld.tscn")) return "ashgraves";
        if (path.EndsWith("HubOakhaven.tscn")) return "hub_oakhaven";
        if (path.EndsWith("TestArena.tscn")) return "test_arena";
        if (path.EndsWith("Ashgraves.tscn")) return "ashgraves";
        if (path.EndsWith("LostCatacombs.tscn")) return "lost_catacombs";
        if (path.EndsWith("Act2_Cragpass.tscn")) return "whispering_woods";
        if (path.EndsWith("Act3_Rotmire.tscn")) return "rotmire";
        if (path.EndsWith("ObsidianNecropolis.tscn")) return "obsidian_necropolis";
        return Name.ToString().ToLowerInvariant();
    }

    public string GetEffectiveZoneDisplayName()
    {
        if (!string.IsNullOrEmpty(ZoneDisplayName)) return ZoneDisplayName;
        return Core.SaveSerializationHelper.GetZoneDisplayName(GetEffectiveZoneId(), SceneFilePath);
    }

    public override void _Ready()
    {
        if (!string.IsNullOrEmpty(SceneFilePath))
        {
            Core.GameManager.GetOrLoadPinnedScene(SceneFilePath);
        }

        var navRegion = GetNodeOrNull<NavigationRegion3D>("NavigationRegion3D");
        if (navRegion != null)
        {
            if (navRegion.NavigationMesh == null)
            {
                navRegion.NavigationMesh = new NavigationMesh
                {
                    GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
                    CellSize = 0.5f,
                    CellHeight = 0.25f
                };
            }

            if (navRegion.NavigationMesh.GetPolygonCount() == 0)
            {
                navRegion.BakeNavigationMesh(onThread: false);
            }
        }

        if (DisplayServer.GetName() != "headless")
        {
            RenderingServer.EnvironmentSetSsaoQuality(
                RenderingServer.EnvironmentSsaoQuality.VeryLow,
                true,
                0.5f,
                1,
                40.0f,
                160.0f);
        }

        PrewarmResources();
        CallDeferred(nameof(CollectWorldLabels));
        CallDeferred(nameof(NotifyZoneEntered));
        CallDeferred(nameof(UpdateEnemyHibernation));
        SetProcess(true);
    }

    private const float MaxWorldLabelDistanceSq = 22.0f * 22.0f;
    private const float EnemyHibernateDistanceSq = 45.0f * 45.0f;
    private const float EnemyWakeDistanceSq = 42.0f * 42.0f;
    private const float EnemyHideDistanceSq = 55.0f * 55.0f;
    private readonly System.Collections.Generic.List<Label3D> _worldLabels = new();
    private double _labelCullTimer;
    private double _enemyHibernateTimer;
    private Vector3 _lastHibernateHeroPos = new(float.NaN, float.NaN, float.NaN);

    private void UpdateEnemyHibernation()
    {
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        if (hero == null || !IsInstanceValid(hero))
        {
            return;
        }

        Vector3 heroPos = hero.GlobalPosition;
        _lastHibernateHeroPos = heroPos;
        foreach (Node node in GetTree().GetNodesInGroup("Enemies"))
        {
            if (node is not Actors.DummyEnemy enemy || !IsInstanceValid(enemy) || enemy.IsDead)
            {
                continue;
            }
            if (enemy.IsBoss || enemy.GetNodeOrNull<Actors.BossController>("BossController") != null)
            {
                continue;
            }

            Vector3 ep = enemy.GlobalPosition;
            float dx = ep.X - heroPos.X;
            float dz = ep.Z - heroPos.Z;
            float distSq = dx * dx + dz * dz;

            if (distSq <= EnemyWakeDistanceSq)
            {
                if (enemy.IsHibernated || !enemy.Visible)
                {
                    enemy.SetHibernated(false, false);
                }
            }
            else if (distSq > EnemyHibernateDistanceSq)
            {
                enemy.SetHibernated(true, distSq > EnemyHideDistanceSq);
            }
            else if (!enemy.Visible)
            {
                enemy.SetHibernated(enemy.IsHibernated, false);
            }
        }
    }

    private void CollectWorldLabels()
    {
        _worldLabels.Clear();
        CollectLabelsRecursive(this);
        UpdateWorldLabelDistances();
    }

    private void CollectLabelsRecursive(Node node)
    {
        if (node is Label3D lbl)
        {
            Node? parent = lbl.GetParent();
            if (lbl.Visible && parent is not Items.WorldItem && !(parent is NPC.MerchantNPC && lbl.Name == "QuestMarker"))
            {
                lbl.NoDepthTest = false;
                _worldLabels.Add(lbl);
            }
        }
        foreach (Node child in node.GetChildren())
        {
            CollectLabelsRecursive(child);
        }
    }

    private void UpdateWorldLabelDistances()
    {
        if (_worldLabels.Count == 0)
        {
            return;
        }

        Node3D? refNode = GetViewport()?.GetCamera3D();
        if (refNode == null || !IsInstanceValid(refNode))
        {
            refNode = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        }
        if (refNode == null || !IsInstanceValid(refNode))
        {
            return;
        }

        Vector3 refPos = refNode.GlobalPosition;
        for (int i = _worldLabels.Count - 1; i >= 0; i--)
        {
            Label3D lbl = _worldLabels[i];
            if (!IsInstanceValid(lbl) || !lbl.IsInsideTree())
            {
                _worldLabels.RemoveAt(i);
                continue;
            }
            lbl.Visible = lbl.GlobalPosition.DistanceSquaredTo(refPos) <= MaxWorldLabelDistanceSq;
        }
    }

    public override void _ExitTree()
    {
        if (_prewarmRoot != null && IsInstanceValid(_prewarmRoot))
        {
            _prewarmRoot.QueueFree();
        }
        _prewarmRoot = null;
        _worldLabels.Clear();
        SetProcess(false);
    }

    private void NotifyZoneEntered()
    {
        var hero = GetTree().GetFirstNodeInGroup("Hero") as Actors.HeroController;
        RegionTrigger? activeRegion = RegionTrigger.FindBestTriggerForHero(this, hero);

        string zoneId = activeRegion != null && !string.IsNullOrEmpty(activeRegion.ZoneId)
            ? activeRegion.ZoneId
            : GetEffectiveZoneId();

        Core.EventBus.Instance?.EmitZoneEntered(zoneId);
        string trackName = activeRegion != null && !string.IsNullOrEmpty(activeRegion.MusicTrack)
            ? activeRegion.MusicTrack
            : zoneId switch
            {
                "hub_oakhaven" => "mus_hub",
                "ashgraves" or "deadwood_forest" or "deadwood_road" or "whispering_woods" or "catacombs_foothills" or "rotmire" or "test_arena" => "mus_ashgraves",
                "necropolis_ridge" => "mus_necropolis",
                "lost_catacombs" => "mus_catacombs",
                "obsidian_necropolis" => "mus_necropolis",
                _ => $"mus_{zoneId}"
            };
        Core.AudioManager.Instance?.PlayMusic(trackName);

        if (zoneId == "ashgraves" && Quests.QuestManager.Instance != null)
        {
            var qm = Quests.QuestManager.Instance;
            if (!qm.IsQuestStarted("quest_wake") && !qm.IsQuestCompleted("quest_wake"))
            {
                qm.AcceptQuest("quest_wake");
                Core.AudioManager.Instance?.PlayVo("vo_olgerd_wake");
                UI.DebugCombatUI.ShowGlobalBanner(
                    "AWAKENING IN ASH",
                    "Olgerd: \"If you can hear me, you still belong to the Order. Slay 5 skeletons and march east to Oakhaven.\"",
                    5.0f);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_prewarmRoot != null)
        {
            _prewarmFramesRemaining--;
            if (_prewarmFramesRemaining <= 0)
            {
                if (IsInstanceValid(_prewarmRoot))
                {
                    _prewarmRoot.QueueFree();
                }
                _prewarmRoot = null;
            }
        }

        _labelCullTimer -= delta;
        if (_labelCullTimer <= 0.0)
        {
            _labelCullTimer = 0.15;
            UpdateWorldLabelDistances();
        }

        _enemyHibernateTimer -= delta;
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        bool heroTeleported = hero != null && IsInstanceValid(hero) &&
            (float.IsNaN(_lastHibernateHeroPos.X) || _lastHibernateHeroPos.DistanceSquaredTo(hero.GlobalPosition) > 144.0f);
        if (heroTeleported || _enemyHibernateTimer <= 0.0)
        {
            _enemyHibernateTimer = 0.25;
            UpdateEnemyHibernation();
        }
    }

    private void PrewarmResources()
    {
        if (_resourcesPrewarmed)
        {
            return;
        }
        _resourcesPrewarmed = true;

        var hero = GetTree().GetFirstNodeInGroup("Hero") as Node3D;
        Vector3 prewarmPos = (hero != null && IsInstanceValid(hero))
            ? hero.GlobalPosition + new Vector3(0.0f, 0.05f, 0.0f)
            : new Vector3(0.0f, 0.05f, 0.0f);

        // Spawn a microscopic batch inside the camera frustum once per session so Vulkan Forward+
        // compiles all combat VFX, GPUParticles3D, armor, hit-flash, and loot-pillar pipelines on load.
        _prewarmRoot = new Node3D
        {
            Name = "PrewarmBatch",
            Position = prewarmPos,
            Scale = new Vector3(0.001f, 0.001f, 0.001f)
        };
        AddChild(_prewarmRoot);
        _prewarmFramesRemaining = 3;
        SetProcess(true);

        SpawnPrewarmVfx(CleaveVfxPath, "Sparks");
        SpawnPrewarmVfx(DashVfxPath, "WakeParticles");
        SpawnPrewarmVfx(HitImpactVfxPath, "Sparks");
        SpawnPrewarmVfx(EnemyDeathVfxPath, "AshEmbers");
        SpawnPrewarmVfx(FlameProjectilePath, "EmberParticles");
        SpawnPrewarmVfx(OrderCryVfxPath, "AuraSparks");

        // Prewarm WorldItem.tscn (Label3D + VisualPouch + LootPillar) inside the frustum without SubViewport churn.
        var worldItemScene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(WorldItemPath);
        if (worldItemScene != null)
        {
            var prewarmItem = worldItemScene.Instantiate<Node3D>();
            if (prewarmItem != null)
            {
                var col = prewarmItem.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
                if (col != null) col.Disabled = true;
                var pillar = prewarmItem.GetNodeOrNull<MeshInstance3D>("LootPillar");
                if (pillar != null) pillar.Visible = true;
                var lbl = prewarmItem.GetNodeOrNull<Label3D>("Label3D");
                if (lbl != null)
                {
                    lbl.Text = "WARMUP";
                    lbl.Visible = true;
                }
                _prewarmRoot.AddChild(prewarmItem);
            }
        }

        var shaderBox = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.05f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        var armorShader = Core.GameManager.GetOrLoadPinnedResource<Shader>(ArmorShaderPath);
        if (armorShader != null)
        {
            var armorMat = new ShaderMaterial { Shader = armorShader };
            var albedoTex = Core.GameManager.GetOrLoadPinnedResource<Texture2D>(RangerAlbedoPath);
            if (albedoTex != null) armorMat.SetShaderParameter("albedo_tex", albedoTex);
            var normalTex = Core.GameManager.GetOrLoadPinnedResource<Texture2D>(RangerNormalPath);
            if (normalTex != null) armorMat.SetShaderParameter("normal_tex", normalTex);
            var ormTex = Core.GameManager.GetOrLoadPinnedResource<Texture2D>(RangerOrmPath);
            if (ormTex != null) armorMat.SetShaderParameter("orm_tex", ormTex);
            shaderBox.MaterialOverride = armorMat;
        }

        var flashShader = Core.GameManager.GetOrLoadPinnedResource<Shader>(HitFlashShaderPath);
        if (flashShader != null)
        {
            var flashMat = new ShaderMaterial { Shader = flashShader };
            flashMat.SetShaderParameter("flash_amount", 0.5f);
            shaderBox.MaterialOverlay = flashMat;
        }

        _prewarmRoot.AddChild(shaderBox);
    }

    private void SpawnPrewarmVfx(string scenePath, string particlesNodeName)
    {
        if (_prewarmRoot == null)
        {
            return;
        }

        var packed = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(scenePath);
        if (packed == null)
        {
            return;
        }

        var inst = packed.Instantiate<Node3D>();
        _prewarmRoot.AddChild(inst);
        if (scenePath == FlameProjectilePath || inst is Area3D)
        {
            inst.SetPhysicsProcess(false);
            if (inst is Area3D area)
            {
                area.Monitoring = false;
                area.Monitorable = false;
            }
        }

        var particles = inst.GetNodeOrNull<GpuParticles3D>(particlesNodeName);
        if (particles != null)
        {
            particles.Emitting = true;
        }
    }
}
