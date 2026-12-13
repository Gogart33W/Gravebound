using Godot;
using Gravebound.Core;

namespace Gravebound.Items;

public partial class WorldItem : Area3D
{
    [Signal]
    public delegate void ItemPickedUpEventHandler(ItemData item);

    public static bool LabelsVisible { get; private set; } = false;
    private const float MaxLabelDistanceSq = 22.0f * 22.0f;

    [Export] public ItemData? Item { get; set; }
    [Export] public string PersistentPickupId { get; set; } = "";

    private Node3D _visualContainer = null!;
    private Node3D _defaultMesh = null!;
    private SubViewport? _labelViewport;
    private PanelContainer? _platePanel;
    private Label? _plateLabel;
    private Sprite3D? _labelSprite;
    private Label3D? _compatLabel3D;
    private OmniLight3D? _glowLight;
    private MeshInstance3D? _lootPillar;
    private ViewportTexture? _viewportTexture;
    private Tween? _labelTween;
    private Tween? _collectTween;
    private double _labelCullTimer;

    public override void _EnterTree()
    {
        AddToGroup("WorldItems");
    }

    public override void _Ready()
    {
        if (!string.IsNullOrWhiteSpace(PersistentPickupId) &&
            GameManager.Instance?.CollectedWorldPickups.Contains(PersistentPickupId) == true)
        {
            Item = null;
            Visible = false;
            Monitoring = false;
            Monitorable = false;
            CollisionLayer = 0;
            var col = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            col?.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
            RemoveFromGroup("WorldItems");
            QueueFree();
            return;
        }

        AddToGroup("WorldItems");
        EnsureNodes();

        if (Item != null)
        {
            Initialize(Item);
        }
    }

    public override void _ExitTree()
    {
        if (_labelTween != null && IsInstanceValid(_labelTween))
        {
            _labelTween.Kill();
        }
        _labelTween = null;

        if (_collectTween != null && IsInstanceValid(_collectTween))
        {
            _collectTween.Kill();
        }
        _collectTween = null;

        if (_labelSprite != null && IsInstanceValid(_labelSprite))
        {
            _labelSprite.Texture = null;
        }
        if (_viewportTexture != null)
        {
            _viewportTexture.Dispose();
            _viewportTexture = null;
        }
        _labelViewport = null;
        _labelSprite = null;
    }

    public override void _Process(double delta)
    {
        if (!LabelsVisible || Item == null)
        {
            return;
        }

        _labelCullTimer -= delta;
        if (_labelCullTimer > 0.0)
        {
            return;
        }
        _labelCullTimer = 0.15;

        bool withinRange = IsWithinLabelDistance();
        if (_labelSprite != null)
        {
            _labelSprite.Visible = withinRange;
        }
        if (_compatLabel3D != null)
        {
            _compatLabel3D.Visible = withinRange;
        }
    }

    private bool IsWithinLabelDistance()
    {
        var cam = GetViewport()?.GetCamera3D();
        if (cam != null && IsInstanceValid(cam))
        {
            return GlobalPosition.DistanceSquaredTo(cam.GlobalPosition) <= MaxLabelDistanceSq;
        }
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        if (hero != null && IsInstanceValid(hero))
        {
            return GlobalPosition.DistanceSquaredTo(hero.GlobalPosition) <= MaxLabelDistanceSq;
        }
        return true;
    }

    private void EnsureNodes()
    {
        _visualContainer ??= GetNodeOrNull<Node3D>("VisualContainer")!;
        _defaultMesh ??= GetNodeOrNull<Node3D>("VisualContainer/DefaultMesh")!;
        _labelViewport ??= GetNodeOrNull<SubViewport>("LabelViewport");
        _platePanel ??= GetNodeOrNull<PanelContainer>("LabelViewport/PanelContainer");
        _plateLabel ??= GetNodeOrNull<Label>("LabelViewport/PanelContainer/Label");
        _labelSprite ??= GetNodeOrNull<Sprite3D>("LabelSprite");
        _compatLabel3D ??= GetNodeOrNull<Label3D>("Label3D");
        _glowLight ??= GetNodeOrNull<OmniLight3D>("GlowLight");
        _lootPillar ??= GetNodeOrNull<MeshInstance3D>("LootPillar");

        if (_labelSprite != null && _labelViewport != null)
        {
            if (_labelSprite.Texture is ViewportTexture existingVt)
            {
                _viewportTexture = existingVt;
            }
            else if (_labelSprite.Texture == null)
            {
                _viewportTexture = _labelViewport.GetTexture();
                _labelSprite.Texture = _viewportTexture;
            }
        }
    }

    public static void ToggleLabels(SceneTree? tree = null)
    {
        tree ??= Engine.GetMainLoop() as SceneTree;
        if (tree == null)
        {
            return;
        }

        LabelsVisible = !LabelsVisible;
        foreach (var node in tree.GetNodesInGroup("WorldItems"))
        {
            if (node is WorldItem worldItem)
            {
                worldItem.SetLabelVisible(LabelsVisible);
            }
        }
        GD.Print($"[WorldItem] Loot labels: {(LabelsVisible ? "ON" : "OFF")}");
    }

    public void SetLabelVisible(bool visible)
    {
        bool show = visible && IsWithinLabelDistance();
        if (_labelSprite != null)
        {
            _labelSprite.Visible = show;
        }
        if (_compatLabel3D != null)
        {
            _compatLabel3D.Visible = show;
        }
    }

    public void Initialize(ItemData data)
    {
        Item = data;
        EnsureNodes();

        Color rarityColor = data.Rarity.GetColor();
        string displayName = data.ItemName.ToUpperInvariant();

        if (_labelViewport != null && _platePanel != null && _plateLabel != null && _labelSprite != null)
        {
            _plateLabel.Text = displayName;
            _plateLabel.AddThemeColorOverride("font_color", rarityColor);

            if (_platePanel.GetThemeStylebox("panel") is StyleBoxFlat styleBox)
            {
                StyleBoxFlat targetBox = styleBox.ResourceLocalToScene
                    ? styleBox
                    : (StyleBoxFlat)styleBox.Duplicate();
                targetBox.BgColor = new Color(0.051f, 0.055f, 0.071f, 0.88f);
                targetBox.BorderColor = new Color(rarityColor.R, rarityColor.G, rarityColor.B, 0.78f);
                if (!ReferenceEquals(targetBox, styleBox))
                {
                    _platePanel.AddThemeStyleboxOverride("panel", targetBox);
                }
            }

            Font font = _plateLabel.GetThemeFont("font") ?? ThemeDB.FallbackFont;
            int fontSize = _plateLabel.GetThemeFontSize("font_size");
            if (fontSize <= 0)
            {
                fontSize = 16;
            }

            Vector2 textSize = font.GetStringSize(displayName, HorizontalAlignment.Center, -1, fontSize);
            int vpWidth = Mathf.Max(Mathf.CeilToInt(textSize.X + 20.0f), 56);
            const int vpHeight = 30;

            _labelViewport.Size = new Vector2I(vpWidth, vpHeight);
            _labelViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

            float worldWidth = vpWidth * 0.0016f;
            var colShape = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
            if (colShape?.Shape is BoxShape3D box)
            {
                BoxShape3D targetShape = box.ResourceLocalToScene
                    ? box
                    : (BoxShape3D)box.Duplicate();
                targetShape.Size = new Vector3(Mathf.Max(worldWidth, 0.55f), box.Size.Y, box.Size.Z);
                if (!ReferenceEquals(targetShape, box))
                {
                    colShape.Shape = targetShape;
                }
            }

            SetLabelVisible(LabelsVisible);

            if (LabelsVisible)
            {
                if (_labelTween != null && IsInstanceValid(_labelTween))
                {
                    _labelTween.Kill();
                }
                _labelSprite.Scale = new Vector3(0.6f, 0.6f, 0.6f);
                _labelTween = CreateTween();
                _labelTween.TweenProperty(_labelSprite, "scale", Vector3.One, 0.22f)
                    .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            }
        }

        // Update Visual Mesh (lying on the ground)
        if (_visualContainer != null)
        {
            foreach (Node child in _visualContainer.GetChildren())
            {
                if (child != _defaultMesh)
                {
                    child.QueueFree();
                }
            }

            float randomYaw = (float)GD.RandRange(0.0f, Mathf.Tau);
            _visualContainer.Rotation = new Vector3(0.0f, randomYaw, 0.0f);
            _visualContainer.Position = Vector3.Zero;

            PackedScene? groundScene = data.GroundVisual;
            if (groundScene == null)
            {
                bool isWearable = data.Type is ItemType.BodyArmor or ItemType.Gloves or ItemType.Boots or ItemType.Helmet;
                if (!isWearable)
                {
                    groundScene = data.WorldVisual;
                }
            }

            if (groundScene != null)
            {
                if (_defaultMesh != null)
                {
                    _defaultMesh.Visible = false;
                }
                var customVisual = groundScene.Instantiate<Node3D>();
                EquipmentVisuals.ApplyVisualMetadataOverrides(customVisual, customVisual);
                _visualContainer.AddChild(customVisual);
            }
            else if (_defaultMesh != null)
            {
                _defaultMesh.Visible = true;
            }
        }

        // Soft ground illumination (tight shadowless range to minimize Forward+ light clustering)
        if (_glowLight != null)
        {
            _glowLight.LightColor = rarityColor;
            _glowLight.LightEnergy = data.Rarity switch
            {
                ItemRarity.Unique => 1.2f,
                ItemRarity.Rare => 0.8f,
                ItemRarity.Magic => 0.45f,
                _ => 0.22f
            };
            _glowLight.OmniRange = data.Rarity switch
            {
                ItemRarity.Unique => 1.75f,
                ItemRarity.Rare => 1.35f,
                ItemRarity.Magic => 1.0f,
                _ => 0.75f
            };
        }

        // Procedural rarity light pillar (hidden for Common, colored beam for Magic/Rare/Unique)
        if (_lootPillar != null)
        {
            bool showPillar = data.Rarity != ItemRarity.Common;
            _lootPillar.Visible = showPillar;
            if (showPillar)
            {
                float heightScale = data.Rarity switch
                {
                    ItemRarity.Unique => 1.55f,
                    ItemRarity.Rare => 1.15f,
                    _ => 0.85f
                };
                float widthScale = data.Rarity switch
                {
                    ItemRarity.Unique => 1.25f,
                    ItemRarity.Rare => 1.05f,
                    _ => 0.85f
                };
                float intensity = data.Rarity switch
                {
                    ItemRarity.Unique => 2.40f,
                    ItemRarity.Rare => 1.65f,
                    _ => 1.15f
                };

                _lootPillar.Scale = new Vector3(widthScale, heightScale, widthScale);
                _lootPillar.Position = new Vector3(0.0f, 1.2f * heightScale, 0.0f);
                _lootPillar.SetInstanceShaderParameter("pillar_color", rarityColor);
                _lootPillar.SetInstanceShaderParameter("intensity", intensity);
            }
        }
    }

    public ItemData? Collect()
    {
        if (Item == null)
        {
            return null;
        }

        var collectedItem = Item;
        Item = null;
        if (!string.IsNullOrWhiteSpace(PersistentPickupId))
        {
            GameManager.Instance?.CollectedWorldPickups.Add(PersistentPickupId);
        }
        EmitSignal(SignalName.ItemPickedUp, collectedItem);
        GD.Print($"[WorldItem] Picked up: [{collectedItem.Rarity}] {collectedItem.ItemName}");

        if (_lootPillar != null)
        {
            _lootPillar.Visible = false;
        }

        if (_labelTween != null && IsInstanceValid(_labelTween))
        {
            _labelTween.Kill();
            _labelTween = null;
        }
        if (_collectTween != null && IsInstanceValid(_collectTween))
        {
            _collectTween.Kill();
        }

        var tween = CreateTween();
        _collectTween = tween;
        tween.SetParallel(true);
        tween.TweenProperty(this, "scale", new Vector3(0.01f, 0.01f, 0.01f), 0.15f);
        if (_labelSprite != null)
        {
            tween.TweenProperty(_labelSprite, "modulate:a", 0.0f, 0.15f);
            tween.TweenProperty(_labelSprite, "scale", new Vector3(0.01f, 0.01f, 0.01f), 0.15f);
        }
        tween.Chain().TweenCallback(Callable.From(QueueFree));

        return collectedItem;
    }
}
