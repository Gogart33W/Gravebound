using Godot;
using System;
using System.Collections.Generic;

namespace Gravebound.Items;

[GlobalClass]
public partial class EquipmentVisuals : Node
{
    private const string ArmorShaderPath = "res://scenes/items/visuals/armor_metal_variant.gdshader";
    private const string StarterBodyPath = "res://assets/models/equipment/modular_outfits/Male_Ranger_Body.gltf";
    private const string StarterArmsPath = "res://assets/models/equipment/modular_outfits/Male_Ranger_Arms.gltf";
    private const string StarterLegsPath = "res://assets/models/equipment/modular_outfits/Male_Ranger_Legs.gltf";
    private const string StarterBootsPath = "res://assets/models/equipment/modular_outfits/Male_Ranger_Starter_Boots.gltf";

    private readonly record struct ArmorMatKey(
        string AlbedoPath,
        string OrmPath,
        string NormalPath,
        int TintR,
        int TintG,
        int TintB,
        int MetallicQ,
        int RoughnessQ,
        int LumBoostQ,
        int LumBiasQ);

    private sealed class SkinnedMeshEntry
    {
        public string Name = string.Empty;
        public Mesh Mesh = null!;
        public Skin Skin = null!;
        public Material? MaterialOverride;
        public Material?[] SurfaceMaterials = Array.Empty<Material?>();
    }

    private sealed class SkinnedSceneTemplate
    {
        public bool HideUpperArms;
        public bool HasArmorTint;
        public Color ArmorTint;
        public float ArmorMetallic;
        public float ArmorRoughnessScale;
        public float ArmorLumBoost;
        public float ArmorLumBias;
        public readonly List<SkinnedMeshEntry> Meshes = new();
    }

    [Export] public NodePath MainHandSlotPath { get; set; } = new NodePath("../Slot_MainHand");
    [Export] public NodePath OffHandSlotPath { get; set; } = new NodePath("../Slot_OffHand");
    [Export] public NodePath HeadSlotPath { get; set; } = new NodePath("../Slot_Head");
    [Export] public NodePath BodyArmorSlotPath { get; set; } = new NodePath("../Slot_BodyArmor");
    [Export] public NodePath GlovesLeftSlotPath { get; set; } = new NodePath("../Slot_GlovesLeft");
    [Export] public NodePath GlovesRightSlotPath { get; set; } = new NodePath("../Slot_GlovesRight");
    [Export] public NodePath BootsLeftSlotPath { get; set; } = new NodePath("../Slot_BootsLeft");
    [Export] public NodePath BootsRightSlotPath { get; set; } = new NodePath("../Slot_BootsRight");

    [Export] public Vector3 MainHandPositionOffset { get; set; } = Vector3.Zero;
    [Export] public Vector3 MainHandRotationDegrees { get; set; } = Vector3.Zero;

    [Export] public Vector3 OffHandPositionOffset { get; set; } = Vector3.Zero;
    [Export] public Vector3 OffHandRotationDegrees { get; set; } = Vector3.Zero;

    [Export] public Vector3 HeadPositionOffset { get; set; } = Vector3.Zero;
    [Export] public Vector3 HeadRotationDegrees { get; set; } = Vector3.Zero;

    [Export] public Vector3 BodyArmorPositionOffset { get; set; } = Vector3.Zero;
    [Export] public Vector3 BodyArmorRotationDegrees { get; set; } = Vector3.Zero;

    [Export] public NodePath HeroSkeletonPath { get; set; } = new NodePath("../CharacterModel/Armature/Skeleton3D");

    private BoneAttachment3D? _slotMainHand;
    private BoneAttachment3D? _slotOffHand;
    private BoneAttachment3D? _slotHead;
    private BoneAttachment3D? _slotBodyArmor;
    private BoneAttachment3D? _slotGlovesLeft;
    private BoneAttachment3D? _slotGlovesRight;
    private BoneAttachment3D? _slotBootsLeft;
    private BoneAttachment3D? _slotBootsRight;
    private Skeleton3D? _heroSkeleton;

    private MeshInstance3D? _heroBodyMesh;
    private MeshInstance3D? _eyebrowsMesh;
    private MeshInstance3D? _warriorHairMesh;
    private readonly List<Godot.Collections.Array> _cachedBodySurfaces = new();
    private readonly List<Material?> _cachedBodyMaterials = new();

    private bool _hasBodyArmor;
    private bool _bodyArmorIsMetal;
    private bool _hasGloves;
    private bool _hasBoots;
    private bool _hideUpperArms;
    private bool _hideEyebrows;
    private bool _hideHair;

    private static Shader? _armorShader;
    private static readonly Dictionary<string, SkinnedSceneTemplate> _skinnedTemplateCache = new();
    private static readonly Dictionary<ArmorMatKey, ShaderMaterial> _armorMaterialCache = new();

    private EquipmentComponent? _equipment;
    private readonly Dictionary<ItemType, List<Node3D>> _spawnedVisuals = new();
    private readonly Dictionary<string, List<MeshInstance3D>> _starterVisuals = new();
    private string _starterArmsStyleKey = string.Empty;
    private string _starterLegsStyleKey = string.Empty;

    public override void _Ready()
    {
        _slotMainHand = GetNodeOrNull<BoneAttachment3D>(MainHandSlotPath);
        _slotOffHand = GetNodeOrNull<BoneAttachment3D>(OffHandSlotPath);
        _slotHead = GetNodeOrNull<BoneAttachment3D>(HeadSlotPath);
        _slotBodyArmor = GetNodeOrNull<BoneAttachment3D>(BodyArmorSlotPath);
        _slotGlovesLeft = GetNodeOrNull<BoneAttachment3D>(GlovesLeftSlotPath);
        _slotGlovesRight = GetNodeOrNull<BoneAttachment3D>(GlovesRightSlotPath);
        _slotBootsLeft = GetNodeOrNull<BoneAttachment3D>(BootsLeftSlotPath);
        _slotBootsRight = GetNodeOrNull<BoneAttachment3D>(BootsRightSlotPath);
        _heroSkeleton = GetNodeOrNull<Skeleton3D>(HeroSkeletonPath);

        EnsureBoneSlot(_slotMainHand);
        EnsureBoneSlot(_slotOffHand);
        EnsureBoneSlot(_slotHead);
        EnsureBoneSlot(_slotBodyArmor);
        EnsureBoneSlot(_slotGlovesLeft);
        EnsureBoneSlot(_slotGlovesRight);
        EnsureBoneSlot(_slotBootsLeft);
        EnsureBoneSlot(_slotBootsRight);

        CacheHeroBodyMeshes();

        _equipment = GetParent()?.GetNodeOrNull<EquipmentComponent>("EquipmentComponent");
        if (_equipment != null)
        {
            _equipment.ItemEquipped += OnItemEquipped;
            _equipment.ItemUnequipped += OnItemUnequipped;
            RefreshAllVisuals();
        }
        else
        {
            RebuildHeroBodyZones();
        }
    }

    public static void ClearStaticCaches()
    {
        _armorShader = null;
        _skinnedTemplateCache.Clear();
        _armorMaterialCache.Clear();
    }

    public override void _ExitTree()
    {
        if (_equipment != null && IsInstanceValid(_equipment))
        {
            _equipment.ItemEquipped -= OnItemEquipped;
            _equipment.ItemUnequipped -= OnItemUnequipped;
        }
    }

    private void CacheHeroBodyMeshes()
    {
        _cachedBodySurfaces.Clear();
        _cachedBodyMaterials.Clear();

        if (_heroSkeleton == null)
        {
            return;
        }

        _heroBodyMesh = _heroSkeleton.GetNodeOrNull<MeshInstance3D>("SuperHero_Male");
        _eyebrowsMesh = _heroSkeleton.GetNodeOrNull<MeshInstance3D>("Eyebrows");
        _warriorHairMesh = _heroSkeleton.GetNodeOrNull<MeshInstance3D>("WarriorHair");

        if (_heroBodyMesh?.Mesh != null)
        {
            int surfCount = _heroBodyMesh.Mesh.GetSurfaceCount();
            for (int i = 0; i < surfCount; i++)
            {
                _cachedBodySurfaces.Add(_heroBodyMesh.Mesh.SurfaceGetArrays(i));
                _cachedBodyMaterials.Add(_heroBodyMesh.Mesh.SurfaceGetMaterial(i));
            }
        }
    }

    private void RebuildHeroBodyZones()
    {
        if (_eyebrowsMesh != null)
        {
            _eyebrowsMesh.Visible = !_hideEyebrows;
        }
        if (_warriorHairMesh != null)
        {
            _warriorHairMesh.Visible = !_hideHair;
        }

        SyncStarterOutfit();

        if (_heroBodyMesh == null || _cachedBodySurfaces.Count != 7)
        {
            return;
        }

        bool hasStarterBody = _starterVisuals.ContainsKey("StarterBody");
        bool hasStarterLegs = _starterVisuals.ContainsKey("StarterLegs");
        bool hasStarterArms = _starterVisuals.ContainsKey("StarterArms");
        bool hasStarterBoots = _starterVisuals.ContainsKey("StarterBoots");

        var newMesh = new ArrayMesh();
        for (int i = 0; i < 7; i++)
        {
            // Keep ONLY [0:head_neck, 4:hands] visible whenever clothed by starter or equipped gear
            bool visible = i switch
            {
                0 => true,                                            // 0_head_neck
                1 => !_hasBodyArmor && !hasStarterBody,               // 1_torso
                2 => !_hideUpperArms && !hasStarterArms,              // 2_upperarms
                3 => !_hasGloves && !hasStarterArms,                  // 3_forearms
                4 => true,                                            // 4_hands
                5 => !hasStarterLegs,                                 // 5_thighs
                6 => !_hasBoots && !hasStarterBoots,                  // 6_boots_zone
                _ => true
            };

            if (!visible)
            {
                continue;
            }

            int targetIdx = newMesh.GetSurfaceCount();
            newMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _cachedBodySurfaces[i]);
            if (_cachedBodyMaterials[i] != null)
            {
                newMesh.SurfaceSetMaterial(targetIdx, _cachedBodyMaterials[i]);
            }
        }

        _heroBodyMesh.Mesh = newMesh;
        _heroBodyMesh.Visible = true;
    }

    private void SyncStarterOutfit()
    {
        if (_heroSkeleton == null || !IsInstanceValid(_heroSkeleton))
        {
            return;
        }

        // 1. Starter Gambeson Tunic (when no BodyArmor equipped)
        if (!_hasBodyArmor)
        {
            EnsureStarterPiece(
                "StarterBody",
                StarterBodyPath,
                new Color(0.30f, 0.24f, 0.20f),
                0.05f, 0.90f, 1.35f, 0.06f);
        }
        else
        {
            RemoveStarterPiece("StarterBody");
        }

        // 2. Starter / Under-Sleeves (whenever not wearing full-sleeve gloves like VisualGlovesLeather)
        if (!_hideUpperArms)
        {
            string armsStyle = _bodyArmorIsMetal ? "mail" : "linen";
            Color armsTint = _bodyArmorIsMetal ? new Color(0.26f, 0.28f, 0.33f) : new Color(0.24f, 0.22f, 0.22f);
            float armsMet = _bodyArmorIsMetal ? 0.52f : 0.04f;
            float armsRough = _bodyArmorIsMetal ? 0.68f : 0.92f;
            float armsBoost = _bodyArmorIsMetal ? 1.45f : 1.25f;
            float armsBias = _bodyArmorIsMetal ? 0.10f : 0.06f;

            if (!_starterVisuals.ContainsKey("StarterArms"))
            {
                EnsureStarterPiece("StarterArms", StarterArmsPath, armsTint, armsMet, armsRough, armsBoost, armsBias);
                _starterArmsStyleKey = armsStyle;
            }
            else if (_starterArmsStyleKey != armsStyle)
            {
                RetintStarterPiece("StarterArms", StarterArmsPath, armsTint, armsMet, armsRough, armsBoost, armsBias);
                _starterArmsStyleKey = armsStyle;
            }
        }
        else
        {
            RemoveStarterPiece("StarterArms");
            _starterArmsStyleKey = string.Empty;
        }

        // 3. Trousers (ALWAYS active — leather/cloth for unarmored/leather, riveted chainmail under plate)
        string legsStyle = _bodyArmorIsMetal ? "chain" : "cloth";
        Color legsTint = _bodyArmorIsMetal ? new Color(0.38f, 0.40f, 0.46f) : new Color(0.24f, 0.21f, 0.19f);
        float legsMet = _bodyArmorIsMetal ? 0.65f : 0.04f;
        float legsRough = _bodyArmorIsMetal ? 0.62f : 0.92f;
        float legsBoost = _bodyArmorIsMetal ? 1.60f : 1.45f;
        float legsBias = _bodyArmorIsMetal ? 0.14f : 0.08f;

        if (!_starterVisuals.ContainsKey("StarterLegs"))
        {
            EnsureStarterPiece("StarterLegs", StarterLegsPath, legsTint, legsMet, legsRough, legsBoost, legsBias);
            _starterLegsStyleKey = legsStyle;
        }
        else if (_starterLegsStyleKey != legsStyle)
        {
            RetintStarterPiece("StarterLegs", StarterLegsPath, legsTint, legsMet, legsRough, legsBoost, legsBias);
            _starterLegsStyleKey = legsStyle;
        }

        // 4. Starter Ankle Boots (when no Boots equipped)
        if (!_hasBoots)
        {
            EnsureStarterPiece(
                "StarterBoots",
                StarterBootsPath,
                new Color(0.34f, 0.23f, 0.16f),
                0.05f, 0.86f, 1.30f, 0.05f);
        }
        else
        {
            RemoveStarterPiece("StarterBoots");
        }
    }

    private void EnsureStarterPiece(
        string key,
        string scenePath,
        Color tint,
        float metallic,
        float roughnessScale,
        float lumBoost,
        float lumBias)
    {
        if (_starterVisuals.ContainsKey(key) || _heroSkeleton == null)
        {
            return;
        }

        SkinnedSceneTemplate? template = GetOrLoadSkinnedTemplate(scenePath);
        if (template == null || template.Meshes.Count == 0)
        {
            return;
        }

        var list = new List<MeshInstance3D>();
        foreach (var entry in template.Meshes)
        {
            var attached = new MeshInstance3D
            {
                Name = $"{key}_{entry.Name}",
                Mesh = entry.Mesh,
                Skin = entry.Skin,
                MaterialOverride = entry.MaterialOverride
            };
            ApplyCachedArmorOverrides(entry, attached, tint, metallic, roughnessScale, lumBoost, lumBias);
            _heroSkeleton.AddChild(attached);
            attached.Skeleton = new NodePath("..");
            list.Add(attached);
        }

        if (list.Count > 0)
        {
            _starterVisuals[key] = list;
        }
    }

    private void RetintStarterPiece(
        string key,
        string scenePath,
        Color tint,
        float metallic,
        float roughnessScale,
        float lumBoost,
        float lumBias)
    {
        if (!_starterVisuals.TryGetValue(key, out var list))
        {
            return;
        }

        SkinnedSceneTemplate? template = GetOrLoadSkinnedTemplate(scenePath);
        if (template == null)
        {
            return;
        }

        int count = Math.Min(list.Count, template.Meshes.Count);
        for (int idx = 0; idx < count; idx++)
        {
            MeshInstance3D attached = list[idx];
            if (GodotObject.IsInstanceValid(attached))
            {
                ApplyCachedArmorOverrides(template.Meshes[idx], attached, tint, metallic, roughnessScale, lumBoost, lumBias);
            }
        }
    }

    private void RemoveStarterPiece(string key)
    {
        if (!_starterVisuals.TryGetValue(key, out var list))
        {
            return;
        }

        foreach (var mesh in list)
        {
            if (GodotObject.IsInstanceValid(mesh))
            {
                mesh.QueueFree();
            }
        }
        _starterVisuals.Remove(key);
    }

    private static void EnsureBoneSlot(BoneAttachment3D? slot)
    {
        if (slot == null || !slot.UseExternalSkeleton || string.IsNullOrEmpty(slot.BoneName))
        {
            return;
        }

        if (slot.BoneIdx == -1)
        {
            var skeleton = slot.GetNodeOrNull<Skeleton3D>(slot.ExternalSkeleton);
            if (skeleton != null)
            {
                slot.BoneIdx = skeleton.FindBone(slot.BoneName);
            }
        }
    }

    public Node3D? GetSpawnedVisual(int slotType)
    {
        return GetSpawnedVisual((ItemType)slotType);
    }

    public Node3D? GetSpawnedVisual(ItemType slot)
    {
        if (_spawnedVisuals.TryGetValue(slot, out var list) && list.Count > 0 && GodotObject.IsInstanceValid(list[0]))
        {
            return list[0];
        }
        return null;
    }

    public Godot.Collections.Array<Node3D> GetSpawnedVisuals(int slotType)
    {
        var arr = new Godot.Collections.Array<Node3D>();
        if (_spawnedVisuals.TryGetValue((ItemType)slotType, out var list))
        {
            foreach (var v in list)
            {
                if (GodotObject.IsInstanceValid(v))
                {
                    arr.Add(v);
                }
            }
        }
        return arr;
    }

    public void RefreshAllVisuals()
    {
        ClearAllVisuals();

        if (_equipment == null)
        {
            return;
        }

        foreach (var pair in _equipment.GetAllEquipped())
        {
            var item = pair.Value;
            if (item != null)
            {
                OnItemEquipped(pair.Key, item);
            }
        }
    }

    public void ClearAllVisuals()
    {
        foreach (var list in _spawnedVisuals.Values)
        {
            foreach (var visual in list)
            {
                if (GodotObject.IsInstanceValid(visual))
                {
                    visual.QueueFree();
                }
            }
        }
        _spawnedVisuals.Clear();

        _hasBodyArmor = false;
        _bodyArmorIsMetal = false;
        _hasGloves = false;
        _hasBoots = false;
        _hideUpperArms = false;
        _hideEyebrows = false;
        _hideHair = false;
        RebuildHeroBodyZones();
    }

    private void OnItemEquipped(int slotType, ItemData item)
    {
        var type = (ItemType)slotType;
        RemoveVisual(type, rebuildZones: false);

        if (item.WorldVisual == null)
        {
            RebuildHeroBodyZones();
            return;
        }

        var spawnedList = new List<Node3D>();

        switch (type)
        {
            case ItemType.MainHand:
                AttachSingleVisual(_slotMainHand, item.WorldVisual, type, spawnedList);
                break;

            case ItemType.OffHand:
                AttachSingleVisual(_slotOffHand, item.WorldVisual, type, spawnedList);
                break;

            case ItemType.Helmet:
                AttachSingleVisual(_slotHead, item.WorldVisual, type, spawnedList);
                break;

            case ItemType.BodyArmor:
                if (!TryAttachSkinnedVisual(item.WorldVisual, type, spawnedList))
                {
                    AttachSingleVisual(_slotBodyArmor, item.WorldVisual, type, spawnedList);
                }
                break;

            case ItemType.Gloves:
                if (!TryAttachSkinnedVisual(item.WorldVisual, type, spawnedList))
                {
                    AttachLimbPair(_slotGlovesLeft, _slotGlovesRight, item.WorldVisual, spawnedList);
                }
                break;

            case ItemType.Boots:
                if (!TryAttachSkinnedVisual(item.WorldVisual, type, spawnedList))
                {
                    AttachLimbPair(_slotBootsLeft, _slotBootsRight, item.WorldVisual, spawnedList);
                }
                break;
        }

        if (spawnedList.Count > 0)
        {
            _spawnedVisuals[type] = spawnedList;
            GD.Print($"[EquipmentVisuals] Attached visual '{item.ItemName}' ({spawnedList.Count} instances) to slot {type}");
        }

        RebuildHeroBodyZones();
    }

    private static SkinnedSceneTemplate? GetOrLoadSkinnedTemplate(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath) || !ResourceLoader.Exists(scenePath))
        {
            return null;
        }

        if (_skinnedTemplateCache.TryGetValue(scenePath, out var cached))
        {
            return cached;
        }

        var scene = Core.GameManager.GetOrLoadPinnedResource<PackedScene>(scenePath);
        if (scene == null)
        {
            return null;
        }

        var template = BuildSkinnedTemplate(scene);
        if (template != null && template.Meshes.Count > 0)
        {
            _skinnedTemplateCache[scenePath] = template;
        }
        return template;
    }

    private static SkinnedSceneTemplate? BuildSkinnedTemplate(PackedScene visualScene)
    {
        var tempRoot = visualScene.Instantiate<Node3D>();
        if (tempRoot == null)
        {
            return null;
        }

        var skinnedMeshes = new List<MeshInstance3D>();
        CollectSkinnedMeshes(tempRoot, skinnedMeshes);

        var template = new SkinnedSceneTemplate
        {
            HideUpperArms = tempRoot.HasMeta("hide_upperarms") && tempRoot.GetMeta("hide_upperarms").AsBool(),
            HasArmorTint = tempRoot.HasMeta("armor_tint"),
            ArmorTint = tempRoot.HasMeta("armor_tint") ? tempRoot.GetMeta("armor_tint").AsColor() : Colors.White,
            ArmorMetallic = tempRoot.HasMeta("armor_metallic") ? (float)tempRoot.GetMeta("armor_metallic").AsDouble() : 0.88f,
            ArmorRoughnessScale = tempRoot.HasMeta("armor_roughness_scale") ? (float)tempRoot.GetMeta("armor_roughness_scale").AsDouble() : 0.55f,
            ArmorLumBoost = tempRoot.HasMeta("armor_lum_boost") ? (float)tempRoot.GetMeta("armor_lum_boost").AsDouble() : 1.65f,
            ArmorLumBias = tempRoot.HasMeta("armor_lum_bias") ? (float)tempRoot.GetMeta("armor_lum_bias").AsDouble() : 0.18f,
        };

        foreach (var srcMesh in skinnedMeshes)
        {
            int surfCount = srcMesh.Mesh?.GetSurfaceCount() ?? 0;
            var surfMats = new Material?[surfCount];
            for (int i = 0; i < surfCount; i++)
            {
                surfMats[i] = srcMesh.GetActiveMaterial(i);
            }

            template.Meshes.Add(new SkinnedMeshEntry
            {
                Name = srcMesh.Name.ToString(),
                Mesh = srcMesh.Mesh!,
                Skin = srcMesh.Skin!,
                MaterialOverride = srcMesh.MaterialOverride,
                SurfaceMaterials = surfMats,
            });
        }

        tempRoot.QueueFree();
        return template;
    }

    private bool TryAttachSkinnedVisual(PackedScene visualScene, ItemType slotType, List<Node3D> spawnedList)
    {
        if (_heroSkeleton == null) return false;

        string resPath = visualScene.ResourcePath ?? string.Empty;
        SkinnedSceneTemplate? template = !string.IsNullOrEmpty(resPath)
            ? GetOrLoadSkinnedTemplate(resPath)
            : BuildSkinnedTemplate(visualScene);

        if (template == null || template.Meshes.Count == 0)
        {
            return false;
        }

        foreach (var entry in template.Meshes)
        {
            var attached = new MeshInstance3D
            {
                Name = entry.Name,
                Mesh = entry.Mesh,
                Skin = entry.Skin,
                MaterialOverride = entry.MaterialOverride
            };

            if (template.HasArmorTint)
            {
                ApplyCachedArmorOverrides(
                    entry,
                    attached,
                    template.ArmorTint,
                    template.ArmorMetallic,
                    template.ArmorRoughnessScale,
                    template.ArmorLumBoost,
                    template.ArmorLumBias);
            }

            _heroSkeleton.AddChild(attached);
            attached.Skeleton = new NodePath("..");
            spawnedList.Add(attached);
        }

        switch (slotType)
        {
            case ItemType.BodyArmor:
                _hasBodyArmor = true;
                _bodyArmorIsMetal = template.HasArmorTint && template.ArmorMetallic >= 0.5f;
                break;
            case ItemType.Gloves:
                _hasGloves = true;
                _hideUpperArms = template.HideUpperArms;
                break;
            case ItemType.Boots:
                _hasBoots = true;
                break;
        }

        return true;
    }

    public static void ApplyVisualMetadataOverrides(Node metaSource, Node targetRoot)
    {
        var meshes = new List<MeshInstance3D>();
        CollectAllMeshes(targetRoot, meshes);

        foreach (var meshInst in meshes)
        {
            if (meshInst.Mesh == null)
            {
                continue;
            }

            if (metaSource.HasMeta("armor_tint"))
            {
                ApplyArmorShaderOverrides(metaSource, meshInst, meshInst);
            }

            ApplySurfaceMetadataOverrides(metaSource, meshInst);
        }
    }

    private static void ApplyCachedArmorOverrides(
        SkinnedMeshEntry entry,
        MeshInstance3D targetMesh,
        Color tint,
        float metallic,
        float roughnessScale,
        float lumBoost,
        float lumBias)
    {
        if (targetMesh.MaterialOverride != null || targetMesh.Mesh == null)
        {
            return;
        }

        if (entry.Name.Contains("Belt", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        int surfCount = Math.Min(targetMesh.Mesh.GetSurfaceCount(), entry.SurfaceMaterials.Length);
        for (int i = 0; i < surfCount; i++)
        {
            if (entry.SurfaceMaterials[i] is not BaseMaterial3D baseMat)
            {
                continue;
            }

            ShaderMaterial? shaderMat = GetOrCreateArmorShaderMaterial(
                baseMat, tint, metallic, roughnessScale, lumBoost, lumBias);
            if (shaderMat != null)
            {
                targetMesh.SetSurfaceOverrideMaterial(i, shaderMat);
            }
        }
    }

    private static void ApplyArmorShaderOverrides(Node metaSource, MeshInstance3D srcMesh, MeshInstance3D targetMesh)
    {
        if (!metaSource.HasMeta("armor_tint") || targetMesh.MaterialOverride != null || targetMesh.Mesh == null)
        {
            return;
        }

        if (srcMesh.Name.ToString().Contains("Belt", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Color tint = metaSource.GetMeta("armor_tint").AsColor();
        float metallic = metaSource.HasMeta("armor_metallic")
            ? (float)metaSource.GetMeta("armor_metallic").AsDouble()
            : 0.88f;
        float roughnessScale = metaSource.HasMeta("armor_roughness_scale")
            ? (float)metaSource.GetMeta("armor_roughness_scale").AsDouble()
            : 0.55f;
        float lumBoost = metaSource.HasMeta("armor_lum_boost")
            ? (float)metaSource.GetMeta("armor_lum_boost").AsDouble()
            : 1.65f;
        float lumBias = metaSource.HasMeta("armor_lum_bias")
            ? (float)metaSource.GetMeta("armor_lum_bias").AsDouble()
            : 0.18f;

        int surfCount = targetMesh.Mesh.GetSurfaceCount();
        for (int i = 0; i < surfCount; i++)
        {
            if (srcMesh.GetActiveMaterial(i) is not BaseMaterial3D baseMat)
            {
                continue;
            }

            ShaderMaterial? shaderMat = GetOrCreateArmorShaderMaterial(
                baseMat, tint, metallic, roughnessScale, lumBoost, lumBias);
            if (shaderMat != null)
            {
                targetMesh.SetSurfaceOverrideMaterial(i, shaderMat);
            }
        }
    }

    public static ShaderMaterial? GetOrCreateArmorShaderMaterial(
        BaseMaterial3D baseMat,
        Color tint,
        float metallic,
        float roughnessScale,
        float lumBoost,
        float lumBias)
    {
        string matName = baseMat.ResourceName ?? string.Empty;
        string texPath = baseMat.AlbedoTexture?.ResourcePath ?? string.Empty;
        if (matName.Contains("Regular", StringComparison.OrdinalIgnoreCase) ||
            texPath.Contains("Regular", StringComparison.OrdinalIgnoreCase) ||
            texPath.Contains("Skin", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        Shader? shader = GetArmorShader();
        if (shader == null)
        {
            return null;
        }

        string ormPath = baseMat.RoughnessTexture?.ResourcePath ?? string.Empty;
        string nrmPath = baseMat.NormalTexture?.ResourcePath ?? string.Empty;
        var key = new ArmorMatKey(
            texPath,
            ormPath,
            nrmPath,
            Mathf.RoundToInt(tint.R * 255f),
            Mathf.RoundToInt(tint.G * 255f),
            Mathf.RoundToInt(tint.B * 255f),
            Mathf.RoundToInt(metallic * 1000f),
            Mathf.RoundToInt(roughnessScale * 1000f),
            Mathf.RoundToInt(lumBoost * 1000f),
            Mathf.RoundToInt(lumBias * 1000f));

        if (_armorMaterialCache.TryGetValue(key, out ShaderMaterial? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        var shaderMat = new ShaderMaterial { Shader = shader };
        if (baseMat.AlbedoTexture != null)
        {
            shaderMat.SetShaderParameter("albedo_tex", baseMat.AlbedoTexture);
        }
        if (baseMat.RoughnessTexture != null)
        {
            shaderMat.SetShaderParameter("orm_tex", baseMat.RoughnessTexture);
        }
        if (baseMat.NormalTexture != null)
        {
            shaderMat.SetShaderParameter("normal_tex", baseMat.NormalTexture);
        }
        shaderMat.SetShaderParameter("tint_color", tint);
        shaderMat.SetShaderParameter("metallic_val", metallic);
        shaderMat.SetShaderParameter("roughness_scale", roughnessScale);
        shaderMat.SetShaderParameter("lum_boost", lumBoost);
        shaderMat.SetShaderParameter("lum_bias", lumBias);

        _armorMaterialCache[key] = shaderMat;
        return shaderMat;
    }

    private static void ApplySurfaceMetadataOverrides(Node metaSource, MeshInstance3D meshInst)
    {
        if (meshInst.Mesh == null)
        {
            return;
        }

        int surfCount = meshInst.Mesh.GetSurfaceCount();
        for (int i = 0; i < surfCount; i++)
        {
            string prefix = $"surf_{i}_";
            bool hasAlbedo = metaSource.HasMeta(prefix + "albedo");
            bool hasMetallic = metaSource.HasMeta(prefix + "metallic");
            bool hasRoughness = metaSource.HasMeta(prefix + "roughness");
            bool hasEmission = metaSource.HasMeta(prefix + "emission");
            bool hasEmissionEnergy = metaSource.HasMeta(prefix + "emission_energy");

            if (!hasAlbedo && !hasMetallic && !hasRoughness && !hasEmission && !hasEmissionEnergy)
            {
                continue;
            }

            var baseMat = meshInst.GetActiveMaterial(i) as BaseMaterial3D;
            BaseMaterial3D matCopy = baseMat != null
                ? (BaseMaterial3D)baseMat.Duplicate()
                : new StandardMaterial3D();

            matCopy.Grow = false;

            if (hasAlbedo)
            {
                matCopy.AlbedoColor = metaSource.GetMeta(prefix + "albedo").AsColor();
            }
            if (hasMetallic)
            {
                matCopy.Metallic = (float)metaSource.GetMeta(prefix + "metallic").AsDouble();
            }
            if (hasRoughness)
            {
                matCopy.Roughness = (float)metaSource.GetMeta(prefix + "roughness").AsDouble();
            }
            if (hasEmission)
            {
                matCopy.EmissionEnabled = true;
                matCopy.Emission = metaSource.GetMeta(prefix + "emission").AsColor();
            }
            if (hasEmissionEnergy)
            {
                matCopy.EmissionEnabled = true;
                matCopy.EmissionEnergyMultiplier = (float)metaSource.GetMeta(prefix + "emission_energy").AsDouble();
            }

            meshInst.SetSurfaceOverrideMaterial(i, matCopy);
        }
    }

    private static Shader? GetArmorShader()
    {
        if (_armorShader == null || !GodotObject.IsInstanceValid(_armorShader))
        {
            _armorShader = Core.GameManager.GetOrLoadPinnedResource<Shader>(ArmorShaderPath);
        }
        return _armorShader;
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

    private void AttachSingleVisual(BoneAttachment3D? slot, PackedScene visualScene, ItemType type, List<Node3D> spawnedList)
    {
        if (slot == null) return;

        var instance = visualScene.Instantiate<Node3D>();
        if (instance == null) return;

        var allMeshes = new List<MeshInstance3D>();
        CollectAllMeshes(instance, allMeshes);
        foreach (var m in allMeshes)
        {
            ApplySurfaceMetadataOverrides(instance, m);
        }

        if (type == ItemType.Helmet)
        {
            _hideEyebrows = instance.HasMeta("hide_eyebrows") && instance.GetMeta("hide_eyebrows").AsBool();
            _hideHair = instance.HasMeta("hide_hair") && instance.GetMeta("hide_hair").AsBool();
        }

        ApplySlotTransform(instance, type);
        slot.AddChild(instance);
        spawnedList.Add(instance);
    }

    private void AttachLimbPair(BoneAttachment3D? leftSlot, BoneAttachment3D? rightSlot, PackedScene visualScene, List<Node3D> spawnedList)
    {
        if (leftSlot != null)
        {
            var leftInst = visualScene.Instantiate<Node3D>();
            if (leftInst != null)
            {
                ApplyVisualMetadataOverrides(leftInst, leftInst);
                leftSlot.AddChild(leftInst);
                spawnedList.Add(leftInst);
            }
        }

        if (rightSlot != null)
        {
            var rightInst = visualScene.Instantiate<Node3D>();
            if (rightInst != null)
            {
                ApplyVisualMetadataOverrides(rightInst, rightInst);
                rightInst.Scale = new Vector3(-1, 1, 1);
                rightSlot.AddChild(rightInst);
                spawnedList.Add(rightInst);
            }
        }
    }

    private void OnItemUnequipped(int slotType)
    {
        var type = (ItemType)slotType;
        RemoveVisual(type, rebuildZones: true);
    }

    private void RemoveVisual(ItemType type, bool rebuildZones = true)
    {
        if (_spawnedVisuals.TryGetValue(type, out var list))
        {
            foreach (var visual in list)
            {
                if (GodotObject.IsInstanceValid(visual))
                {
                    visual.QueueFree();
                }
            }
            _spawnedVisuals.Remove(type);
            GD.Print($"[EquipmentVisuals] Removed visuals for slot {type}");
        }

        switch (type)
        {
            case ItemType.BodyArmor:
                _hasBodyArmor = false;
                _bodyArmorIsMetal = false;
                break;
            case ItemType.Gloves:
                _hasGloves = false;
                _hideUpperArms = false;
                break;
            case ItemType.Boots:
                _hasBoots = false;
                break;
            case ItemType.Helmet:
                _hideEyebrows = false;
                _hideHair = false;
                break;
        }

        if (rebuildZones)
        {
            RebuildHeroBodyZones();
        }
    }

    private void ApplySlotTransform(Node3D instance, ItemType type)
    {
        Vector3 posOffset = Vector3.Zero;
        Vector3 rotOffset = Vector3.Zero;

        switch (type)
        {
            case ItemType.MainHand:
                posOffset = MainHandPositionOffset;
                rotOffset = MainHandRotationDegrees;
                break;
            case ItemType.OffHand:
                posOffset = OffHandPositionOffset;
                rotOffset = OffHandRotationDegrees;
                break;
            case ItemType.Helmet:
                posOffset = HeadPositionOffset;
                rotOffset = HeadRotationDegrees;
                break;
            case ItemType.BodyArmor:
                posOffset = BodyArmorPositionOffset;
                rotOffset = BodyArmorRotationDegrees;
                break;
        }

        if (posOffset != Vector3.Zero)
        {
            instance.Position += posOffset;
        }
        if (rotOffset != Vector3.Zero)
        {
            instance.RotationDegrees += rotOffset;
        }
    }
}
