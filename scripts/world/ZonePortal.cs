using Godot;
using Gravebound.Actors;

namespace Gravebound.World;

[GlobalClass]
public partial class ZonePortal : Area3D
{
    [Export(PropertyHint.File, "*.tscn")] public string TargetScenePath { get; set; } = "";
    [Export] public string PortalName { get; set; } = "Портал";

    private Label3D? _label;
    private bool _playerInRange;
    private bool _transitioning;

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact"))
        {
            InputMap.AddAction("interact");
            InputMap.ActionAddEvent("interact", new InputEventKey { Keycode = Key.E, PhysicalKeycode = Key.E });
        }

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null)
        {
            _label.Text = $"✦ {PortalName} ✦\n[E: Перейти]";
            _label.Modulate = new Color(0.45f, 0.85f, 1.0f);
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = true;
            if (_label != null) _label.Modulate = new Color(0.4f, 1.0f, 0.7f);
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = false;
            if (_label != null) _label.Modulate = new Color(0.45f, 0.85f, 1.0f);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_playerInRange && !_transitioning && @event.IsActionPressed("interact"))
        {
            ActivatePortal();
            GetViewport().SetInputAsHandled();
        }
    }

    public void ActivatePortal()
    {
        if (_transitioning || string.IsNullOrEmpty(TargetScenePath)) return;
        _transitioning = true;
        GetTree().ChangeSceneToFile(TargetScenePath);
    }
}
