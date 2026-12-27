using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Items;
using Gravebound.Quests;
using Gravebound.UI;
using Gravebound.World;

namespace Gravebound.NPC;

[GlobalClass]
public partial class MerchantNPC : Area3D, IInteractable
{
    [Export] public string NpcName { get; set; } = "Merchant";
    [Export] public string NpcRole { get; set; } = "Bastion Resident";
    [Export(PropertyHint.MultilineText)] public string Greeting { get; set; } = "Welcome to Oakhaven Bastion, warrior.";
    [Export] public string QuestId { get; set; } = "";
    [Export] public string[] QuestIds { get; set; } = Array.Empty<string>();
    [Export] public bool HasShop { get; set; } = true;
    [Export] public Godot.Collections.Array<string> WarePaths { get; set; } = new();
    [Export] public Texture2D? Portrait { get; set; }
    [Export] public string PortraitPath { get; set; } = "";
    [Export] public string NpcVisualPreset { get; set; } = "";
    [Export] public float InteractRange { get; set; } = 2.6f;

    public string InteractPrompt => HasShop ? $"{NpcName} — Trade / Quests" : $"{NpcName} — Talk";

    private Label3D? _label;
    private Label3D? _questMarker;
    private bool _hasQuestMarker;
    private double _questMarkerCullTimer;
    private const float MaxQuestMarkerDistanceSq = 484.0f; // 22m squared
    private bool _playerInRange;
    private readonly List<ItemData> _wares = new();
    private readonly List<string> _effectiveQuestIds = new();

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        BuildEffectiveQuestIds();

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null)
        {
            _label.Text = NpcName;
            _label.Modulate = new Color(1.0f, 0.88f, 0.45f);
        }

        _questMarker = GetNodeOrNull<Label3D>("QuestMarker");
        if (_questMarker == null)
        {
            _questMarker = new Label3D
            {
                Name = "QuestMarker",
                Position = new Vector3(0.0f, 2.85f, 0.0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FixedSize = true,
                PixelSize = 0.0011f,
                NoDepthTest = false,
                FontSize = 28,
                OutlineSize = 6,
                Visible = false
            };
            AddChild(_questMarker);
        }
        else
        {
            _questMarker.NoDepthTest = false;
            _questMarker.PixelSize = 0.0011f;
            _questMarker.OutlineSize = 6;
        }

        if (Portrait == null && !string.IsNullOrEmpty(PortraitPath))
        {
            Portrait = GameManager.GetOrLoadPinnedResource<Texture2D>(PortraitPath);
        }

        foreach (string path in WarePaths)
        {
            var item = GameManager.GetOrLoadPinnedResource<ItemData>(path);
            if (item != null) _wares.Add(item);
        }

        SetupNpcVisuals();

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.QuestsUpdated += UpdateQuestMarker;
        }
        UpdateQuestMarker();
    }

    private sealed class NpcPartTemplate
    {
        public string Name = string.Empty;
        public Mesh Mesh = null!;
        public Skin Skin = null!;
        public Material? MaterialOverride;
        public Material?[] SurfaceMaterials = Array.Empty<Material?>();
    }

    private static ArrayMesh? _cachedBodySubsetMesh;
    private static readonly Dictionary<string, List<NpcPartTemplate>> _cachedPartTemplates = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Animation> _cachedIdleAnims = new(StringComparer.Ordinal);

    public static void ClearStaticCaches()
    {
        _cachedBodySubsetMesh = null;
        _cachedPartTemplates.Clear();
        _cachedIdleAnims.Clear();
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
        if (QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
        {
            QuestManager.Instance.QuestsUpdated -= UpdateQuestMarker;
        }
        _wares.Clear();
        Portrait = null;
    }

    private string ResolveVisualPreset()
    {
        if (!string.IsNullOrWhiteSpace(NpcVisualPreset))
        {
            return NpcVisualPreset.ToLowerInvariant();
        }
        string n = $"{Name} {NpcName}".ToLowerInvariant();
        if (n.Contains("olgerd") || n.Contains("ольгерд")) return "olgerd";
        if (n.Contains("brann") || n.Contains("бранн")) return "brann";
        if (n.Contains("torin") || n.Contains("торін")) return "torin";
        if (n.Contains("selena") || n.Contains("селена")) return "selena";
        return "";
    }

    private void SetupNpcVisuals()
    {
        string preset = ResolveVisualPreset();
        if (string.IsNullOrEmpty(preset))
        {
            return;
        }

        var model = GetNodeOrNull<Node3D>("Model");
        var skel = model?.GetNodeOrNull<Skeleton3D>("Armature/Skeleton3D");
        if (model == null || skel == null)
        {
            return;
        }

        // Hide bare body surfaces [1,2,3,5,6] keeping only [0:head_neck, 4:hands]
        var bodyMesh = skel.GetNodeOrNull<MeshInstance3D>("SuperHero_Male");
        if (bodyMesh?.Mesh != null && bodyMesh.Mesh.GetSurfaceCount() >= 5)
        {
            if (_cachedBodySubsetMesh == null || !IsInstanceValid(_cachedBodySubsetMesh))
            {
                var subset = new ArrayMesh();
                foreach (int idx in new[] { 0, 4 })
                {
                    int targetIdx = subset.GetSurfaceCount();
                    subset.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, bodyMesh.Mesh.SurfaceGetArrays(idx));
                    var origMat = bodyMesh.Mesh.SurfaceGetMaterial(idx);
                    if (origMat != null)
                    {
                        subset.SurfaceSetMaterial(targetIdx, origMat);
                    }
                }
                _cachedBodySubsetMesh = subset;
            }
            bodyMesh.Mesh = _cachedBodySubsetMesh;
        }

        var hair = skel.GetNodeOrNull<MeshInstance3D>("WarriorHair");
        var eyebrows = skel.GetNodeOrNull<MeshInstance3D>("Eyebrows");

        Color primaryTint;
        Color accentTint;
        bool useHood;
        bool usePauldrons;
        bool useBracers;
        float metallic;
        float roughness;
        string propPath;
        Color propLightColor;

        switch (preset)
        {
            case "olgerd":
                primaryTint = new Color(0.14f, 0.20f, 0.42f);
                accentTint = new Color(0.58f, 0.46f, 0.20f);
                useHood = true;
                usePauldrons = false;
                useBracers = false;
                metallic = 0.08f;
                roughness = 0.88f;
                propPath = "res://assets/models/enemies/Skeleton_Staff.gltf";
                propLightColor = new Color(1.0f, 0.78f, 0.32f);
                model.Scale = new Vector3(0.98f, 1.02f, 0.98f);
                break;

            case "brann":
                primaryTint = new Color(0.32f, 0.18f, 0.12f);
                accentTint = new Color(0.52f, 0.54f, 0.58f);
                useHood = false;
                usePauldrons = true;
                useBracers = true;
                metallic = 0.68f;
                roughness = 0.58f;
                propPath = "res://assets/models/enemies/Skeleton_Axe.gltf";
                propLightColor = new Color(1.0f, 0.48f, 0.16f);
                model.Scale = new Vector3(1.10f, 1.00f, 1.10f);
                if (hair != null)
                {
                    hair.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.16f, 0.10f), Roughness = 0.85f };
                }
                break;

            case "torin":
                primaryTint = new Color(0.38f, 0.12f, 0.12f);
                accentTint = new Color(0.62f, 0.64f, 0.68f);
                useHood = false;
                usePauldrons = true;
                useBracers = true;
                metallic = 0.72f;
                roughness = 0.52f;
                propPath = "res://assets/models/enemies/Skeleton_Blade.gltf";
                propLightColor = new Color(1.0f, 0.68f, 0.28f);
                model.Scale = new Vector3(1.04f, 1.03f, 1.04f);
                if (hair != null)
                {
                    hair.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.22f, 0.20f), Roughness = 0.85f };
                }
                break;

            default: // selena
                primaryTint = new Color(0.12f, 0.36f, 0.26f);
                accentTint = new Color(0.24f, 0.52f, 0.34f);
                useHood = true;
                usePauldrons = false;
                useBracers = true;
                metallic = 0.10f;
                roughness = 0.85f;
                propPath = "res://scenes/items/visuals/VisualPotion.tscn";
                propLightColor = new Color(0.32f, 0.95f, 0.56f);
                model.Scale = new Vector3(0.92f, 0.96f, 0.92f);
                break;
        }

        if (useHood)
        {
            if (hair != null) hair.Visible = false;
            if (eyebrows != null) eyebrows.Visible = false;
        }

        var parts = new List<(string Path, Color Tint, float Met, float Rough)>
        {
            ("res://assets/models/equipment/modular_outfits/Male_Ranger_Body.gltf", primaryTint, metallic * 0.5f, roughness),
            ("res://assets/models/equipment/modular_outfits/Male_Ranger_Arms.gltf", primaryTint, 0.06f, 0.90f),
            ("res://assets/models/equipment/modular_outfits/Male_Ranger_Legs.gltf", primaryTint * 0.85f, 0.06f, 0.90f),
            ("res://assets/models/equipment/modular_outfits/Male_Ranger_Feet_Boots.gltf", new Color(0.16f, 0.13f, 0.11f), 0.12f, 0.85f),
        };
        if (useHood)
        {
            parts.Add(("res://assets/models/equipment/modular_outfits/Male_Ranger_Head_Hood.gltf", accentTint, 0.08f, 0.88f));
        }
        if (usePauldrons)
        {
            parts.Add(("res://assets/models/equipment/modular_outfits/Male_Ranger_Acc_Pauldron.gltf", accentTint, 0.80f, 0.48f));
        }
        if (useBracers)
        {
            parts.Add(("res://assets/models/equipment/modular_outfits/Male_Ranger_Arms_Bracer.gltf", accentTint, 0.65f, 0.55f));
        }

        foreach (var (partPath, tint, met, rough) in parts)
        {
            AttachModularNpcPart(skel, partPath, tint, met, rough);
        }

        int handIdx = skel.FindBone("hand_r");
        if (handIdx >= 0 && ResourceLoader.Exists(propPath))
        {
            var handSlot = new BoneAttachment3D
            {
                Name = "NpcPropHand",
                BoneName = "hand_r",
                BoneIdx = handIdx,
                UseExternalSkeleton = false
            };
            skel.AddChild(handSlot);

            var propPacked = GameManager.GetOrLoadPinnedResource<PackedScene>(propPath);
            if (propPacked != null)
            {
                var prop = propPacked.Instantiate<Node3D>();
                if (preset == "olgerd")
                {
                    prop.Scale = new Vector3(0.78f, 0.78f, 0.78f);
                    prop.RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f);
                }
                else if (preset == "brann")
                {
                    prop.Scale = new Vector3(0.85f, 0.85f, 0.85f);
                    prop.RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f);
                }
                else if (preset == "torin")
                {
                    prop.Scale = new Vector3(0.88f, 0.88f, 0.88f);
                    prop.RotationDegrees = new Vector3(0.0f, 0.0f, 90.0f);
                }
                else
                {
                    prop.Scale = new Vector3(1.45f, 1.45f, 1.45f);
                }
                handSlot.AddChild(prop);

                var propLight = new OmniLight3D
                {
                    Position = new Vector3(0.0f, 0.35f, 0.0f),
                    LightColor = propLightColor,
                    LightEnergy = 1.2f,
                    OmniRange = 3.2f
                };
                handSlot.AddChild(propLight);
            }
        }

        PlayNpcIdleAnimation(model, preset == "olgerd" ? "Idle_Lantern" : "Idle_Shield");
    }

    private static List<NpcPartTemplate>? GetOrLoadPartTemplates(string path)
    {
        if (_cachedPartTemplates.TryGetValue(path, out var cached) && cached.Count > 0)
        {
            bool valid = true;
            foreach (var entry in cached)
            {
                if (!GodotObject.IsInstanceValid(entry.Mesh) || !GodotObject.IsInstanceValid(entry.Skin))
                {
                    valid = false;
                    break;
                }
            }
            if (valid)
            {
                return cached;
            }
        }

        var packed = GameManager.GetOrLoadPinnedResource<PackedScene>(path);
        if (packed == null) return null;

        var list = new List<NpcPartTemplate>();
        var temp = packed.Instantiate<Node3D>();
        var stack = new Stack<Node>();
        stack.Push(temp);
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            foreach (Node ch in cur.GetChildren()) stack.Push(ch);
            if (cur is MeshInstance3D src && src.Mesh != null && src.Skin != null)
            {
                int surfCount = src.Mesh.GetSurfaceCount();
                var surfMats = new Material?[surfCount];
                for (int s = 0; s < surfCount; s++)
                {
                    surfMats[s] = src.GetActiveMaterial(s);
                }
                list.Add(new NpcPartTemplate
                {
                    Name = src.Name.ToString(),
                    Mesh = src.Mesh,
                    Skin = src.Skin,
                    MaterialOverride = src.MaterialOverride,
                    SurfaceMaterials = surfMats
                });
            }
        }
        temp.QueueFree();

        if (list.Count > 0)
        {
            _cachedPartTemplates[path] = list;
        }
        return list;
    }

    private static void AttachModularNpcPart(Skeleton3D skel, string path, Color tint, float met, float rough)
    {
        var templates = GetOrLoadPartTemplates(path);
        if (templates == null || templates.Count == 0) return;

        foreach (var entry in templates)
        {
            var inst = new MeshInstance3D
            {
                Name = $"{entry.Name}_Npc",
                Mesh = entry.Mesh,
                Skin = entry.Skin,
                MaterialOverride = entry.MaterialOverride
            };
            if (!entry.Name.Contains("Belt", StringComparison.OrdinalIgnoreCase))
            {
                int surfCount = Math.Min(entry.Mesh.GetSurfaceCount(), entry.SurfaceMaterials.Length);
                for (int s = 0; s < surfCount; s++)
                {
                    if (entry.SurfaceMaterials[s] is BaseMaterial3D baseMat)
                    {
                        var shaderMat = EquipmentVisuals.GetOrCreateArmorShaderMaterial(baseMat, tint, met, rough, 1.45f, 0.08f);
                        if (shaderMat != null)
                        {
                            inst.SetSurfaceOverrideMaterial(s, shaderMat);
                        }
                    }
                }
            }
            skel.AddChild(inst);
            inst.Skeleton = new NodePath("..");
        }
    }

    private static void PlayNpcIdleAnimation(Node3D model, string clipName)
    {
        if (!_cachedIdleAnims.TryGetValue(clipName, out Animation? found) || !GodotObject.IsInstanceValid(found))
        {
            const string animSourcePath = "res://assets/models/hero/hero_animations.glb";
            var packed = GameManager.GetOrLoadPinnedResource<PackedScene>(animSourcePath);
            if (packed == null) return;

            found = null;
            var animInst = packed.Instantiate();
            var srcPlayer = animInst.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
            if (srcPlayer != null)
            {
                foreach (StringName libName in srcPlayer.GetAnimationLibraryList())
                {
                    var lib = srcPlayer.GetAnimationLibrary(libName);
                    if (lib.HasAnimation(clipName))
                    {
                        found = (Animation)lib.GetAnimation(clipName).Duplicate();
                        break;
                    }
                }
            }
            animInst.QueueFree();

            if (found == null) return;
            for (int t = 0; t < found.GetTrackCount(); t++)
            {
                string tp = HeroAnimator.ClipHelper.RetargetTrackPath(found.TrackGetPath(t).ToString(), out bool isRig);
                if (isRig) found.TrackSetPath(t, new NodePath(tp));
            }
            found.LoopMode = Animation.LoopModeEnum.Linear;
            _cachedIdleAnims[clipName] = found;
        }

        var player = new AnimationPlayer { Name = "NpcAnimPlayer" };
        model.AddChild(player);
        var targetLib = new AnimationLibrary();
        targetLib.AddAnimation(clipName, found);
        player.AddAnimationLibrary("", targetLib);
        player.Play(clipName);
    }

    private void BuildEffectiveQuestIds()
    {
        _effectiveQuestIds.Clear();
        if (QuestIds != null)
        {
            foreach (string id in QuestIds)
            {
                if (!string.IsNullOrWhiteSpace(id) && !_effectiveQuestIds.Contains(id))
                {
                    _effectiveQuestIds.Add(id);
                }
            }
        }
        if (!string.IsNullOrWhiteSpace(QuestId) && !_effectiveQuestIds.Contains(QuestId))
        {
            _effectiveQuestIds.Add(QuestId);
        }
    }

    public IReadOnlyList<string> GetEffectiveQuestIds()
    {
        if (_effectiveQuestIds.Count == 0)
        {
            BuildEffectiveQuestIds();
        }
        return _effectiveQuestIds;
    }

    public string GetQuestMarkerSymbol()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return "";

        bool hasAvailable = false;
        foreach (string id in GetEffectiveQuestIds())
        {
            var q = qm.GetQuest(id);
            if (q == null || q.IsCompleted) continue;
            if (q.IsReadyToTurnIn)
            {
                return "[?]";
            }
            if (q.IsUnlocked && !q.IsAccepted)
            {
                hasAvailable = true;
            }
        }

        return hasAvailable ? "[!]" : "";
    }

    public override void _Process(double delta)
    {
        if (!_hasQuestMarker || _questMarker == null)
        {
            return;
        }

        _questMarkerCullTimer -= delta;
        if (_questMarkerCullTimer > 0.0)
        {
            return;
        }
        _questMarkerCullTimer = 0.15;
        _questMarker.Visible = IsWithinQuestMarkerDistance();
    }

    private bool IsWithinQuestMarkerDistance()
    {
        if (!IsInsideTree())
        {
            return true;
        }

        Vector3 markerPos = _questMarker != null && _questMarker.IsInsideTree()
            ? _questMarker.GlobalPosition
            : GlobalPosition;

        Camera3D? cam = GetViewport()?.GetCamera3D();
        if (cam != null && IsInstanceValid(cam))
        {
            return markerPos.DistanceSquaredTo(cam.GlobalPosition) <= MaxQuestMarkerDistanceSq;
        }

        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        if (hero != null && IsInstanceValid(hero))
        {
            return markerPos.DistanceSquaredTo(hero.GlobalPosition) <= MaxQuestMarkerDistanceSq;
        }

        return true;
    }

    public void UpdateQuestMarker()
    {
        if (_questMarker == null) return;

        string symbol = GetQuestMarkerSymbol();
        if (symbol == "[?]")
        {
            _hasQuestMarker = true;
            _questMarker.Text = "[?]";
            _questMarker.Modulate = new Color(0.25f, 0.96f, 0.55f); // Emerald
            _questMarkerCullTimer = 0.0;
            _questMarker.Visible = IsWithinQuestMarkerDistance();
        }
        else if (symbol == "[!]")
        {
            _hasQuestMarker = true;
            _questMarker.Text = "[!]";
            _questMarker.Modulate = new Color(1.0f, 0.84f, 0.22f); // Gold
            _questMarkerCullTimer = 0.0;
            _questMarker.Visible = IsWithinQuestMarkerDistance();
        }
        else
        {
            _hasQuestMarker = false;
            _questMarker.Text = "";
            _questMarker.Visible = false;
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = true;
            if (_label != null)
            {
                string action = HasShop ? "Trade / Quests" : "Talk";
                _label.Text = $"{NpcName}\n[LMB / F: {action}]";
                _label.Modulate = new Color(0.4f, 1.0f, 0.65f);
            }
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = false;
            if (_label != null)
            {
                _label.Text = NpcName;
                _label.Modulate = new Color(1.0f, 0.88f, 0.45f);
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (_playerInRange && @event.IsActionPressed("interact_alt"))
        {
            var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            if (hero != null)
            {
                Interact(hero);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public void Interact(HeroController hero)
    {
        Texture2D? portrait = Portrait;
        if (portrait == null && !string.IsNullOrEmpty(PortraitPath))
        {
            portrait = GameManager.GetOrLoadPinnedResource<Texture2D>(PortraitPath);
        }

        NpcDialogUI.Instance?.Open(NpcName, NpcRole, Greeting, _wares, GetEffectiveQuestIds(), HasShop, portrait);
    }

    public void Interact()
    {
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
        if (hero != null)
        {
            Interact(hero);
        }
    }
}
