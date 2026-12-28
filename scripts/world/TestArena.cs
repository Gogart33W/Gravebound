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
    private static bool _worldShadersPrewarmed;

    private Node3D? _prewarmRoot;
    private int _prewarmFramesRemaining;

    public static void ClearStaticCaches()
    {
        _resourcesPrewarmed = false;
        _worldShadersPrewarmed = false;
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

    private const float MaxWorldLabelDistance = 16.5f;
    private const float MaxLandmarkLabelDistance = 24.0f;
    private const float ReferenceHalfFovTan = 0.4877326f; // tan(26 deg)
    private const float EnemyHibernateDistanceSq = 50.0f * 50.0f;
    private const float EnemyWakeDistanceSq = 46.0f * 46.0f;
    private const float EnemyHideDistanceSq = 85.0f * 85.0f;
    private readonly System.Collections.Generic.List<Label3D> _worldLabels = new();
    private readonly System.Collections.Generic.Dictionary<ulong, (float BasePixelSize, bool IsLandmark)> _labelMeta = new();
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
        _labelMeta.Clear();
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
                lbl.FixedSize = true;
                bool isLandmark = parent is EmberGate || parent is ZoneEntrance;
                _worldLabels.Add(lbl);
                _labelMeta[lbl.GetInstanceId()] = (lbl.PixelSize, isLandmark);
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

        Camera3D? cam = GetViewport()?.GetCamera3D();
        Node3D? hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        Node3D? distRef = (hero != null && IsInstanceValid(hero)) ? hero : cam;
        if (distRef == null || !IsInstanceValid(distRef))
        {
            return;
        }

        bool hasCam = cam != null && IsInstanceValid(cam);
        Vector2 vpSize = hasCam ? cam!.GetViewport().GetVisibleRect().Size : Vector2.Zero;
        float halfFovTan = hasCam ? Mathf.Tan(Mathf.DegToRad(cam!.Fov * 0.5f)) : ReferenceHalfFovTan;
        float fovFactor = halfFovTan > 0.001f ? (halfFovTan / ReferenceHalfFovTan) : 1.0f;

        Rect2 hotbarRect = UI.DebugCombatUI.Instance?.GetBottomHotbarRect() ?? default;
        var topRects = UI.DebugCombatUI.Instance?.GetHudTopExclusionRects();

        Vector3 refPos = distRef.GlobalPosition;
        for (int i = _worldLabels.Count - 1; i >= 0; i--)
        {
            Label3D lbl = _worldLabels[i];
            if (!IsInstanceValid(lbl) || !lbl.IsInsideTree())
            {
                _worldLabels.RemoveAt(i);
                continue;
            }

            if (lbl.GetParent() is Node3D parent3D && !parent3D.Visible)
            {
                lbl.Visible = false;
                continue;
            }

            ulong id = lbl.GetInstanceId();
            (float basePixelSize, bool isLandmark) = _labelMeta.TryGetValue(id, out var meta)
                ? meta
                : (lbl.PixelSize, false);

            float maxDist = isLandmark ? MaxLandmarkLabelDistance : MaxWorldLabelDistance;
            float dist = lbl.GlobalPosition.DistanceTo(refPos);
            if (dist > maxDist)
            {
                lbl.Visible = false;
                continue;
            }

            if (hasCam && cam!.IsPositionBehind(lbl.GlobalPosition))
            {
                lbl.Visible = false;
                continue;
            }

            float tDist = Mathf.Clamp((dist - 6.0f) / Mathf.Max(1.0f, maxDist - 6.0f), 0.0f, 1.0f);
            float distScale = Mathf.Lerp(1.0f, 0.72f, tDist);
            float alpha = 1.0f - Mathf.SmoothStep(0.48f, 1.0f, tDist);
            float effectivePixelSize = basePixelSize * distScale * fovFactor;
            lbl.PixelSize = effectivePixelSize;

            if (hasCam && vpSize.X > 1.0f && vpSize.Y > 1.0f)
            {
                Vector2 screenPos = cam!.UnprojectPosition(lbl.GlobalPosition);
                if (screenPos.X < -45.0f || screenPos.X > vpSize.X + 45.0f ||
                    screenPos.Y < -35.0f || screenPos.Y > vpSize.Y + 35.0f)
                {
                    lbl.Visible = false;
                    continue;
                }

                float screenPxPerUnit = Mathf.Max(0.001f, effectivePixelSize * vpSize.Y / (2.0f * halfFovTan));
                float linePx = lbl.FontSize * screenPxPerUnit;

                string txt = lbl.Text ?? "";
                int lines = 1;
                int maxLen = 0;
                int curLen = 0;
                for (int c = 0; c < txt.Length; c++)
                {
                    if (txt[c] == '\n')
                    {
                        if (curLen > maxLen) maxLen = curLen;
                        curLen = 0;
                        lines++;
                    }
                    else
                    {
                        curLen++;
                    }
                }
                if (curLen > maxLen) maxLen = curLen;

                float halfW = Mathf.Max(28.0f, maxLen * linePx * 0.28f + 10.0f);
                float halfH = Mathf.Max(10.0f, lines * linePx * 0.62f + 4.0f);

                float targetX = Mathf.Clamp(screenPos.X, halfW + 14.0f, vpSize.X - halfW - 14.0f);
                float targetY = Mathf.Clamp(screenPos.Y, halfH + 14.0f, vpSize.Y - halfH - 14.0f);

                if (hotbarRect.Size.X > 1.0f)
                {
                    var labelRect = new Rect2(targetX - halfW, targetY - halfH, halfW * 2.0f, halfH * 2.0f);
                    if (labelRect.Intersects(hotbarRect.Grow(8.0f)))
                    {
                        if (screenPos.Y > hotbarRect.Position.Y + 80.0f)
                        {
                            alpha = 0.0f;
                        }
                        else
                        {
                            targetY = Mathf.Max(halfH + 14.0f, Mathf.Min(targetY, hotbarRect.Position.Y - halfH - 10.0f));
                        }
                    }
                }

                if (alpha > 0.01f && topRects != null)
                {
                    for (int r = 0; r < topRects.Count; r++)
                    {
                        var labelRect = new Rect2(targetX - halfW, targetY - halfH, halfW * 2.0f, halfH * 2.0f);
                        if (labelRect.Intersects(topRects[r].Grow(6.0f)))
                        {
                            float pushedY = topRects[r].End.Y + halfH + 8.0f;
                            if (hotbarRect.Size.X > 1.0f && pushedY + halfH > hotbarRect.Position.Y - 8.0f)
                            {
                                alpha = 0.0f;
                                break;
                            }
                            targetY = Mathf.Max(targetY, pushedY);
                        }
                    }
                }

                lbl.Offset = new Vector2(
                    (targetX - screenPos.X) / screenPxPerUnit,
                    (screenPos.Y - targetY) / screenPxPerUnit);
            }
            else
            {
                lbl.Offset = Vector2.Zero;
            }

            if (alpha <= 0.01f)
            {
                lbl.Visible = false;
                continue;
            }

            lbl.Visible = true;
            lbl.Modulate = new Color(lbl.Modulate.R, lbl.Modulate.G, lbl.Modulate.B, alpha);
            lbl.OutlineModulate = new Color(lbl.OutlineModulate.R, lbl.OutlineModulate.G, lbl.OutlineModulate.B, alpha);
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
        _labelMeta.Clear();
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

        UpdateWorldLabelDistances();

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
        bool needCombatPrewarm = !_resourcesPrewarmed;
        bool needWorldPrewarm = !_worldShadersPrewarmed && DisplayServer.GetName() != "headless";
        if (!needCombatPrewarm && !needWorldPrewarm)
        {
            return;
        }

        var terrainMesh = GetNodeOrNull<MeshInstance3D>("NavigationRegion3D/TerrainBody/TerrainMesh");
        var waterMesh = GetNodeOrNull<MeshInstance3D>("RiverWater");
        var foliageRoot = GetNodeOrNull<Node3D>("FoliageMultiMeshes");
        bool hasWorldVisuals = terrainMesh != null || waterMesh != null || foliageRoot != null;
        if (!needCombatPrewarm && !hasWorldVisuals)
        {
            return;
        }

        var hero = GetTree().GetFirstNodeInGroup("Hero") as Node3D;
        Vector3 prewarmPos = (hero != null && IsInstanceValid(hero))
            ? hero.GlobalPosition + new Vector3(0.0f, 0.05f, 0.0f)
            : new Vector3(0.0f, 0.05f, 0.0f);

        // Spawn a microscopic batch inside the camera frustum once per session so Vulkan Forward+
        // compiles all combat VFX, GPUParticles3D, armor, hit-flash, loot-pillar, terrain, water,
        // and foliage MultiMesh pipelines on load without runtime frame hitches.
        _prewarmRoot = new Node3D
        {
            Name = "PrewarmBatch",
            Position = prewarmPos,
            Scale = new Vector3(0.001f, 0.001f, 0.001f)
        };
        AddChild(_prewarmRoot);
        _prewarmFramesRemaining = 3;
        SetProcess(true);

        if (needCombatPrewarm)
        {
            _resourcesPrewarmed = true;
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

        if (needWorldPrewarm && hasWorldVisuals)
        {
            _worldShadersPrewarmed = true;
            var unitBox = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.05f) };

            void AddMeshMaterialPrewarm(MeshInstance3D? source)
            {
                if (source == null) return;
                Material? mat = source.MaterialOverride;
                if (mat == null && source.Mesh != null && source.Mesh.GetSurfaceCount() > 0)
                {
                    mat = source.Mesh.SurfaceGetMaterial(0);
                }
                if (mat == null) return;
                _prewarmRoot.AddChild(new MeshInstance3D
                {
                    Mesh = unitBox,
                    MaterialOverride = mat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }

            AddMeshMaterialPrewarm(terrainMesh);
            AddMeshMaterialPrewarm(waterMesh);

            if (foliageRoot != null)
            {
                var seen = new System.Collections.Generic.HashSet<(ulong MatId, int ShadowMode)>();
                foreach (Node child in foliageRoot.GetChildren())
                {
                    if (child is not MultiMeshInstance3D mmi || mmi.Multimesh == null)
                    {
                        continue;
                    }
                    int shadowMode = (int)mmi.CastShadow;
                    if (mmi.MaterialOverride != null)
                    {
                        var key = (mmi.MaterialOverride.GetInstanceId(), shadowMode);
                        if (seen.Add(key))
                        {
                            SpawnPrewarmMultiMesh(unitBox, mmi.MaterialOverride, mmi.CastShadow);
                        }
                    }
                    else if (mmi.Multimesh.Mesh != null)
                    {
                        int surfaces = mmi.Multimesh.Mesh.GetSurfaceCount();
                        for (int s = 0; s < surfaces; s++)
                        {
                            var mat = mmi.Multimesh.Mesh.SurfaceGetMaterial(s);
                            if (mat == null) continue;
                            var key = (mat.GetInstanceId(), shadowMode);
                            if (seen.Add(key))
                            {
                                SpawnPrewarmMultiMesh(unitBox, mat, mmi.CastShadow);
                            }
                        }
                    }
                }
            }
        }
    }

    private void SpawnPrewarmMultiMesh(Mesh mesh, Material mat, GeometryInstance3D.ShadowCastingSetting shadowMode)
    {
        if (_prewarmRoot == null) return;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            InstanceCount = 1,
            Mesh = mesh,
            CustomAabb = new Aabb(new Vector3(-0.1f, -0.1f, -0.1f), new Vector3(0.2f, 0.2f, 0.2f))
        };
        mm.SetInstanceTransform(0, Transform3D.Identity);
        _prewarmRoot.AddChild(new MultiMeshInstance3D
        {
            Multimesh = mm,
            MaterialOverride = mat,
            CastShadow = shadowMode,
            CustomAabb = mm.CustomAabb
        });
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

        if (scenePath == CleaveVfxPath)
        {
            var arcMesh = inst.GetNodeOrNull<MeshInstance3D>("ArcMesh");
            if (arcMesh != null)
            {
                arcMesh.SetInstanceShaderParameter("arc_angle_rad", 2.618f);
                arcMesh.SetInstanceShaderParameter("sweep_progress", 0.5f);
                arcMesh.SetInstanceShaderParameter("fade_alpha", 1.0f);
            }
        }

        var particles = inst.GetNodeOrNull<GpuParticles3D>(particlesNodeName);
        if (particles != null)
        {
            particles.Emitting = true;
        }
    }
}
