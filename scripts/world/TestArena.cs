using Godot;

namespace Gravebound.World;

public partial class TestArena : Node3D
{
    [Export] public string ZoneId { get; set; } = "";
    [Export] public string ZoneDisplayName { get; set; } = "";
    [Export] public float SceneFadeInSeconds { get; set; } = 1.0f;
    [Export] public float AwakeningVoDelaySeconds { get; set; } = 1.2f;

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
    private Core.SpectatorCamera? _spectatorCamera;
    private bool _shownSpectatorExitSaveNotice;
    private CanvasLayer? _entryFadeLayer;
    private Tween? _entryFadeTween;
    private int _awakeningSequenceId;

    public static void ClearStaticCaches()
    {
        _resourcesPrewarmed = false;
        _worldShadersPrewarmed = false;
    }

    public string GetEffectiveZoneId()
    {
        if (!string.IsNullOrEmpty(ZoneId)) return ZoneId;
        string path = SceneFilePath ?? "";
        if (path.EndsWith("PrologueTower.tscn")) return "prologue_tower";
        if (path.EndsWith("ValgardOverworld.tscn")) return "ashgraves";
        if (path.EndsWith("HighlandBarrow.tscn")) return "highland_barrow";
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

    public Core.SpectatorCamera? GetSpectatorCamera() => _spectatorCamera;

    public Vector3 GetStreamingFocusPosition()
    {
        if (Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            Camera3D? cam = GetViewport()?.GetCamera3D();
            if (cam != null && IsInstanceValid(cam))
            {
                return cam.GlobalPosition;
            }
            if (_spectatorCamera != null && IsInstanceValid(_spectatorCamera))
            {
                return _spectatorCamera.GlobalPosition;
            }
        }

        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        if (hero != null && IsInstanceValid(hero))
        {
            return hero.GlobalPosition;
        }

        Camera3D? fallbackCam = GetViewport()?.GetCamera3D();
        if (fallbackCam != null && IsInstanceValid(fallbackCam))
        {
            return fallbackCam.GlobalPosition;
        }

        return Vector3.Zero;
    }

    private Core.SpectatorCamera EnsureSpectatorCamera()
    {
        if (_spectatorCamera != null && IsInstanceValid(_spectatorCamera))
        {
            return _spectatorCamera;
        }

        _spectatorCamera = GetNodeOrNull<Core.SpectatorCamera>("SpectatorCamera");
        if (_spectatorCamera == null)
        {
            _spectatorCamera = new Core.SpectatorCamera { Name = "SpectatorCamera" };
            AddChild(_spectatorCamera);
        }

        return _spectatorCamera;
    }

    public void ToggleSpectatorMode()
    {
        var gm = Core.GameManager.Instance;
        if (gm == null)
        {
            return;
        }

        bool nextSpectator = !gm.IsSpectatorMode;
        gm.IsSpectatorSession = true;
        ApplySpectatorMode(nextSpectator, snapHeroToCamera: !nextSpectator, fromInitialSpawn: false);
    }

    private void ApplySpectatorMode(bool spectatorMode, bool snapHeroToCamera, bool fromInitialSpawn)
    {
        var gm = Core.GameManager.Instance;
        if (gm != null)
        {
            gm.IsSpectatorMode = spectatorMode;
        }

        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as Actors.HeroController;
        var isoCam = GetNodeOrNull<Core.IsoCamera>("IsoCameraRig")
            ?? FindChild("IsoCameraRig", true, false) as Core.IsoCamera;
        Core.SpectatorCamera specCam = EnsureSpectatorCamera();

        if (spectatorMode)
        {
            _shownSpectatorExitSaveNotice = false;
            gm?.CancelPendingDeathRespawn();
            if (hero != null && IsInstanceValid(hero) && hero.IsDead)
            {
                hero.ResetForRespawn();
                if (gm != null)
                {
                    gm.CurrentHealth = hero.HealthComp?.MaxHealth ?? 100.0f;
                    gm.CurrentMana = hero.ResourceComp?.MaxResource ?? 100.0f;
                }
            }
            UI.DebugCombatUI.Instance?.HideDeathOverlay();

            foreach (Node node in GetTree().GetNodesInGroup("Bosses"))
            {
                if (node is Actors.BossController boss && IsInstanceValid(boss) && boss.IsEngaged)
                {
                    boss.ResetEncounter();
                }
            }

            Transform3D startTf;
            float fov = 52.0f;
            Camera3D? isoCam3D = isoCam?.GetCamera3D();
            if (isoCam3D != null && IsInstanceValid(isoCam3D))
            {
                fov = isoCam3D.Fov;
                startTf = isoCam3D.GlobalTransform;
                if (fromInitialSpawn)
                {
                    startTf.Origin += startTf.Basis.Z * 3.5f + new Vector3(0.0f, 2.0f, 0.0f);
                }
            }
            else
            {
                Node3D? spawn = GetNodeOrNull<Node3D>("HeroSpawn") ?? hero;
                Vector3 target = spawn != null ? spawn.GlobalPosition : Vector3.Zero;
                startTf = new Transform3D(Basis.Identity, target + new Vector3(-4.0f, 10.0f, 10.0f))
                    .LookingAt(target, Vector3.Up);
            }

            isoCam?.SetCameraActive(false);
            hero?.SetSpectatorInactive(true);
            specCam.ActivateFromTransform(startTf, fov);
        }
        else
        {
            Vector3 camPos = IsInstanceValid(specCam) ? specCam.GlobalPosition : GetStreamingFocusPosition();
            specCam.SetActive(false);

            if (hero != null && IsInstanceValid(hero))
            {
                if (snapHeroToCamera)
                {
                    Vector3 groundPos = ResolveSafeGroundPosition(camPos);
                    hero.GlobalPosition = groundPos + new Vector3(0.0f, 0.05f, 0.0f);
                    hero.ResetPhysicsInterpolation();
                }
                hero.SetSpectatorInactive(false);
            }

            isoCam?.SetCameraActive(true);
            isoCam?.SnapToTarget();

            if (snapHeroToCamera && hero != null && IsInstanceValid(hero))
            {
                RegionTrigger.ResolveAndApplyAtHero(this, hero, suppressBanner: false, forceRefreshMusic: true);
                TryTriggerAwakeningQuest(gm?.CurrentZoneId ?? GetEffectiveZoneId());
            }

            if (!fromInitialSpawn &&
                gm?.IsSpectatorSession == true &&
                string.IsNullOrWhiteSpace(Core.SaveSystem.Instance?.ActiveSlotId) &&
                !_shownSpectatorExitSaveNotice)
            {
                _shownSpectatorExitSaveNotice = true;
                GD.PushWarning("[TestArena] Switched from Spectator to Player Mode with no active save slot; auto-save is disabled until a slot is created.");
                UI.DebugCombatUI.ShowGlobalBanner(
                    "PLAYER MODE (UNSAVED SESSION)",
                    "Auto-save is off in Spectator sessions — open Pause -> Save / Load Slots to save progress.",
                    4.5f);
            }
        }

        UpdateEnemyHibernation();
        UpdateWorldLabelDistances();
        UI.DebugCombatUI.Instance?.RefreshSpectatorHud();
    }

    public Vector3 ResolveSafeGroundPosition(Vector3 camPos)
    {
        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        Vector3? hitPos = RaycastLayer1Ground(spaceState, camPos + new Vector3(0.0f, 1.5f, 0.0f), camPos - new Vector3(0.0f, 250.0f, 0.0f));
        if (!hitPos.HasValue)
        {
            hitPos = RaycastLayer1Ground(spaceState, camPos + new Vector3(0.0f, 150.0f, 0.0f), camPos - new Vector3(0.0f, 150.0f, 0.0f));
        }

        Vector3 probe = hitPos ?? camPos;
        Rid navMap = GetWorld3D()?.NavigationMap ?? default;
        bool navSynced = navMap.IsValid && NavigationServer3D.MapGetIterationId(navMap) > 0;
        if (navSynced)
        {
            Vector3 navPos = NavigationServer3D.MapGetClosestPoint(navMap, probe);
            // Godot 4 returns MapGetIterationId == 1 before NavigationRegion3D polygons sync;
            // during that window MapGetClosestPoint returns Vector3.Zero for every query.
            if (!navPos.IsFinite() ||
                (navPos.IsZeroApprox() &&
                 NavigationServer3D.MapGetClosestPoint(navMap, new Vector3(9999.0f, 0.0f, 9999.0f)).IsZeroApprox() &&
                 NavigationServer3D.MapGetClosestPoint(navMap, new Vector3(-9999.0f, 0.0f, -9999.0f)).IsZeroApprox()))
            {
                navSynced = false;
            }

            if (navSynced)
            {
                bool navPosTooFar = false;
                if (hitPos.HasValue)
                {
                    float flatDist = new Vector2(hitPos.Value.X - navPos.X, hitPos.Value.Z - navPos.Z).Length();
                    float dy = Mathf.Abs(hitPos.Value.Y - navPos.Y);
                    bool hitWallClear = IsHeroCapsuleClearOfWalls(spaceState, hitPos.Value);
                    if (hitWallClear && (flatDist > 50.0f || (flatDist <= 1.0f && dy <= 0.95f)))
                    {
                        return hitPos.Value;
                    }
                    navPosTooFar = flatDist > 50.0f;
                }

                Vector3? navGroundHit = null;
                if (!navPosTooFar)
                {
                    navGroundHit = RaycastLayer1Ground(
                        spaceState,
                        new Vector3(navPos.X, navPos.Y + 2.5f, navPos.Z),
                        new Vector3(navPos.X, navPos.Y - 4.0f, navPos.Z));
                    if (navGroundHit.HasValue && IsHeroCapsuleClearOfWalls(spaceState, navGroundHit.Value))
                    {
                        return navGroundHit.Value;
                    }
                }

                // Radial search for nearest clear NavMesh ground (handles wide river water colliders, cliffs, or buildings)
                Vector3? clearRadial = FindNearestClearNavGround(spaceState, navMap, probe, camPos);
                if (clearRadial.HasValue)
                {
                    return clearRadial.Value;
                }

                if (navGroundHit.HasValue)
                {
                    return navGroundHit.Value;
                }

                if (!navPosTooFar)
                {
                    return navPos;
                }
            }
        }

        if (hitPos.HasValue && IsHeroCapsuleClearOfWalls(spaceState, hitPos.Value))
        {
            return hitPos.Value;
        }

        Vector3? clearPhysics = FindNearestClearPhysicsGround(spaceState, hitPos ?? probe);
        if (clearPhysics.HasValue)
        {
            return clearPhysics.Value;
        }

        if (hitPos.HasValue)
        {
            return hitPos.Value;
        }

        if ((SceneFilePath ?? "").EndsWith("ValgardOverworld.tscn", System.StringComparison.OrdinalIgnoreCase))
        {
            return new Vector3(camPos.X, TerrainBuilder.SampleHeight(camPos.X, camPos.Z), camPos.Z);
        }

        Node3D? fallbackSpawn = GetNodeOrNull<Node3D>("HeroSpawn");
        return fallbackSpawn != null ? fallbackSpawn.GlobalPosition : new Vector3(0.0f, 0.1f, 0.0f);
    }

    private static Vector3? FindNearestClearPhysicsGround(
        PhysicsDirectSpaceState3D? spaceState,
        Vector3 origin)
    {
        if (spaceState == null)
        {
            return null;
        }

        float[] radii = { 3.0f, 6.0f, 10.0f, 14.0f, 19.0f, 25.0f };
        const int angleSteps = 12;

        Vector3? best = null;
        float bestDistSq = float.MaxValue;
        float castTopY = Mathf.Max(origin.Y + 20.0f, 40.0f);
        float castBottomY = Mathf.Min(origin.Y - 20.0f, -30.0f);

        for (int ri = 0; ri < radii.Length; ri++)
        {
            float r = radii[ri];
            for (int ai = 0; ai < angleSteps; ai++)
            {
                float angle = (Mathf.Tau / angleSteps) * ai;
                float sx = origin.X + Mathf.Cos(angle) * r;
                float sz = origin.Z + Mathf.Sin(angle) * r;

                Vector3? groundHit = RaycastLayer1Ground(
                    spaceState,
                    new Vector3(sx, castTopY, sz),
                    new Vector3(sx, castBottomY, sz));
                if (!groundHit.HasValue || !IsHeroCapsuleClearOfWalls(spaceState, groundHit.Value))
                {
                    continue;
                }

                float dx = groundHit.Value.X - origin.X;
                float dz = groundHit.Value.Z - origin.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = groundHit.Value;
                }
            }

            if (best.HasValue)
            {
                return best;
            }
        }

        return null;
    }

    private static Vector3? FindNearestClearNavGround(
        PhysicsDirectSpaceState3D? spaceState,
        Rid navMap,
        Vector3 origin,
        Vector3 cameraPos)
    {
        float[] radii = { 3.0f, 6.0f, 10.0f, 14.0f, 19.0f, 25.0f };
        const int angleSteps = 12;

        Vector3? best = null;
        float bestDistSq = float.MaxValue;

        for (int ri = 0; ri < radii.Length; ri++)
        {
            float r = radii[ri];
            for (int ai = 0; ai < angleSteps; ai++)
            {
                float angle = (Mathf.Tau / angleSteps) * ai;
                Vector3 sample = new(
                    origin.X + Mathf.Cos(angle) * r,
                    origin.Y,
                    origin.Z + Mathf.Sin(angle) * r);
                Vector3 navPos = NavigationServer3D.MapGetClosestPoint(navMap, sample);
                if (!navPos.IsFinite() ||
                    new Vector2(navPos.X - origin.X, navPos.Z - origin.Z).Length() > 50.0f)
                {
                    continue;
                }

                Vector3? groundHit = RaycastLayer1Ground(
                    spaceState,
                    new Vector3(navPos.X, navPos.Y + 2.5f, navPos.Z),
                    new Vector3(navPos.X, navPos.Y - 4.0f, navPos.Z));
                if (!groundHit.HasValue || !IsHeroCapsuleClearOfWalls(spaceState, groundHit.Value))
                {
                    continue;
                }

                float dx = groundHit.Value.X - cameraPos.X;
                float dz = groundHit.Value.Z - cameraPos.Z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = groundHit.Value;
                }
            }

            if (best.HasValue)
            {
                return best;
            }
        }

        return null;
    }

    private static bool IsHeroCapsuleClearOfWalls(PhysicsDirectSpaceState3D? spaceState, Vector3 groundPos)
    {
        if (spaceState == null)
        {
            return true;
        }

        var capsule = new CapsuleShape3D
        {
            Radius = 0.40f,
            Height = 1.65f
        };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = capsule,
            Transform = new Transform3D(Basis.Identity, groundPos + new Vector3(0.0f, 1.05f, 0.0f)),
            CollisionMask = 16u,
            CollideWithBodies = true,
            CollideWithAreas = false
        };
        var hits = spaceState.IntersectShape(query, 1);
        return hits == null || hits.Count == 0;
    }

    private static Vector3? RaycastLayer1Ground(PhysicsDirectSpaceState3D? spaceState, Vector3 from, Vector3 to)
    {
        if (spaceState == null)
        {
            return null;
        }

        var query = PhysicsRayQueryParameters3D.Create(from, to, 1u);
        query.HitBackFaces = false;
        query.HitFromInside = false;
        var result = spaceState.IntersectRay(query);
        if (result != null && result.Count > 0 && result.TryGetValue("position", out Variant posVar))
        {
            Vector3 normal = result.TryGetValue("normal", out Variant nVar) ? nVar.AsVector3() : Vector3.Up;
            if (normal.Y >= 0.55f)
            {
                return posVar.AsVector3();
            }
        }
        return null;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey keyEvent &&
            keyEvent.Pressed &&
            !keyEvent.Echo &&
            (keyEvent.Keycode == Key.F9 || keyEvent.PhysicalKeycode == Key.F9) &&
            !Actors.HeroController.IsModalUiOpen(GetTree()) &&
            Core.GameManager.Instance?.IsSpectatorSession == true)
        {
            ToggleSpectatorMode();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public override void _Ready()
    {
        if (!string.IsNullOrEmpty(SceneFilePath))
        {
            Core.GameManager.GetOrLoadPinnedScene(SceneFilePath);
        }

        EnsureAndBakeNavigationRegions();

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

        if (Core.GameManager.Instance?.IsSpectatorSession == true)
        {
            EnsureSpectatorCamera();
            ApplySpectatorMode(Core.GameManager.Instance.IsSpectatorMode, snapHeroToCamera: false, fromInitialSpawn: true);
        }
        else if (DisplayServer.GetName() != "headless" && SceneFadeInSeconds > 0.01f)
        {
            StartSceneEntryFadeIn();
        }

        PrewarmResources();
        CallDeferred(nameof(CollectWorldLabels));
        CallDeferred(nameof(NotifyZoneEntered));
        CallDeferred(nameof(UpdateEnemyHibernation));
        SetProcess(true);
        SetProcessUnhandledInput(true);
    }

    private void EnsureAndBakeNavigationRegions()
    {
        var navRegions = new System.Collections.Generic.List<NavigationRegion3D>();
        var singleNav = GetNodeOrNull<NavigationRegion3D>("NavigationRegion3D");
        if (singleNav != null)
        {
            navRegions.Add(singleNav);
        }

        var navContainer = GetNodeOrNull<Node>("NavigationRegions");
        if (navContainer != null)
        {
            foreach (Node child in navContainer.GetChildren())
            {
                if (child is NavigationRegion3D chunkNav)
                {
                    navRegions.Add(chunkNav);
                }
            }
        }

        foreach (NavigationRegion3D navRegion in navRegions)
        {
            if (navRegion.NavigationMesh == null)
            {
                bool isChunked = navRegion.Name.ToString().StartsWith("NavChunk_", System.StringComparison.Ordinal);
                navRegion.NavigationMesh = new NavigationMesh
                {
                    GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
                    GeometrySourceGeometryMode = NavigationMesh.SourceGeometryMode.GroupsWithChildren,
                    GeometrySourceGroupName = "nav_bake_source",
                    CellSize = 0.5f,
                    CellHeight = 0.25f,
                    AgentRadius = 0.5f,
                    AgentHeight = 1.75f,
                    AgentMaxClimb = 0.5f,
                    AgentMaxSlope = 45.0f,
                    BorderSize = isChunked ? TerrainBuilder.NavBorderSize : 0.0f
                };
                if (isChunked && TryParseNavChunkCoords(navRegion.Name.ToString(), out int cx, out int cz))
                {
                    navRegion.NavigationMesh.FilterBakingAabb = TerrainBuilder.GetNavChunkBakingAabb(cx, cz);
                }
            }

            if (navRegion.NavigationMesh.GetPolygonCount() == 0)
            {
                navRegion.BakeNavigationMesh(onThread: false);
            }
        }
    }

    private static bool TryParseNavChunkCoords(string name, out int cx, out int cz)
    {
        cx = 0;
        cz = 0;
        string[] parts = name.Split('_');
        return parts.Length == 3 &&
               parts[0] == "NavChunk" &&
               int.TryParse(parts[1], out cx) &&
               int.TryParse(parts[2], out cz);
    }

    private void StartSceneEntryFadeIn()
    {
        if (_entryFadeTween != null && IsInstanceValid(_entryFadeTween))
        {
            _entryFadeTween.Kill();
        }
        if (_entryFadeLayer != null && IsInstanceValid(_entryFadeLayer))
        {
            _entryFadeLayer.QueueFree();
        }

        _entryFadeLayer = new CanvasLayer
        {
            Name = "SceneEntryFadeLayer",
            Layer = 100,
            ProcessMode = ProcessModeEnum.Always
        };
        var rect = new ColorRect
        {
            Color = new Color(0.0f, 0.0f, 0.0f, 1.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _entryFadeLayer.AddChild(rect);
        AddChild(_entryFadeLayer);

        _entryFadeTween = CreateTween();
        _entryFadeTween.TweenInterval(0.10f);
        _entryFadeTween.TweenProperty(rect, "color:a", 0.0f, SceneFadeInSeconds)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Sine);
        _entryFadeTween.TweenCallback(Callable.From(() =>
        {
            if (_entryFadeLayer != null && IsInstanceValid(_entryFadeLayer))
            {
                _entryFadeLayer.QueueFree();
            }
            _entryFadeLayer = null;
            _entryFadeTween = null;
        }));
    }

    private const float MaxWorldLabelDistance = 24.0f;
    private const float MaxLandmarkLabelDistance = 32.0f;
    private const float ReferenceHalfFovTan = 0.4877326f; // tan(26 deg)
    private const float EnemyHibernateDistanceSq = 50.0f * 50.0f;
    private const float EnemyWakeDistanceSq = 46.0f * 46.0f;
    private const float EnemyHideDistanceSq = 85.0f * 85.0f;
    private const float SpectatorEnemyHibernateDistanceSq = 74.0f * 74.0f;
    private const float SpectatorEnemyWakeDistanceSq = 68.0f * 68.0f;
    private const float SpectatorEnemyHideDistanceSq = 110.0f * 110.0f;
    private readonly System.Collections.Generic.List<Label3D> _worldLabels = new();
    private readonly System.Collections.Generic.Dictionary<ulong, (float BasePixelSize, bool IsLandmark)> _labelMeta = new();
    private double _enemyHibernateTimer;
    private Vector3 _lastHibernateFocusPos = new(float.NaN, float.NaN, float.NaN);

    private readonly struct BiomeAtmosphere
    {
        public readonly Color AmbientColor;
        public readonly float AmbientEnergy;
        public readonly Color FogColor;
        public readonly float FogBegin;
        public readonly float FogEnd;
        public readonly Color DirColor;
        public readonly float DirEnergy;
        public readonly Color RimColor;
        public readonly float RimEnergy;

        public BiomeAtmosphere(
            Color ambientColor, float ambientEnergy,
            Color fogColor, float fogBegin, float fogEnd,
            Color dirColor, float dirEnergy,
            Color rimColor, float rimEnergy)
        {
            AmbientColor = ambientColor;
            AmbientEnergy = ambientEnergy;
            FogColor = fogColor;
            FogBegin = fogBegin;
            FogEnd = fogEnd;
            DirColor = dirColor;
            DirEnergy = dirEnergy;
            RimColor = rimColor;
            RimEnergy = rimEnergy;
        }
    }

    private Environment? _overworldEnv;
    private DirectionalLight3D? _overworldDirLight;
    private DirectionalLight3D? _overworldRimLight;
    private bool _isValgardOverworld;
    private bool _atmosphereSnapped;

    private static BiomeAtmosphere GetBiomeAtmosphere(string? zoneId) =>
        (zoneId ?? "").ToLowerInvariant() switch
        {
            "deadwood_forest" or "deadwood_road" => new BiomeAtmosphere(
                new Color(0.24f, 0.30f, 0.31f), 0.38f,
                new Color(0.20f, 0.27f, 0.29f), 18.0f, 125.0f,
                new Color(0.80f, 0.85f, 0.84f), 0.90f,
                new Color(0.56f, 0.66f, 0.68f), 0.26f),
            "highlands" or "valgard_highlands" => new BiomeAtmosphere(
                new Color(0.28f, 0.32f, 0.37f), 0.42f,
                new Color(0.23f, 0.28f, 0.35f), 22.0f, 135.0f,
                new Color(0.85f, 0.88f, 0.92f), 0.96f,
                new Color(0.62f, 0.68f, 0.76f), 0.30f),
            "hub_oakhaven" => new BiomeAtmosphere(
                new Color(0.31f, 0.33f, 0.38f), 0.44f,
                new Color(0.26f, 0.30f, 0.37f), 24.0f, 140.0f,
                new Color(0.88f, 0.88f, 0.90f), 1.00f,
                new Color(0.66f, 0.69f, 0.74f), 0.28f),
            "catacombs_foothills" => new BiomeAtmosphere(
                new Color(0.27f, 0.29f, 0.34f), 0.40f,
                new Color(0.24f, 0.26f, 0.32f), 18.0f, 128.0f,
                new Color(0.85f, 0.84f, 0.86f), 0.94f,
                new Color(0.62f, 0.64f, 0.70f), 0.26f),
            "rotmire" => new BiomeAtmosphere(
                new Color(0.21f, 0.29f, 0.28f), 0.38f,
                new Color(0.17f, 0.27f, 0.26f), 16.0f, 110.0f,
                new Color(0.76f, 0.84f, 0.81f), 0.86f,
                new Color(0.48f, 0.64f, 0.60f), 0.26f),
            "necropolis_ridge" => new BiomeAtmosphere(
                new Color(0.30f, 0.24f, 0.24f), 0.40f,
                new Color(0.29f, 0.22f, 0.22f), 18.0f, 125.0f,
                new Color(0.90f, 0.80f, 0.76f), 0.96f,
                new Color(0.76f, 0.56f, 0.48f), 0.30f),
            _ => new BiomeAtmosphere(
                new Color(0.28f, 0.31f, 0.36f), 0.40f,
                new Color(0.24f, 0.28f, 0.34f), 18.0f, 130.0f,
                new Color(0.84f, 0.86f, 0.90f), 0.95f,
                new Color(0.62f, 0.67f, 0.74f), 0.28f),
        };

    private void CacheOverworldAtmosphereNodes()
    {
        _isValgardOverworld = (SceneFilePath ?? "").EndsWith("ValgardOverworld.tscn", System.StringComparison.OrdinalIgnoreCase);
        if (!_isValgardOverworld)
        {
            return;
        }
        _overworldEnv = GetNodeOrNull<WorldEnvironment>("WorldEnvironment")?.Environment;
        _overworldDirLight = GetNodeOrNull<DirectionalLight3D>("DirectionalLight3D");
        _overworldRimLight = GetNodeOrNull<DirectionalLight3D>("RimDirectionalLight");
    }

    private void UpdateOverworldAtmosphere(float delta, bool snap = false)
    {
        if (!_isValgardOverworld)
        {
            return;
        }
        if (_overworldEnv == null && _overworldDirLight == null && _overworldRimLight == null)
        {
            CacheOverworldAtmosphereNodes();
        }
        string? zoneId = Core.GameManager.Instance?.CurrentZoneId;
        if (string.IsNullOrEmpty(zoneId))
        {
            zoneId = GetEffectiveZoneId();
        }
        BiomeAtmosphere target = GetBiomeAtmosphere(zoneId);
        float weight = snap ? 1.0f : Mathf.Clamp(1.0f - Mathf.Exp(-delta * 1.6f), 0.0f, 1.0f);

        if (_overworldEnv != null && IsInstanceValid(_overworldEnv))
        {
            _overworldEnv.AmbientLightColor = _overworldEnv.AmbientLightColor.Lerp(target.AmbientColor, weight);
            _overworldEnv.AmbientLightEnergy = Mathf.Lerp(_overworldEnv.AmbientLightEnergy, target.AmbientEnergy, weight);
            _overworldEnv.FogLightColor = _overworldEnv.FogLightColor.Lerp(target.FogColor, weight);
            _overworldEnv.FogDepthBegin = Mathf.Lerp(_overworldEnv.FogDepthBegin, target.FogBegin, weight);
            _overworldEnv.FogDepthEnd = Mathf.Lerp(_overworldEnv.FogDepthEnd, target.FogEnd, weight);
        }
        if (_overworldDirLight != null && IsInstanceValid(_overworldDirLight))
        {
            _overworldDirLight.LightColor = _overworldDirLight.LightColor.Lerp(target.DirColor, weight);
            _overworldDirLight.LightEnergy = Mathf.Lerp(_overworldDirLight.LightEnergy, target.DirEnergy, weight);
        }
        if (_overworldRimLight != null && IsInstanceValid(_overworldRimLight))
        {
            _overworldRimLight.LightColor = _overworldRimLight.LightColor.Lerp(target.RimColor, weight);
            _overworldRimLight.LightEnergy = Mathf.Lerp(_overworldRimLight.LightEnergy, target.RimEnergy, weight);
        }
    }

    private void UpdateEnemyHibernation()
    {
        Vector3 focusPos = GetStreamingFocusPosition();
        _lastHibernateFocusPos = focusPos;

        bool isSpectator = Core.GameManager.Instance?.IsSpectatorMode == true;
        float wakeDistSq = isSpectator ? SpectatorEnemyWakeDistanceSq : EnemyWakeDistanceSq;
        float hibDistSq = isSpectator ? SpectatorEnemyHibernateDistanceSq : EnemyHibernateDistanceSq;
        float hideDistSq = isSpectator ? SpectatorEnemyHideDistanceSq : EnemyHideDistanceSq;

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
            float dx = ep.X - focusPos.X;
            float dz = ep.Z - focusPos.Z;
            float distSq = dx * dx + dz * dz;

            if (distSq <= wakeDistSq)
            {
                if (enemy.IsHibernated || !enemy.Visible)
                {
                    enemy.SetHibernated(false, false);
                }
            }
            else if (distSq > hibDistSq)
            {
                enemy.SetHibernated(true, distSq > hideDistSq);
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
                bool isRoadSign = parent != null &&
                    (!string.IsNullOrEmpty(parent.SceneFilePath)
                        ? parent.SceneFilePath.EndsWith("RoadSign.tscn", System.StringComparison.OrdinalIgnoreCase)
                        : parent.Name.ToString().StartsWith("RoadSign", System.StringComparison.OrdinalIgnoreCase));
                bool isLandmark = parent is EmberGate || parent is ZoneEntrance || parent is RunicObelisk || isRoadSign;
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

        bool isSpectator = Core.GameManager.Instance?.IsSpectatorMode == true;
        Camera3D? cam = GetViewport()?.GetCamera3D();
        Node3D? hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        bool hasCam = cam != null && IsInstanceValid(cam);
        bool hasHero = !isSpectator && hero != null && IsInstanceValid(hero);
        if (!hasCam && !hasHero)
        {
            return;
        }

        Vector2 vpSize = hasCam ? cam!.GetViewport().GetVisibleRect().Size : Vector2.Zero;
        float halfFovTan = hasCam ? Mathf.Tan(Mathf.DegToRad(cam!.Fov * 0.5f)) : ReferenceHalfFovTan;
        float fovFactor = halfFovTan > 0.001f ? (halfFovTan / ReferenceHalfFovTan) : 1.0f;

        Rect2 hotbarRect = UI.DebugCombatUI.Instance?.GetBottomHotbarRect() ?? default;
        var topRects = UI.DebugCombatUI.Instance?.GetHudTopExclusionRects();

        Vector3 refPos = GetStreamingFocusPosition();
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

            float maxDist = (isLandmark ? MaxLandmarkLabelDistance : MaxWorldLabelDistance) * (isSpectator ? 1.35f : 1.0f);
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

            float tDist = Mathf.Clamp((dist - 10.0f) / Mathf.Max(1.0f, maxDist - 10.0f), 0.0f, 1.0f);
            float distScale = Mathf.Lerp(1.0f, 0.84f, tDist);
            float alpha = 1.0f - Mathf.SmoothStep(0.60f, 1.0f, tDist);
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
        _awakeningSequenceId++;
        if (_entryFadeTween != null && IsInstanceValid(_entryFadeTween))
        {
            _entryFadeTween.Kill();
        }
        _entryFadeTween = null;
        if (_entryFadeLayer != null && IsInstanceValid(_entryFadeLayer))
        {
            _entryFadeLayer.QueueFree();
        }
        _entryFadeLayer = null;

        if (_prewarmRoot != null && IsInstanceValid(_prewarmRoot))
        {
            _prewarmRoot.QueueFree();
        }
        _prewarmRoot = null;
        _worldLabels.Clear();
        _labelMeta.Clear();
        SetProcess(false);
        SetProcessUnhandledInput(false);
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
                "prologue_tower" => "mus_catacombs",
                "hub_oakhaven" => "mus_hub",
                "ashgraves" or "deadwood_forest" or "deadwood_road" or "valgard_highlands" or "highlands"
                    or "whispering_woods" or "catacombs_foothills" or "rotmire" or "test_arena" => "mus_ashgraves",
                "necropolis_ridge" => "mus_necropolis",
                "lost_catacombs" or "highland_barrow" => "mus_catacombs",
                "obsidian_necropolis" => "mus_necropolis",
                _ => $"mus_{zoneId}"
            };
        float musicFade = DisplayServer.GetName() == "headless" ? 0.1f : 1.6f;
        Core.AudioManager.Instance?.PlayMusic(trackName, musicFade);

        CacheOverworldAtmosphereNodes();
        UpdateOverworldAtmosphere(0.0f, snap: true);
        _atmosphereSnapped = true;

        if (Core.GameManager.Instance?.IsSpectatorMode != true)
        {
            TryTriggerAwakeningQuest(zoneId);
        }
    }

    private void TryTriggerAwakeningQuest(string zoneId)
    {
        if (Core.GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }

        if (zoneId == "ashgraves" && Quests.QuestManager.Instance != null)
        {
            var qm = Quests.QuestManager.Instance;
            if (!qm.IsQuestStarted("quest_wake") && !qm.IsQuestCompleted("quest_wake"))
            {
                qm.AcceptQuest("quest_wake");
                if (DisplayServer.GetName() == "headless" || AwakeningVoDelaySeconds <= 0.01f)
                {
                    Core.AudioManager.Instance?.PlayVo("vo_olgerd_wake");
                    UI.DebugCombatUI.ShowGlobalBanner(
                        "AWAKENING IN ASH",
                        "Olgerd: \"If you can hear me, you still belong to the Order. Slay 5 skeletons and march east to Oakhaven.\"",
                        5.0f);
                }
                else
                {
                    int seq = ++_awakeningSequenceId;
                    GetTree().CreateTimer(AwakeningVoDelaySeconds).Timeout += () =>
                    {
                        if (!IsInstanceValid(this) || !IsInsideTree() || seq != _awakeningSequenceId || Core.GameManager.Instance?.IsSpectatorMode == true)
                        {
                            return;
                        }
                        Core.AudioManager.Instance?.PlayVo("vo_olgerd_wake");
                        UI.DebugCombatUI.ShowGlobalBanner(
                            "AWAKENING IN ASH",
                            "Olgerd: \"If you can hear me, you still belong to the Order. Slay 5 skeletons and march east to Oakhaven.\"",
                            5.0f);
                    };
                }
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

        if (_atmosphereSnapped)
        {
            UpdateOverworldAtmosphere((float)delta);
        }

        UpdateWorldLabelDistances();

        _enemyHibernateTimer -= delta;
        Vector3 focusPos = GetStreamingFocusPosition();
        bool focusMovedFar = float.IsNaN(_lastHibernateFocusPos.X) ||
            _lastHibernateFocusPos.DistanceSquaredTo(focusPos) > 144.0f;
        if (focusMovedFar || _enemyHibernateTimer <= 0.0)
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

        var terrainMesh = GetNodeOrNull<MeshInstance3D>("NavigationRegion3D/TerrainBody/TerrainMesh")
            ?? GetNodeOrNull<MeshInstance3D>("TerrainTiles/TerrainTile_0_0");
        var waterMesh = GetNodeOrNull<MeshInstance3D>("RiverWater");
        var foliageRoot = GetNodeOrNull<Node3D>("FoliageMultiMeshes");
        bool hasWorldVisuals = terrainMesh != null || waterMesh != null || foliageRoot != null;
        if (!needCombatPrewarm && !hasWorldVisuals)
        {
            return;
        }

        Vector3 prewarmPos = (Core.GameManager.Instance?.IsSpectatorMode == true &&
                              _spectatorCamera != null && IsInstanceValid(_spectatorCamera))
            ? _spectatorCamera.GlobalPosition - _spectatorCamera.GlobalTransform.Basis.Z * 3.0f
            : GetStreamingFocusPosition() + new Vector3(0.0f, 0.05f, 0.0f);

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

            var obsidianMat = Core.GameManager.GetOrLoadPinnedResource<Material>("res://assets/materials/mat_pbr_obsidian.tres");
            if (obsidianMat != null)
            {
                _prewarmRoot.AddChild(new MeshInstance3D
                {
                    Mesh = unitBox,
                    MaterialOverride = obsidianMat,
                    Transparency = 0.5f,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }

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
