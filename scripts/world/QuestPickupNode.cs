using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Items;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class QuestPickupNode : Area3D, IInteractable
{
    [Export] public string PickupId { get; set; } = "ashbloom_1";
    [Export] public string ItemId { get; set; } = "ashbloom";
    [Export] public string PromptTitle { get; set; } = "Ashbloom";
    [Export] public bool IsSwordShrine { get; set; } = false;
    [Export] public float InteractRange { get; set; } = 2.3f;

    public string InteractPrompt => PromptTitle;
    public bool IsCollected => _collected || GameManager.Instance?.CollectedWorldPickups.Contains(PickupId) == true;

    private Node3D? _herbVisual;
    private Node3D? _swordShrineVisual;
    private OmniLight3D? _light;
    private Label3D? _label;
    private bool _playerInRange;
    private bool _collected;
    private bool _signalsConnected;

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        _herbVisual = GetNodeOrNull<Node3D>("HerbVisual");
        _swordShrineVisual = GetNodeOrNull<Node3D>("SwordShrineVisual");
        _light = GetNodeOrNull<OmniLight3D>("GlowLight");
        _label = GetNodeOrNull<Label3D>("Label3D");

        if (_herbVisual != null) _herbVisual.Visible = !IsSwordShrine;
        if (_swordShrineVisual != null) _swordShrineVisual.Visible = IsSwordShrine;

        if (_light != null)
        {
            _light.LightColor = IsSwordShrine
                ? new Color(0.92f, 0.76f, 0.46f)
                : new Color(1.0f, 0.45f, 0.32f);
        }

        if (_label != null)
        {
            _label.Text = PromptTitle;
            _label.Modulate = IsSwordShrine
                ? new Color(0.92f, 0.76f, 0.46f)
                : new Color(1.0f, 0.65f, 0.48f);
        }

        if (GameManager.Instance?.CollectedWorldPickups.Contains(PickupId) == true)
        {
            MarkHiddenAndFree();
            return;
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
        _signalsConnected = true;
    }

    public override void _ExitTree()
    {
        if (_signalsConnected)
        {
            BodyEntered -= OnBodyEntered;
            BodyExited -= OnBodyExited;
            _signalsConnected = false;
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is HeroController && !_collected)
        {
            _playerInRange = true;
            if (_label != null)
            {
                _label.Text = $"{PromptTitle}\n[LMB / F: Collect]";
                _label.Modulate = new Color(0.45f, 1.0f, 0.72f);
            }
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController && !_collected)
        {
            _playerInRange = false;
            if (_label != null)
            {
                _label.Text = PromptTitle;
                _label.Modulate = IsSwordShrine
                    ? new Color(0.92f, 0.76f, 0.46f)
                    : new Color(1.0f, 0.65f, 0.48f);
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_collected || HeroController.IsModalUiOpen(GetTree()))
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
        if (_collected || hero == null)
        {
            return;
        }

        ItemData? item = GameManager.Instance?.ResolveItemById(ItemId);
        if (item == null)
        {
            GD.PushWarning($"[QuestPickupNode] Could not resolve ItemId '{ItemId}'");
            return;
        }

        if (hero.Inventory != null && !hero.Inventory.TryAddItem(item))
        {
            DebugCombatUI.ShowGlobalBanner("Backpack Full!", $"No room for: {item.ItemName}", 2.5f);
            return;
        }

        _collected = true;
        GameManager.Instance?.CollectedWorldPickups.Add(PickupId);
        EventBus.Instance?.EmitItemPickedUp(ItemId);
        AudioManager.Instance?.PlaySfx("sfx_pickup");

        DebugCombatUI.ShowGlobalBanner($"Collected: {item.ItemName}", item.Description, 3.0f);
        MarkHiddenAndFree();
    }

    private void MarkHiddenAndFree()
    {
        _collected = true;
        Visible = false;
        Monitoring = false;
        Monitorable = false;
        var col = GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
        if (col != null)
        {
            col.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        }
        QueueFree();
    }
}
