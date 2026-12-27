using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.Quests;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class LorePedestal : Area3D, IInteractable
{
    [Export] public string LoreId { get; set; } = "lore_1";
    [Export] public string DisplayTitle { get; set; } = "Ancient Record";
    [Export] public float InteractRange { get; set; } = 2.4f;

    public string InteractPrompt => DisplayTitle;
    public bool IsCollected =>
        GameManager.Instance?.CollectedWorldPickups.Contains($"lore:{LoreId}") == true ||
        QuestManager.Instance?.IsLoreUnlocked(LoreId) == true;

    private Label3D? _label;
    private OmniLight3D? _light;
    private MeshInstance3D? _scrollMesh;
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

        _label = GetNodeOrNull<Label3D>("Label3D");
        _light = GetNodeOrNull<OmniLight3D>("GlowLight");
        _scrollMesh = GetNodeOrNull<MeshInstance3D>("ScrollMesh");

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
        if (_scrollMesh != null && IsInstanceValid(_scrollMesh) && !IsCollected)
        {
            _scrollMesh.RotateY((float)delta * 1.1f);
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
        var qm = QuestManager.Instance;
        qm?.UnlockLore(LoreId);
        GameManager.Instance?.CollectedWorldPickups.Add($"lore:{LoreId}");
        AudioManager.Instance?.PlaySfx("sfx_pickup");

        var entry = qm?.GetLore(LoreId);
        string title = entry?.Title ?? DisplayTitle;
        string excerpt = entry?.Text ?? "Record added to Journal [L].";
        if (excerpt.Length > 140)
        {
            excerpt = excerpt[..137] + "...";
        }
        DebugCombatUI.ShowGlobalBanner($"{title} (Journal [L])", excerpt, 4.5f);

        UpdateVisualState();
    }

    private void UpdateVisualState()
    {
        bool collected = IsCollected;
        if (_light != null)
        {
            _light.LightEnergy = collected ? 0.45f : 2.1f;
        }
        if (_scrollMesh != null)
        {
            _scrollMesh.Visible = !collected;
        }
        if (_label != null)
        {
            var entry = QuestManager.Instance?.GetLore(LoreId);
            string title = entry?.Title ?? DisplayTitle;
            if (_playerInRange)
            {
                _label.Text = collected
                    ? $"{title}\n[Read - Journal L]"
                    : $"{title}\n[LMB / F: Read]";
            }
            else
            {
                _label.Text = title;
            }
            _label.Modulate = _playerInRange
                ? new Color(0.45f, 1.0f, 0.72f)
                : (collected ? new Color(0.65f, 0.65f, 0.72f) : new Color(0.98f, 0.86f, 0.44f));
        }
    }
}
