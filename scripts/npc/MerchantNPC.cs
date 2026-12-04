using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Items;
using Gravebound.UI;

namespace Gravebound.NPC;

[GlobalClass]
public partial class MerchantNPC : Area3D
{
    [Export] public string NpcName { get; set; } = "Торговець";
    [Export] public string NpcRole { get; set; } = "Житель табору";
    [Export(PropertyHint.MultilineText)] public string Greeting { get; set; } = "Вітаю у таборі Оукхейвен, воїне.";
    [Export] public string QuestId { get; set; } = "";
    [Export] public bool HasShop { get; set; } = true;
    [Export] public Godot.Collections.Array<string> WarePaths { get; set; } = new();

    private Label3D? _label;
    private bool _playerInRange;
    private readonly List<ItemData> _wares = new();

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
            _label.Text = $"{NpcName}\n[E: Розмова]";
            _label.Modulate = new Color(1.0f, 0.88f, 0.45f);
        }

        foreach (string path in WarePaths)
        {
            if (ResourceLoader.Exists(path))
            {
                var item = GD.Load<ItemData>(path);
                if (item != null) _wares.Add(item);
            }
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = true;
            if (_label != null) _label.Modulate = new Color(0.4f, 1.0f, 0.65f);
        }
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _playerInRange = false;
            if (_label != null) _label.Modulate = new Color(1.0f, 0.88f, 0.45f);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_playerInRange && @event.IsActionPressed("interact"))
        {
            Interact();
            GetViewport().SetInputAsHandled();
        }
    }

    public void Interact()
    {
        NpcDialogUI.Instance?.Open(NpcName, NpcRole, Greeting, _wares, QuestId, HasShop);
    }
}
