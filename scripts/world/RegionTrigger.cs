using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class RegionTrigger : Area3D
{
    [Export] public string ZoneId { get; set; } = "ashgraves";
    [Export] public string DisplayName { get; set; } = "The Ashgraves";
    [Export] public string MusicTrack { get; set; } = "mus_ashgraves";
    [Export] public string BannerTitle { get; set; } = "";
    [Export] public string BannerSubtitle { get; set; } = "";
    [Export] public bool IsSafeZone { get; set; }
    [Export] public int RegionPriority { get; set; }

    private bool _heroInside;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2;
        Monitoring = true;
        Monitorable = false;

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
    }

    public bool ContainsWorldPoint(Vector3 worldPos)
    {
        foreach (Node child in GetChildren())
        {
            if (child is not CollisionShape3D shapeNode || shapeNode.Disabled || shapeNode.Shape == null)
            {
                continue;
            }

            Vector3 local = shapeNode.GlobalTransform.AffineInverse() * worldPos;
            if (shapeNode.Shape is BoxShape3D box)
            {
                Vector3 half = box.Size * 0.5f;
                if (Mathf.Abs(local.X) <= half.X &&
                    Mathf.Abs(local.Y) <= half.Y &&
                    Mathf.Abs(local.Z) <= half.Z)
                {
                    return true;
                }
            }
            else if (shapeNode.Shape is CylinderShape3D cyl)
            {
                float halfH = cyl.Height * 0.5f;
                if (Mathf.Abs(local.Y) <= halfH &&
                    (local.X * local.X + local.Z * local.Z) <= cyl.Radius * cyl.Radius)
                {
                    return true;
                }
            }
            else if (shapeNode.Shape is SphereShape3D sphere)
            {
                if (local.LengthSquared() <= sphere.Radius * sphere.Radius)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (!IsInsideTree() || IsQueuedForDeletion() ||
            body is not HeroController hero || hero.IsDead ||
            hero.IsQueuedForDeletion() || !hero.IsInsideTree() ||
            GameManager.Instance?.IsSceneChangePending == true ||
            GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }
        _heroInside = true;
        EvaluateSceneRegions(GetTree().CurrentScene, hero, suppressBanner: false);
    }

    private void OnBodyExited(Node3D body)
    {
        if (!IsInsideTree() || IsQueuedForDeletion() ||
            body is not HeroController hero ||
            hero.IsQueuedForDeletion() || !hero.IsInsideTree() ||
            GameManager.Instance?.IsSceneChangePending == true ||
            GameManager.Instance?.IsSpectatorMode == true)
        {
            return;
        }
        _heroInside = false;
        EvaluateSceneRegions(GetTree().CurrentScene, hero, suppressBanner: false);
    }

    public static RegionTrigger? FindBestTriggerForHero(Node? sceneRoot, Node3D? hero)
    {
        if (sceneRoot == null || hero == null || !IsInstanceValid(hero))
        {
            return null;
        }

        Vector3 pos = hero.GlobalPosition + new Vector3(0.0f, 0.9f, 0.0f);
        var triggers = new List<RegionTrigger>();
        CollectRegionTriggers(sceneRoot, triggers);

        RegionTrigger? best = null;
        foreach (var trig in triggers)
        {
            if (!IsInstanceValid(trig) || !trig.IsInsideTree() || trig.IsQueuedForDeletion())
            {
                continue;
            }

            bool inside = trig.ContainsWorldPoint(pos);
            trig._heroInside = inside;
            if (inside)
            {
                if (best == null || trig.RegionPriority > best.RegionPriority)
                {
                    best = trig;
                }
            }
        }

        return best;
    }

    public static RegionTrigger? ResolveAndApplyAtHero(Node? sceneRoot, HeroController? hero, bool suppressBanner = false, bool forceRefreshMusic = false)
    {
        RegionTrigger? best = FindBestTriggerForHero(sceneRoot, hero);
        if (best != null)
        {
            best.ApplyRegion(suppressBanner, forceRefreshMusic);
        }
        return best;
    }

    private static void EvaluateSceneRegions(Node? sceneRoot, HeroController hero, bool suppressBanner)
    {
        RegionTrigger? best = FindBestTriggerForHero(sceneRoot, hero);
        if (best != null)
        {
            best.ApplyRegion(suppressBanner);
        }
    }

    public void ApplyRegion(bool suppressBanner, bool forceRefreshMusic = false)
    {
        if (string.IsNullOrEmpty(ZoneId))
        {
            return;
        }

        var gm = GameManager.Instance;
        bool changed = gm == null || !string.Equals(gm.CurrentZoneId, ZoneId, System.StringComparison.OrdinalIgnoreCase);
        if (!changed)
        {
            if (forceRefreshMusic && !string.IsNullOrEmpty(MusicTrack))
            {
                AudioManager.Instance?.PlayMusic(MusicTrack, 1.8f);
            }
            return;
        }

        EventBus.Instance?.EmitZoneEntered(ZoneId);

        if (!string.IsNullOrEmpty(MusicTrack))
        {
            AudioManager.Instance?.PlayMusic(MusicTrack, 1.8f);
        }

        if (!suppressBanner && !string.IsNullOrEmpty(BannerTitle))
        {
            DebugCombatUI.ShowGlobalBanner(BannerTitle, BannerSubtitle, 3.6f);
        }
    }

    private static void CollectRegionTriggers(Node root, List<RegionTrigger> output)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is RegionTrigger rt)
            {
                output.Add(rt);
            }
            if (child.GetChildCount() > 0)
            {
                CollectRegionTriggers(child, output);
            }
        }
    }
}
