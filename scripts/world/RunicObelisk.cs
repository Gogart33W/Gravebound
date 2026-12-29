using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class RunicObelisk : Area3D, IInteractable
{
    [Export] public string ObeliskId { get; set; } = "obelisk_oakhaven";
    [Export] public string RegionId { get; set; } = "hub_oakhaven";
    [Export] public string DisplayName { get; set; } = "Runic Obelisk";
    [Export] public float InteractRange { get; set; } = 2.9f;

    public string InteractPrompt => DisplayName;
    public bool IsActivated => GameManager.Instance?.ActivatedObelisks.Contains(ObeliskId) == true;

    private Label3D? _label;
    private OmniLight3D? _runeLight;
    private MeshInstance3D? _runeCrystal;
    private GpuParticles3D? _embers;
    private StandardMaterial3D? _crystalMat;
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

        if (!string.IsNullOrEmpty(ObeliskId))
        {
            Name = ObeliskId;
        }

        _label = GetNodeOrNull<Label3D>("Label3D");
        _runeLight = GetNodeOrNull<OmniLight3D>("RuneLight");
        _runeCrystal = GetNodeOrNull<MeshInstance3D>("RuneCrystal");
        _embers = GetNodeOrNull<GpuParticles3D>("RuneEmbers");

        if (_runeCrystal != null)
        {
            _crystalMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.30f, 0.31f, 0.33f),
                EmissionEnabled = true,
                Emission = new Color(0.32f, 0.30f, 0.26f),
                EmissionEnergyMultiplier = 0.25f,
                Roughness = 0.25f,
                Metallic = 0.2f
            };
            _runeCrystal.MaterialOverride = _crystalMat;
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;

        UpdateVisualState();
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
    }

    public override void _Process(double delta)
    {
        if (_runeCrystal != null && IsInstanceValid(_runeCrystal))
        {
            _runeCrystal.RotateY((float)delta * (IsActivated ? 1.5f : 0.35f));
        }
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
        bool wasAlreadyActivated = IsActivated;
        AudioManager.Instance?.PlaySfx("sfx_obelisk");

        string normalizedRegion = SaveSerializationHelper.NormalizeZoneId(RegionId);
        EventBus.Instance?.EmitObeliskActivated(ObeliskId, normalizedRegion);
        UpdateVisualState();

        if (!wasAlreadyActivated)
        {
            DebugCombatUI.ShowGlobalBanner(
                $"{DisplayName} Kindled",
                "Respawn point bound and progress saved.",
                3.2f);
        }

        ObeliskUI.Instance?.Open(ObeliskId);
    }

    private void UpdateVisualState()
    {
        bool active = IsActivated;
        if (_runeLight != null)
        {
            _runeLight.LightColor = active ? new Color(0.92f, 0.68f, 0.38f) : new Color(0.55f, 0.52f, 0.46f);
            _runeLight.LightEnergy = active ? 1.35f : 0.40f;
        }
        if (_crystalMat != null)
        {
            _crystalMat.AlbedoColor = active ? new Color(0.82f, 0.68f, 0.46f) : new Color(0.30f, 0.31f, 0.33f);
            _crystalMat.Emission = active ? new Color(0.88f, 0.60f, 0.28f) : new Color(0.32f, 0.30f, 0.26f);
            _crystalMat.EmissionEnergyMultiplier = active ? 1.15f : 0.25f;
        }
        if (_embers != null)
        {
            _embers.Emitting = active;
        }
        if (_label != null)
        {
            if (_playerInRange)
            {
                string stateStr = active ? "[LMB / F: Fast Travel]" : "[LMB / F: Kindle]";
                _label.Text = $"{DisplayName}\n{stateStr}";
            }
            else
            {
                _label.Text = DisplayName;
            }
            _label.Modulate = _playerInRange
                ? new Color(0.45f, 1.0f, 0.72f)
                : (active ? new Color(0.94f, 0.84f, 0.62f) : new Color(0.78f, 0.78f, 0.76f));
        }
    }
}
