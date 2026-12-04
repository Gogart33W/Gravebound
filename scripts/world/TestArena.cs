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
    private const string ArmorShaderPath = "res://scenes/items/visuals/armor_metal_variant.gdshader";
    private const string HitFlashShaderPath = "res://assets/shaders/hit_flash_overlay.gdshader";
    private const string RangerAlbedoPath = "res://assets/models/equipment/modular_outfits/T_Ranger_BaseColor.png";
    private const string RangerNormalPath = "res://assets/models/equipment/modular_outfits/T_Ranger_Normal.png";
    private const string RangerOrmPath = "res://assets/models/equipment/modular_outfits/T_Ranger_ORM.png";

    private Node3D? _prewarmRoot;
    private int _prewarmFramesRemaining;

    public string GetEffectiveZoneId()
    {
        if (!string.IsNullOrEmpty(ZoneId)) return ZoneId;
        string path = SceneFilePath ?? "";
        if (path.EndsWith("HubOakhaven.tscn")) return "hub_oakhaven";
        if (path.EndsWith("TestArena.tscn")) return "test_arena";
        if (path.EndsWith("Ashgraves.tscn")) return "ashgraves";
        if (path.EndsWith("LostCatacombs.tscn")) return "lost_catacombs";
        if (path.EndsWith("ObsidianNecropolis.tscn")) return "obsidian_necropolis";
        return Name.ToString().ToLowerInvariant();
    }

    public string GetEffectiveZoneDisplayName()
    {
        if (!string.IsNullOrEmpty(ZoneDisplayName)) return ZoneDisplayName;
        return GetEffectiveZoneId() switch
        {
            "hub_oakhaven" => "Oakhaven Bastion",
            "test_arena" => "Training Arena",
            "ashgraves" => "The Ashgraves",
            "lost_catacombs" => "The Lost Catacombs",
            "obsidian_necropolis" => "The Obsidian Necropolis",
            _ => Name.ToString()
        };
    }

    public override void _Ready()
    {
        var navRegion = GetNodeOrNull<NavigationRegion3D>("NavigationRegion3D");
        if (navRegion != null)
        {
            if (navRegion.NavigationMesh == null)
            {
                navRegion.NavigationMesh = new NavigationMesh
                {
                    GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders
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
                RenderingServer.EnvironmentSsaoQuality.Low,
                true,
                0.5f,
                1,
                50.0f,
                300.0f);
        }

        PrewarmResources();
        CallDeferred(nameof(NotifyZoneEntered));
    }

    private void NotifyZoneEntered()
    {
        string zoneId = GetEffectiveZoneId();
        Core.EventBus.Instance?.EmitZoneEntered(zoneId);
        string trackName = zoneId switch
        {
            "hub_oakhaven" => "mus_hub",
            "ashgraves" or "test_arena" => "mus_ashgraves",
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
                    "ПРОБУДЖЕННЯ В ПОПЕЛІ",
                    "Ольгерд: «Якщо чуєш мене — ти ще належиш Ордену. Знищ 5 скелетів і йди на схід, до Оукхейвена.»",
                    5.0f);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_prewarmRoot == null)
        {
            SetProcess(false);
            return;
        }

        _prewarmFramesRemaining--;
        if (_prewarmFramesRemaining <= 0)
        {
            if (IsInstanceValid(_prewarmRoot))
            {
                _prewarmRoot.QueueFree();
            }
            _prewarmRoot = null;
            SetProcess(false);
        }
    }

    private void PrewarmResources()
    {
        // Spawn a microscopic batch inside the camera frustum for 3 frames so Vulkan Forward+
        // compiles all combat VFX, GPUParticles3D, armor, hit-flash, and WorldItem pipelines on load.
        _prewarmRoot = new Node3D
        {
            Name = "PrewarmBatch",
            Position = new Vector3(0.0f, 0.05f, 0.0f),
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

        if (ResourceLoader.Exists(WorldItemPath))
        {
            var wiPacked = GD.Load<PackedScene>(WorldItemPath);
            if (wiPacked != null)
            {
                var wi = wiPacked.Instantiate();
                _prewarmRoot.AddChild(wi);
                string sampleItemPath = ResourceLoader.Exists("res://data/items/ring_of_flame.tres")
                    ? "res://data/items/ring_of_flame.tres"
                    : "res://data/items/sword_rusty.tres";
                if (wi is Gravebound.Items.WorldItem worldItem &&
                    ResourceLoader.Exists(sampleItemPath))
                {
                    var sampleItem = GD.Load<Gravebound.Items.ItemData>(sampleItemPath);
                    if (sampleItem != null)
                    {
                        worldItem.Initialize(sampleItem);
                    }
                }
                if (wi is Area3D wiArea)
                {
                    wiArea.Monitoring = false;
                    wiArea.Monitorable = false;
                }
                if (wi.IsInGroup("WorldItems"))
                {
                    wi.RemoveFromGroup("WorldItems");
                }
                var labelSprite = wi.GetNodeOrNull<Sprite3D>("LabelSprite");
                if (labelSprite != null)
                {
                    labelSprite.PixelSize = 0.00001f;
                }
                var glow = wi.GetNodeOrNull<OmniLight3D>("GlowLight");
                if (glow != null)
                {
                    glow.LightEnergy = 0.001f;
                }
            }
        }

        var shaderBox = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.05f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        if (ResourceLoader.Exists(ArmorShaderPath))
        {
            var armorShader = GD.Load<Shader>(ArmorShaderPath);
            if (armorShader != null)
            {
                var armorMat = new ShaderMaterial { Shader = armorShader };
                if (ResourceLoader.Exists(RangerAlbedoPath))
                    armorMat.SetShaderParameter("albedo_tex", GD.Load<Texture2D>(RangerAlbedoPath));
                if (ResourceLoader.Exists(RangerNormalPath))
                    armorMat.SetShaderParameter("normal_tex", GD.Load<Texture2D>(RangerNormalPath));
                if (ResourceLoader.Exists(RangerOrmPath))
                    armorMat.SetShaderParameter("orm_tex", GD.Load<Texture2D>(RangerOrmPath));
                shaderBox.MaterialOverride = armorMat;
            }
        }

        if (ResourceLoader.Exists(HitFlashShaderPath))
        {
            var flashShader = GD.Load<Shader>(HitFlashShaderPath);
            if (flashShader != null)
            {
                var flashMat = new ShaderMaterial { Shader = flashShader };
                flashMat.SetShaderParameter("flash_amount", 0.5f);
                shaderBox.MaterialOverlay = flashMat;
            }
        }

        _prewarmRoot.AddChild(shaderBox);
    }

    private void SpawnPrewarmVfx(string scenePath, string particlesNodeName)
    {
        if (_prewarmRoot == null || !ResourceLoader.Exists(scenePath))
        {
            return;
        }

        var packed = GD.Load<PackedScene>(scenePath);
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
