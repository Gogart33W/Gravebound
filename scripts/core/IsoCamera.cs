using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Combat;

namespace Gravebound.Core;

public partial class IsoCamera : Node3D
{
    private const uint GroundCollisionMask = 1u;
    private const uint WallsCollisionMask = 16u;
    private const int MaxOcclusionRayHits = 6;
    private const float MinEmergencyPullInDistance = 0.50f;
    private const float MinWallClearanceDistance = 0.50f;
    private const float MinHardTerrainClearance = 0.55f;
    private const float TerrainPullInStep = 0.35f;
    private const float WallPullInStep = 0.25f;

    [Export] public Node3D? Target { get; set; }
    [Export] public float FollowSpeed { get; set; } = 10.0f;
    [Export] public float YawDegrees { get; set; } = 45.0f;
    [Export] public float MinPitchDegrees { get; set; } = 20.0f;
    [Export] public float MaxPitchDegrees { get; set; } = 52.0f;
    [Export] public float MinZoom { get; set; } = 3.0f;
    [Export] public float MaxZoom { get; set; } = 20.0f;
    [Export] public float Distance { get; set; } = 13.0f;
    [Export] public float ZoomSpeed { get; set; } = 1.5f;
    [Export] public float MinTargetHeight { get; set; } = 1.15f;
    [Export] public float MaxTargetHeight { get; set; } = 0.8f;

    [Export] public float CameraCollisionRadius { get; set; } = 0.55f;
    [Export] public float MinTerrainClearance { get; set; } = 0.70f;
    [Export] public float MinPullInDistance { get; set; } = 2.0f;
    [Export] public float PullInSpeed { get; set; } = 20.0f;
    [Export] public float PullOutSpeed { get; set; } = 6.5f;
    [Export] public float OcclusionFadeTransparency { get; set; } = 0.72f;

    private Camera3D? _camera;
    private float _targetDistance;
    private float _effectiveDistance;
    private int _snapPhysicsTicksRemaining;

    private SphereShape3D? _probeSphere;
    private readonly Godot.Collections.Array<Rid> _rayExclude = new();
    private readonly Godot.Collections.Array<Rid> _gateBarrierExclude = new();
    private readonly HashSet<MeshInstance3D> _frameOccludingMeshes = new();
    private readonly Dictionary<MeshInstance3D, float> _fadedMeshes = new();
    private readonly List<MeshInstance3D> _fadedRemovalScratch = new();
    private readonly Dictionary<ulong, List<MeshInstance3D>> _propMeshCache = new();

    public float EffectiveDistance => _effectiveDistance;

    public static float StepBoomDistance(
        float currentEffective,
        float safeDist,
        float dt,
        float pullInSpeed,
        float pullOutSpeed,
        bool immediate,
        bool currentlyIntersecting)
    {
        if (immediate || currentlyIntersecting)
        {
            return safeDist;
        }

        if (safeDist < currentEffective - 0.02f)
        {
            float alpha = 1.0f - MathF.Exp(-MathF.Max(0.0f, pullInSpeed) * MathF.Max(0.0f, dt));
            return currentEffective + (safeDist - currentEffective) * alpha;
        }

        if (safeDist > currentEffective + 0.12f)
        {
            float alpha = 1.0f - MathF.Exp(-MathF.Max(0.0f, pullOutSpeed) * MathF.Max(0.0f, dt));
            return currentEffective + (safeDist - currentEffective) * alpha;
        }

        return currentEffective;
    }

    public override void _Ready()
    {
        // IsoCamera smoothly tracks Target.GetGlobalTransformInterpolated() in _Process.
        // Disabling physics interpolation on the camera rig avoids double-interpolation stutter.
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

        _camera = GetNodeOrNull<Camera3D>("Camera3D");
        float minZoom = Mathf.Min(MinZoom, MaxZoom);
        float maxZoom = Mathf.Max(MinZoom, MaxZoom);
        Distance = Mathf.Clamp(Distance, minZoom, maxZoom);
        _targetDistance = Distance;
        _effectiveDistance = Distance;

        if (Target == null)
        {
            Target = GetTree().GetFirstNodeInGroup("Hero") as Node3D;
        }

        SnapToTarget();
    }

    public override void _ExitTree()
    {
        RestoreAllOccludedMeshes();
        _propMeshCache.Clear();
        _rayExclude.Clear();
        _gateBarrierExclude.Clear();
        _frameOccludingMeshes.Clear();
        _fadedRemovalScratch.Clear();
        _probeSphere = null;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_snapPhysicsTicksRemaining > 0)
        {
            _snapPhysicsTicksRemaining--;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
        {
            float minZoom = Mathf.Min(MinZoom, MaxZoom);
            float maxZoom = Mathf.Max(MinZoom, MaxZoom);

            if (mouseButton.ButtonIndex == MouseButton.WheelUp)
            {
                _targetDistance = Mathf.Clamp(_targetDistance - ZoomSpeed, minZoom, maxZoom);
                GetViewport().SetInputAsHandled();
            }
            else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
            {
                _targetDistance = Mathf.Clamp(_targetDistance + ZoomSpeed, minZoom, maxZoom);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public override void _Process(double delta)
    {
        float dt = MathF.Max(0.0f, (float)delta);

        if (!Mathf.IsEqualApprox(Distance, _targetDistance))
        {
            float zoomAlpha = 1.0f - Mathf.Exp(-14.0f * dt);
            Distance = Mathf.Lerp(Distance, _targetDistance, zoomAlpha);
            if (Mathf.Abs(Distance - _targetDistance) < 0.0005f)
            {
                Distance = _targetDistance;
            }
            ApplyOrientation();
        }

        Vector3 targetOrigin = GlobalPosition;
        if (Target != null && IsInstanceValid(Target))
        {
            targetOrigin = GetTargetOrigin();
            Vector3 desiredPosition = GetTargetPosition(targetOrigin);
            if (GlobalPosition.DistanceSquaredTo(desiredPosition) > 0.000001f)
            {
                float followAlpha = 1.0f - Mathf.Exp(-FollowSpeed * dt);
                GlobalPosition = GlobalPosition.Lerp(desiredPosition, followAlpha);
            }
        }

        ResolveBoomDistance(GlobalPosition, Transform.Basis, Distance, immediate: false, dt);

        if (_camera != null && IsInstanceValid(_camera) && _camera.Current)
        {
            Vector3 boomDir = (Transform.Basis * Vector3.Back).Normalized();
            Vector3 camWorldPos = _camera.GlobalPosition;
            UpdateObstacleOcclusion(targetOrigin, camWorldPos, boomDir, dt);
        }
    }

    public void SnapToTarget()
    {
        if (Target == null || !IsInstanceValid(Target))
        {
            Target = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        }

        if (Target != null && IsInstanceValid(Target))
        {
            if (Target.IsInsideTree())
            {
                Target.ResetPhysicsInterpolation();
            }
            _snapPhysicsTicksRemaining = 2;
            GlobalPosition = GetTargetPosition(useDirectPosition: true);
        }

        _effectiveDistance = Distance;
        ApplyOrientation();
        RestoreAllOccludedMeshes();
        ResolveBoomDistance(GlobalPosition, Transform.Basis, Distance, immediate: true, dt: 0.0f);
    }

    public Camera3D? GetCamera3D() => _camera;

    public void SetCameraActive(bool active)
    {
        SetProcess(active);
        SetProcessUnhandledInput(active);
        if (!active)
        {
            RestoreAllOccludedMeshes();
        }
        if (_camera != null && IsInstanceValid(_camera))
        {
            _camera.Current = active;
        }
    }

    private Vector3 GetTargetOrigin(bool useDirectPosition = false)
    {
        if (Target == null || !IsInstanceValid(Target))
        {
            return GlobalPosition;
        }

        return (useDirectPosition || _snapPhysicsTicksRemaining > 0)
            ? Target.GlobalPosition
            : Target.GetGlobalTransformInterpolated().Origin;
    }

    private Vector3 GetTargetPosition(bool useDirectPosition = false)
    {
        if (Target == null || !IsInstanceValid(Target))
        {
            return GlobalPosition;
        }

        return GetTargetPosition(GetTargetOrigin(useDirectPosition));
    }

    private Vector3 GetTargetPosition(Vector3 targetOrigin)
    {
        float zoomFactor = CombatMath.ComputeZoomFactor(Distance, MinZoom, MaxZoom);
        float currentTargetHeight = Mathf.Lerp(MinTargetHeight, MaxTargetHeight, zoomFactor);
        return targetOrigin + new Vector3(0.0f, currentTargetHeight, 0.0f);
    }

    private void ApplyOrientation()
    {
        float zoomFactor = CombatMath.ComputeZoomFactor(Distance, MinZoom, MaxZoom);
        float currentPitch = Mathf.Lerp(MinPitchDegrees, MaxPitchDegrees, zoomFactor);

        RotationDegrees = new Vector3(-currentPitch, YawDegrees, 0.0f);

        if (_camera != null && IsInstanceValid(_camera))
        {
            _camera.Position = new Vector3(0.0f, 0.0f, _effectiveDistance);
        }
    }

    private void ResolveBoomDistance(Vector3 anchor, Basis rigBasis, float desiredDist, bool immediate, float dt)
    {
        if (_camera == null || !IsInstanceValid(_camera))
        {
            return;
        }

        float minPull = Mathf.Min(MinPullInDistance, desiredDist);
        PhysicsDirectSpaceState3D? spaceState = IsInsideTree() ? GetWorld3D()?.DirectSpaceState : null;
        if (spaceState == null)
        {
            _effectiveDistance = desiredDist;
            _camera.Position = new Vector3(0.0f, 0.0f, _effectiveDistance);
            return;
        }

        _probeSphere ??= new SphereShape3D();
        _probeSphere.Radius = Mathf.Max(0.15f, CameraCollisionRadius);

        Vector3 boomDir = (rigBasis * Vector3.Back).Normalized();
        Vector3 desiredMotion = boomDir * desiredDist;

        // Stage A — Terrain Spring-Arm (CollisionMask = 1u)
        var castParams = new PhysicsShapeQueryParameters3D
        {
            Shape = _probeSphere,
            Transform = new Transform3D(Basis.Identity, anchor),
            Motion = desiredMotion,
            CollisionMask = GroundCollisionMask,
            CollideWithBodies = true,
            CollideWithAreas = false
        };

        float safeFrac = 1.0f;
        float[] frac = spaceState.CastMotion(castParams);
        if (frac != null && frac.Length > 0)
        {
            safeFrac = Mathf.Clamp(frac[0], 0.0f, 1.0f);
        }
        else
        {
            var fallbackRay = PhysicsRayQueryParameters3D.Create(anchor, anchor + desiredMotion, GroundCollisionMask);
            fallbackRay.CollideWithBodies = true;
            fallbackRay.CollideWithAreas = false;
            var rayHit = spaceState.IntersectRay(fallbackRay);
            if (rayHit != null && rayHit.Count > 0 && rayHit.TryGetValue("position", out Variant posVar))
            {
                float hitDist = Mathf.Max(0.0f, anchor.DistanceTo(posVar.AsVector3()) - CameraCollisionRadius);
                safeFrac = desiredDist > 0.001f ? Mathf.Clamp(hitDist / desiredDist, 0.0f, 1.0f) : 1.0f;
            }
        }

        float safeDist = Mathf.Clamp(safeFrac * desiredDist, minPull, desiredDist);
        float minEmergencyPull = Mathf.Min(MinEmergencyPullInDistance, desiredDist);
        float minWallPull = Mathf.Min(MinWallClearanceDistance, desiredDist);
        float hardClearance = Mathf.Min(MinHardTerrainClearance, MinTerrainClearance);

        // Ground clearance check (all terrain slopes including steep cliffs, plus Layer-1 sphere overlap)
        int maxTerrainSteps = Mathf.CeilToInt(Mathf.Max(0.0f, safeDist - minEmergencyPull) / TerrainPullInStep) + 2;
        for (int step = 0; step < maxTerrainSteps; step++)
        {
            Vector3 candPos = anchor + boomDir * safeDist;
            bool terrainViolation =
                HasLayer1TerrainOverlap(spaceState, candPos) ||
                IsBelowTerrainClearance(spaceState, candPos, MinTerrainClearance);

            if (!terrainViolation || safeDist <= minEmergencyPull + 0.001f)
            {
                break;
            }
            safeDist = Mathf.Max(minEmergencyPull, safeDist - TerrainPullInStep);
        }

        // Stage B — Camera-Head Anti-Rock/Wall Check (CollisionMask = 16u, ignoring GateBarrier)
        if (HasNonGateBarrierLayer5Overlap(spaceState, anchor + boomDir * safeDist))
        {
            int maxWallSteps = Mathf.CeilToInt(safeDist / WallPullInStep) + 2;
            float fallbackWallDist = Mathf.Min(minWallPull, safeDist);
            for (int step = 0; step < maxWallSteps; step++)
            {
                float testDist = Mathf.Max(0.0f, safeDist - WallPullInStep * (step + 1));
                Vector3 testPos = anchor + boomDir * testDist;
                bool clear =
                    !HasNonGateBarrierLayer5Overlap(spaceState, testPos) &&
                    !HasLayer1TerrainOverlap(spaceState, testPos) &&
                    !IsBelowTerrainClearance(spaceState, testPos, MinTerrainClearance);

                if (clear)
                {
                    safeDist = testDist;
                    break;
                }
                if (testDist <= 0.001f)
                {
                    safeDist = 0.0f;
                    break;
                }
                fallbackWallDist = testDist;
            }
            if (safeDist > fallbackWallDist && HasNonGateBarrierLayer5Overlap(spaceState, anchor + boomDir * safeDist))
            {
                safeDist = fallbackWallDist;
            }
        }

        // Stage C — Asymmetric Anti-Jitter Smoothing (immediate snap if current or stepped pos violates clearance)
        Vector3 prevCamPos = anchor + boomDir * _effectiveDistance;
        bool currentlyIntersecting =
            HasLayer1OrNonGateBarrierLayer5Overlap(spaceState, prevCamPos) ||
            IsBelowTerrainClearance(spaceState, prevCamPos, hardClearance);
        float nextDist = StepBoomDistance(
            _effectiveDistance,
            safeDist,
            dt,
            PullInSpeed,
            PullOutSpeed,
            immediate,
            currentlyIntersecting);

        if (!immediate && nextDist > safeDist + 0.001f)
        {
            Vector3 nextCamPos = anchor + boomDir * nextDist;
            if (HasLayer1OrNonGateBarrierLayer5Overlap(spaceState, nextCamPos) ||
                IsBelowTerrainClearance(spaceState, nextCamPos, hardClearance))
            {
                nextDist = safeDist;
            }
        }

        _effectiveDistance = nextDist;
        Vector3 finalCamWorldPos = anchor + boomDir * _effectiveDistance;
        if (HasNonGateBarrierLayer5Overlap(spaceState, finalCamWorldPos))
        {
            finalCamWorldPos = DepenetrateFromLayer5(spaceState, finalCamWorldPos);
            _camera.Position = rigBasis.Inverse() * (finalCamWorldPos - anchor);
        }
        else
        {
            _camera.Position = new Vector3(0.0f, 0.0f, _effectiveDistance);
        }
    }

    private Vector3 DepenetrateFromLayer5(PhysicsDirectSpaceState3D spaceState, Vector3 worldPos)
    {
        if (_probeSphere == null)
        {
            return worldPos;
        }

        float probeRadius = _probeSphere.Radius;
        Vector3 pos = worldPos;
        for (int iter = 0; iter < 6; iter++)
        {
            if (!HasNonGateBarrierLayer5Overlap(spaceState, pos))
            {
                break;
            }

            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = _probeSphere,
                Transform = new Transform3D(Basis.Identity, pos),
                CollisionMask = WallsCollisionMask,
                CollideWithBodies = true,
                CollideWithAreas = false,
                Exclude = _gateBarrierExclude
            };

            var rest = spaceState.GetRestInfo(query);
            if (rest == null || rest.Count == 0 ||
                !rest.TryGetValue("point", out Variant pointVar) ||
                !rest.TryGetValue("normal", out Variant normalVar))
            {
                break;
            }

            if (rest.TryGetValue("collider_id", out Variant cidVar))
            {
                GodotObject? colObj = GodotObject.InstanceFromId(cidVar.AsUInt64());
                if (colObj is Node colNode && colNode.Name == "GateBarrier")
                {
                    if (rest.TryGetValue("rid", out Variant ridVar) && _gateBarrierExclude.Count < 32)
                    {
                        Rid rid = ridVar.AsRid();
                        if (rid.IsValid && !_gateBarrierExclude.Contains(rid))
                        {
                            _gateBarrierExclude.Add(rid);
                        }
                    }
                    continue;
                }
            }

            Vector3 normal = normalVar.AsVector3();
            if (normal.LengthSquared() < 0.0001f)
            {
                break;
            }
            normal = normal.Normalized();
            Vector3 point = pointVar.AsVector3();
            float signedDist = (pos - point).Dot(normal);
            float push = (probeRadius + 0.03f) - signedDist;
            if (push <= 0.001f)
            {
                break;
            }
            pos += normal * push;

            if (TrySampleGroundHeight(spaceState, pos, out float gy) && pos.Y < gy + MinTerrainClearance)
            {
                pos.Y = gy + MinTerrainClearance;
            }
        }

        return pos;
    }

    private static bool TrySampleGroundHeight(PhysicsDirectSpaceState3D spaceState, Vector3 worldPos, out float groundY)
    {
        var downRay = PhysicsRayQueryParameters3D.Create(
            worldPos + new Vector3(0.0f, 12.0f, 0.0f),
            worldPos - new Vector3(0.0f, 4.0f, 0.0f),
            GroundCollisionMask);
        downRay.CollideWithBodies = true;
        downRay.CollideWithAreas = false;
        downRay.HitBackFaces = false;
        downRay.HitFromInside = false;

        var hit = spaceState.IntersectRay(downRay);
        if (hit != null && hit.Count > 0 && hit.TryGetValue("position", out Variant posVar))
        {
            groundY = posVar.AsVector3().Y;
            return true;
        }

        groundY = 0.0f;
        return false;
    }

    private static bool IsBelowTerrainClearance(PhysicsDirectSpaceState3D spaceState, Vector3 worldPos, float minClearance)
    {
        return TrySampleGroundHeight(spaceState, worldPos, out float groundY) &&
               worldPos.Y < groundY + minClearance;
    }

    private bool HasLayer1TerrainOverlap(PhysicsDirectSpaceState3D spaceState, Vector3 worldPos)
    {
        if (_probeSphere == null)
        {
            return false;
        }

        var groundQuery = new PhysicsShapeQueryParameters3D
        {
            Shape = _probeSphere,
            Transform = new Transform3D(Basis.Identity, worldPos),
            CollisionMask = GroundCollisionMask,
            CollideWithBodies = true,
            CollideWithAreas = false
        };
        var groundHits = spaceState.IntersectShape(groundQuery, 2);
        return groundHits != null && groundHits.Count > 0;
    }

    private bool HasNonGateBarrierLayer5Overlap(PhysicsDirectSpaceState3D spaceState, Vector3 worldPos)
    {
        if (_probeSphere == null)
        {
            return false;
        }

        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = _probeSphere,
            Transform = new Transform3D(Basis.Identity, worldPos),
            CollisionMask = WallsCollisionMask,
            CollideWithBodies = true,
            CollideWithAreas = false,
            Exclude = _gateBarrierExclude
        };

        var hits = spaceState.IntersectShape(query, 8);
        if (hits == null || hits.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            if (hit.TryGetValue("collider", out Variant colVar) &&
                colVar.AsGodotObject() is Node colNode &&
                colNode.Name == "GateBarrier")
            {
                if (hit.TryGetValue("rid", out Variant ridVar) && _gateBarrierExclude.Count < 32)
                {
                    Rid rid = ridVar.AsRid();
                    if (rid.IsValid && !_gateBarrierExclude.Contains(rid))
                    {
                        _gateBarrierExclude.Add(rid);
                    }
                }
                continue;
            }
            return true;
        }

        return false;
    }

    private bool HasLayer1OrNonGateBarrierLayer5Overlap(PhysicsDirectSpaceState3D spaceState, Vector3 worldPos)
    {
        return HasLayer1TerrainOverlap(spaceState, worldPos) ||
               HasNonGateBarrierLayer5Overlap(spaceState, worldPos);
    }

    private void UpdateObstacleOcclusion(Vector3 targetOrigin, Vector3 camPos, Vector3 boomDir, float dt)
    {
        _frameOccludingMeshes.Clear();

        PhysicsDirectSpaceState3D? spaceState = IsInsideTree() ? GetWorld3D()?.DirectSpaceState : null;
        if (spaceState != null)
        {
            Vector3 heroChestPos = targetOrigin + new Vector3(0.0f, 1.0f, 0.0f);
            Vector3 rayEnd = camPos - boomDir * 0.65f;
            if (heroChestPos.DistanceSquaredTo(rayEnd) > 0.04f)
            {
                _rayExclude.Clear();
                Node? currentScene = GetTree()?.CurrentScene;

                for (int i = 0; i < MaxOcclusionRayHits; i++)
                {
                    var ray = PhysicsRayQueryParameters3D.Create(heroChestPos, rayEnd, WallsCollisionMask, _rayExclude);
                    ray.CollideWithBodies = true;
                    ray.CollideWithAreas = false;
                    ray.HitBackFaces = false;
                    ray.HitFromInside = false;

                    var hit = spaceState.IntersectRay(ray);
                    if (hit == null || hit.Count == 0)
                    {
                        break;
                    }

                    if (hit.TryGetValue("rid", out Variant ridVar))
                    {
                        Rid hitRid = ridVar.AsRid();
                        if (hitRid.IsValid && !_rayExclude.Contains(hitRid))
                        {
                            _rayExclude.Add(hitRid);
                        }
                        else
                        {
                            break;
                        }
                    }
                    else
                    {
                        break;
                    }

                    if (!hit.TryGetValue("collider", out Variant colVar) ||
                        colVar.AsGodotObject() is not Node colNode)
                    {
                        continue;
                    }

                    string colName = colNode.Name.ToString();
                    if (colName is "GateBarrier" or "SolidTreeAndBoulderColliders" or "InlineSolidPropColliders" ||
                        colName.StartsWith("TerrainBody", StringComparison.Ordinal) ||
                        colName.StartsWith("RiverWaterColliders", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Node? propRoot = ResolvePropRoot(colNode, currentScene);
                    if (propRoot == null)
                    {
                        continue;
                    }

                    List<MeshInstance3D> meshes = GetOrCollectPropMeshes(propRoot);
                    for (int m = 0; m < meshes.Count; m++)
                    {
                        MeshInstance3D mesh = meshes[m];
                        if (IsInstanceValid(mesh))
                        {
                            _frameOccludingMeshes.Add(mesh);
                        }
                    }
                }
            }
        }

        float targetTransparency = Mathf.Clamp(OcclusionFadeTransparency, 0.0f, 0.95f);
        float fadeInAlpha = 1.0f - Mathf.Exp(-10.0f * dt);
        float fadeOutAlpha = 1.0f - Mathf.Exp(-8.0f * dt);

        foreach (MeshInstance3D mesh in _frameOccludingMeshes)
        {
            if (!IsInstanceValid(mesh))
            {
                continue;
            }
            float cur = _fadedMeshes.TryGetValue(mesh, out float prev) ? prev : mesh.Transparency;
            float next = Mathf.Lerp(cur, targetTransparency, fadeInAlpha);
            mesh.Transparency = next;
            _fadedMeshes[mesh] = next;
        }

        _fadedRemovalScratch.Clear();
        foreach (var kvp in _fadedMeshes)
        {
            MeshInstance3D mesh = kvp.Key;
            if (!IsInstanceValid(mesh))
            {
                _fadedRemovalScratch.Add(mesh);
                continue;
            }
            if (_frameOccludingMeshes.Contains(mesh))
            {
                continue;
            }

            float next = Mathf.Lerp(kvp.Value, 0.0f, fadeOutAlpha);
            if (next <= 0.005f)
            {
                mesh.Transparency = 0.0f;
                _fadedRemovalScratch.Add(mesh);
            }
            else
            {
                mesh.Transparency = next;
                _fadedMeshes[mesh] = next;
            }
        }

        for (int i = 0; i < _fadedRemovalScratch.Count; i++)
        {
            _fadedMeshes.Remove(_fadedRemovalScratch[i]);
        }
        _fadedRemovalScratch.Clear();
    }

    private void RestoreAllOccludedMeshes()
    {
        foreach (var kvp in _fadedMeshes)
        {
            if (IsInstanceValid(kvp.Key))
            {
                kvp.Key.Transparency = 0.0f;
            }
        }
        _fadedMeshes.Clear();
        _frameOccludingMeshes.Clear();
    }

    private static bool IsOcclusionContainerNode(Node node, Node? currentScene)
    {
        if (node == currentScene)
        {
            return true;
        }
        string name = node.Name.ToString();
        if (name is "WorldArchitecture" or "DungeonArchitecture" or "NecropolisArchitecture" or "NavigationRegion3D" or "NavigationRegions" or "TerrainBodies" or "TerrainTiles")
        {
            return true;
        }
        if (name.StartsWith("NavChunk_", StringComparison.Ordinal))
        {
            return true;
        }
        return name.EndsWith("Dressing", StringComparison.Ordinal);
    }

    private static Node? ResolvePropRoot(Node colliderNode, Node? currentScene)
    {
        Node? cur = colliderNode;
        for (int up = 0; up < 2 && cur != null; up++)
        {
            Node? parent = cur.GetParent();
            if (parent == null || IsOcclusionContainerNode(parent, currentScene))
            {
                break;
            }
            cur = parent;
        }

        if (cur == null || IsOcclusionContainerNode(cur, currentScene))
        {
            return null;
        }
        return cur;
    }

    private List<MeshInstance3D> GetOrCollectPropMeshes(Node propRoot)
    {
        ulong id = propRoot.GetInstanceId();
        if (_propMeshCache.TryGetValue(id, out List<MeshInstance3D>? cached))
        {
            return cached;
        }

        var list = new List<MeshInstance3D>();
        CollectPropMeshesRecursive(propRoot, list);
        _propMeshCache[id] = list;
        return list;
    }

    private static void CollectPropMeshesRecursive(Node node, List<MeshInstance3D> results)
    {
        string name = node.Name.ToString();
        if (name is "LootPillar" or "BrazierFlame")
        {
            return;
        }

        if (node is MeshInstance3D mesh)
        {
            results.Add(mesh);
        }

        foreach (Node child in node.GetChildren())
        {
            CollectPropMeshesRecursive(child, results);
        }
    }
}
