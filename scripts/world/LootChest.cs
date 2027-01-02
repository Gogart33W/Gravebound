using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Items;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class LootChest : Area3D, IInteractable
{
    [Export] public string ChestId { get; set; } = "chest_highland_barrow_sanctum";
    [Export] public string ChestName { get; set; } = "Thane's Burial Chest";
    [Export] public string RequiredAliveNodeName { get; set; } = "MiniBoss_ThaneGreyStone";
    [Export] public ItemData? GuaranteedItem { get; set; }
    [Export] public LootTable? DropTable { get; set; }
    [Export] public int BonusGold { get; set; } = 85;
    [Export] public float InteractRange { get; set; } = 2.6f;

    public bool IsOpened { get; private set; }
    public string InteractPrompt => IsOpened ? $"{ChestName} (Opened)" : $"{ChestName} [LMB / F]";

    private Node3D? _lid;
    private OmniLight3D? _glowLight;
    private Label3D? _label;
    private bool _playerInRange;
    private bool _signalsConnected;
    private Tween? _lidTween;

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        _lid = GetNodeOrNull<Node3D>("ChestVisual/chest_gold/chest_gold_lid")
            ?? GetNodeOrNull<Node3D>("ChestVisual")?.FindChild("chest_gold_lid", true, false) as Node3D;
        _glowLight = GetNodeOrNull<OmniLight3D>("GlowLight");
        _label = GetNodeOrNull<Label3D>("Label3D");

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _signalsConnected = true;

        if (!string.IsNullOrWhiteSpace(ChestId) &&
            GameManager.Instance?.CollectedWorldPickups.Contains($"chest:{ChestId}") == true)
        {
            ApplyOpenedState(immediate: true);
        }
        else
        {
            UpdateVisualState();
        }
    }

    public override void _ExitTree()
    {
        if (_signalsConnected)
        {
            BodyEntered -= OnBodyEntered;
            BodyExited -= OnBodyExited;
            _signalsConnected = false;
        }

        if (_lidTween != null && IsInstanceValid(_lidTween))
        {
            _lidTween.Kill();
        }
        _lidTween = null;
    }

    public bool IsSealedByGuardian()
    {
        if (string.IsNullOrWhiteSpace(RequiredAliveNodeName))
        {
            return false;
        }

        Node? searchRoot = Owner ?? GetParent();
        Node? currentScene = GetTree()?.CurrentScene;
        if (currentScene != null && (searchRoot == null || currentScene.IsAncestorOf(this)))
        {
            searchRoot = currentScene;
        }

        Node? guardianNode = searchRoot?.FindChild(RequiredAliveNodeName, true, false);
        return guardianNode is DummyEnemy guardian && IsInstanceValid(guardian) && !guardian.IsDead;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = true;
            UpdateVisualState();
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = false;
            UpdateVisualState();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsOpened || HeroController.IsModalUiOpen(GetTree()))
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
        if (IsOpened)
        {
            return;
        }

        if (IsSealedByGuardian())
        {
            AudioManager.Instance?.PlaySfx("sfx_ui_click");
            DebugCombatUI.ShowGlobalBanner(
                "Chest Sealed",
                "Defeat Thane of the Grey Stone to break the burial ward.",
                3.2f);
            UpdateVisualState();
            return;
        }

        if (!string.IsNullOrWhiteSpace(ChestId))
        {
            GameManager.Instance?.CollectedWorldPickups.Add($"chest:{ChestId}");
        }

        ApplyOpenedState(immediate: false);
        AudioManager.Instance?.PlaySfx("sfx_pickup");

        if (BonusGold > 0)
        {
            if (hero?.Inventory != null)
            {
                hero.Inventory.AddGold(BonusGold);
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.Gold += BonusGold;
            }
        }

        SpawnLootDrops();

        string bannerSub = BonusGold > 0
            ? $"Claimed {BonusGold} gold and barrow relics."
            : "Claimed the barrow's relics.";
        DebugCombatUI.ShowGlobalBanner(ChestName, bannerSub, 3.6f);

        if (IsInsideTree())
        {
            SaveSystem.Instance?.SaveGame();
        }
    }

    private void SpawnLootDrops()
    {
        var items = new List<ItemData>();
        if (GuaranteedItem != null)
        {
            items.Add(GuaranteedItem);
        }

        if (DropTable != null)
        {
            var rolled = DropTable.RollDrops();
            foreach (var item in rolled)
            {
                if (item != null)
                {
                    items.Add(item);
                }
            }
        }

        if (items.Count == 0 || !IsInsideTree())
        {
            return;
        }

        var itemScene = GameManager.GetOrLoadPinnedResource<PackedScene>("res://scenes/items/WorldItem.tscn")
            ?? GD.Load<PackedScene>("res://scenes/items/WorldItem.tscn");
        if (itemScene == null)
        {
            return;
        }

        Node lootParent = GetTree()?.CurrentScene ?? Owner ?? GetParent() ?? this;
        Vector3 frontDir = GlobalBasis * new Vector3(0.0f, 0.0f, 1.35f);
        Vector3 spawnOrigin = GlobalPosition + frontDir;

        for (int i = 0; i < items.Count; i++)
        {
            var worldItem = itemScene.Instantiate<WorldItem>();
            float spreadX = items.Count == 1
                ? 0.0f
                : Mathf.Lerp(-0.75f, 0.75f, i / (float)Math.Max(1, items.Count - 1));
            float jitterZ = (float)GD.RandRange(-0.20f, 0.40f);
            Vector3 offset = GlobalBasis * new Vector3(spreadX, 0.0f, jitterZ);

            worldItem.Position = spawnOrigin + offset;
            lootParent.AddChild(worldItem);
            worldItem.Initialize(items[i]);

            float targetY = worldItem.Position.Y;
            worldItem.Position += Vector3.Up * 0.6f;
            var tween = worldItem.CreateTween();
            tween.SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(worldItem, "position:y", targetY, 0.35f);
        }
    }

    private void ApplyOpenedState(bool immediate)
    {
        IsOpened = true;
        if (immediate)
        {
            CollisionLayer = 0;
        }
        else
        {
            SetDeferred(CollisionObject3D.PropertyName.CollisionLayer, 0u);
        }

        if (_lid != null && IsInstanceValid(_lid))
        {
            if (immediate)
            {
                Vector3 rot = _lid.RotationDegrees;
                rot.X = -75.0f;
                _lid.RotationDegrees = rot;
            }
            else
            {
                if (_lidTween != null && IsInstanceValid(_lidTween))
                {
                    _lidTween.Kill();
                }
                _lidTween = CreateTween();
                _lidTween.TweenProperty(_lid, "rotation_degrees:x", -75.0f, 0.45f)
                    .SetTrans(Tween.TransitionType.Quad)
                    .SetEase(Tween.EaseType.Out);
            }
        }

        if (_glowLight != null)
        {
            _glowLight.LightEnergy = 0.25f;
        }

        UpdateVisualState();
    }

    private void UpdateVisualState()
    {
        if (_label == null)
        {
            return;
        }

        if (IsOpened)
        {
            _label.Text = $"{ChestName}\n[Opened]";
            _label.Modulate = new Color(0.65f, 0.65f, 0.72f);
            return;
        }

        bool sealedByGuardian = IsSealedByGuardian();
        if (sealedByGuardian)
        {
            _label.Text = _playerInRange ? $"{ChestName}\n[Sealed by Guardian]" : ChestName;
            _label.Modulate = new Color(1.0f, 0.50f, 0.28f);
        }
        else if (_playerInRange)
        {
            _label.Text = $"{ChestName}\n[LMB / F: Open]";
            _label.Modulate = new Color(0.45f, 1.0f, 0.72f);
        }
        else
        {
            _label.Text = ChestName;
            _label.Modulate = new Color(0.98f, 0.84f, 0.42f);
        }
    }
}
