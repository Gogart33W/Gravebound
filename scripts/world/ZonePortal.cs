using Godot;
using Gravebound.Actors;
using Gravebound.Core;

namespace Gravebound.World;

[GlobalClass]
public partial class ZonePortal : Area3D, IInteractable
{
    [Export(PropertyHint.File, "*.tscn")] public string TargetScenePath { get; set; } = "";
    [Export] public string PortalName { get; set; } = "Портал";
    [Export] public string TargetSpawnMarker { get; set; } = "";
    [Export] public float InteractRange { get; set; } = 2.6f;

    public string InteractPrompt => $"✦ {PortalName} ✦";

    private Label3D? _label;
    private bool _playerInRange;
    private bool _transitioning;

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null)
        {
            _label.Text = $"✦ {PortalName} ✦\n[ЛКМ / F: Перейти]";
            _label.Modulate = new Color(0.45f, 0.85f, 1.0f);
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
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
        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (_playerInRange && !_transitioning && @event.IsActionPressed("interact_alt"))
        {
            var hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            ActivatePortal(hero);
            GetViewport().SetInputAsHandled();
        }
    }

    public void Interact(HeroController hero)
    {
        ActivatePortal(hero);
    }

    public void ActivatePortal(HeroController? hero = null)
    {
        if (_transitioning || string.IsNullOrEmpty(TargetScenePath)) return;
        _transitioning = true;
        AudioManager.Instance?.PlaySfx("sfx_obelisk");

        if (GameManager.Instance != null)
        {
            GameManager.Instance.TransitionToZone(TargetScenePath, TargetSpawnMarker, hero);
        }
        else
        {
            var packed = GameManager.GetOrLoadPinnedScene(TargetScenePath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, TargetScenePath);
            }
        }
    }
}
