using Godot;
using Gravebound.Actors;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class StashChest : Area3D, IInteractable
{
    [Export] public string ChestName { get; set; } = "Order Stash";
    [Export] public float InteractRange { get; set; } = 2.5f;

    public string InteractPrompt => $"{ChestName} [LMB / F]";

    private Label3D? _label;
    private bool _playerInRange;

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        EnsureInteractAltAction();

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null)
        {
            _label.Text = ChestName;
            _label.Modulate = new Color(0.95f, 0.84f, 0.48f);
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
    }

    private static void EnsureInteractAltAction()
    {
        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = true;
            if (_label != null)
            {
                _label.Text = $"{ChestName}\n[LMB / F: Open]";
                _label.Modulate = new Color(0.45f, 1.0f, 0.65f);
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
                _label.Text = ChestName;
                _label.Modulate = new Color(0.95f, 0.84f, 0.48f);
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
        Core.AudioManager.Instance?.PlaySfx("sfx_ui_click");
        StashUI.Instance?.Open(hero);
    }
}
