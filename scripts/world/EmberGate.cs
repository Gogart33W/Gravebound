using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class EmberGate : Area3D, IInteractable
{
    [Export] public int RequiredShards { get; set; } = 1;
    [Export] public string GateId { get; set; } = "ember_gate_necropolis";
    [Export] public float InteractRange { get; set; } = 3.2f;

    public string InteractPrompt => IsOpened ? "✦ Брама Попелу (Відкрито) ✦" : "🔥 Брама Ефірного Вогню";
    public bool IsOpened { get; private set; }

    private CollisionShape3D? _barrierCollider;
    private MeshInstance3D? _sealBarrier;
    private Node3D? _metalGate;
    private OmniLight3D? _sealLight;
    private Label3D? _label;
    private bool _playerInRange;

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        _barrierCollider = GetNodeOrNull<CollisionShape3D>("GateBarrier/BarrierCollision");
        _sealBarrier = GetNodeOrNull<MeshInstance3D>("SealBarrier");
        _metalGate = GetNodeOrNull<Node3D>("MetalGate");
        _sealLight = GetNodeOrNull<OmniLight3D>("SealLight");
        _label = GetNodeOrNull<Label3D>("Label3D");

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;

        bool alreadyOpened = GameManager.Instance?.CollectedWorldPickups.Contains($"gate:{GateId}") == true;
        if (alreadyOpened)
        {
            SetOpenedState(immediate: true);
        }
        else
        {
            UpdateLockedLabel();
        }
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
            if (!IsOpened) UpdateLockedLabel();
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = false;
            if (!IsOpened) UpdateLockedLabel();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (_playerInRange && !IsOpened && @event.IsActionPressed("interact_alt"))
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

        int owned = GameManager.Instance?.OwnedChaliceShards ?? 0;
        if (owned < RequiredShards)
        {
            AudioManager.Instance?.PlaySfx("sfx_ui_click");
            string msg = $"Sealed by the Ember Gate — Requires {RequiredShards} Chalice Shard ({owned}/{RequiredShards})";
            DebugCombatUI.ShowGlobalBanner("🔥 Брама запечатана", msg, 3.2f);
            UpdateLockedLabel();
            return;
        }

        GameManager.Instance?.CollectedWorldPickups.Add($"gate:{GateId}");
        AudioManager.Instance?.PlaySfx("sfx_obelisk");
        SetOpenedState(immediate: false);
        DebugCombatUI.ShowGlobalBanner(
            "✦ Печать Вогню знято! ✦",
            "Шлях до святилища Мор-Гула відкрито.",
            3.5f);
    }

    private void UpdateLockedLabel()
    {
        if (_label == null || IsOpened) return;
        int owned = GameManager.Instance?.OwnedChaliceShards ?? 0;
        _label.Text = $"🔥 Брама Попелу\n[Потрібен Уламок Чаші: {owned}/{RequiredShards}]";
        _label.Modulate = owned >= RequiredShards
            ? new Color(0.45f, 1.0f, 0.72f)
            : new Color(1.0f, 0.48f, 0.25f);
    }

    private void SetOpenedState(bool immediate)
    {
        IsOpened = true;
        if (_barrierCollider != null)
        {
            if (immediate)
            {
                _barrierCollider.Disabled = true;
            }
            else
            {
                _barrierCollider.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
            }
        }

        if (_label != null)
        {
            _label.Text = "✦ Браму Відчинено ✦";
            _label.Modulate = new Color(0.55f, 0.95f, 0.75f);
        }

        if (_sealLight != null)
        {
            _sealLight.LightColor = new Color(0.45f, 0.85f, 1.0f);
            _sealLight.LightEnergy = 1.2f;
        }

        if (immediate)
        {
            if (_sealBarrier != null) _sealBarrier.Visible = false;
            if (_metalGate != null) _metalGate.Position += new Vector3(0.0f, 3.2f, 0.0f);
            return;
        }

        var tween = CreateTween();
        tween.SetParallel(true);
        if (_metalGate != null)
        {
            tween.TweenProperty(_metalGate, "position:y", _metalGate.Position.Y + 3.2f, 0.9f)
                 .SetTrans(Tween.TransitionType.Quad)
                 .SetEase(Tween.EaseType.Out);
        }
        if (_sealBarrier != null)
        {
            tween.TweenProperty(_sealBarrier, "scale:y", 0.02f, 0.65f);
            tween.Chain().TweenCallback(Callable.From(() =>
            {
                if (IsInstanceValid(_sealBarrier)) _sealBarrier.Visible = false;
            }));
        }
    }
}
