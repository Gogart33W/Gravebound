using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Items;
using Gravebound.Quests;
using Gravebound.UI;
using Gravebound.World;

namespace Gravebound.NPC;

[GlobalClass]
public partial class MerchantNPC : Area3D, IInteractable
{
    [Export] public string NpcName { get; set; } = "Торговець";
    [Export] public string NpcRole { get; set; } = "Житель табору";
    [Export(PropertyHint.MultilineText)] public string Greeting { get; set; } = "Вітаю у таборі Оукхейвен, воїне.";
    [Export] public string QuestId { get; set; } = "";
    [Export] public string[] QuestIds { get; set; } = Array.Empty<string>();
    [Export] public bool HasShop { get; set; } = true;
    [Export] public Godot.Collections.Array<string> WarePaths { get; set; } = new();
    [Export] public Texture2D? Portrait { get; set; }
    [Export] public string PortraitPath { get; set; } = "";
    [Export] public float InteractRange { get; set; } = 2.6f;

    public string InteractPrompt => HasShop ? $"{NpcName} — Торгівля / Квести" : $"{NpcName} — Розмова";

    private Label3D? _label;
    private Label3D? _questMarker;
    private bool _playerInRange;
    private readonly List<ItemData> _wares = new();
    private readonly List<string> _effectiveQuestIds = new();

    public override void _Ready()
    {
        CollisionLayer = 8;
        CollisionMask = 2;

        if (!InputMap.HasAction("interact_alt"))
        {
            InputMap.AddAction("interact_alt");
            InputMap.ActionAddEvent("interact_alt", new InputEventKey { Keycode = Key.F, PhysicalKeycode = Key.F });
        }

        BuildEffectiveQuestIds();

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null)
        {
            string action = HasShop ? "Торгівля / Квест" : "Розмова";
            _label.Text = $"{NpcName}\n[ЛКМ / F: {action}]";
            _label.Modulate = new Color(1.0f, 0.88f, 0.45f);
        }

        _questMarker = GetNodeOrNull<Label3D>("QuestMarker");
        if (_questMarker == null)
        {
            _questMarker = new Label3D
            {
                Name = "QuestMarker",
                Position = new Vector3(0.0f, 2.85f, 0.0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FixedSize = true,
                PixelSize = 0.0022f,
                NoDepthTest = true,
                FontSize = 28,
                OutlineSize = 8,
                Visible = false
            };
            AddChild(_questMarker);
        }

        if (Portrait == null && !string.IsNullOrEmpty(PortraitPath) && ResourceLoader.Exists(PortraitPath))
        {
            Portrait = GD.Load<Texture2D>(PortraitPath);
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

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.QuestsUpdated += UpdateQuestMarker;
        }
        UpdateQuestMarker();
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
        if (QuestManager.Instance != null && IsInstanceValid(QuestManager.Instance))
        {
            QuestManager.Instance.QuestsUpdated -= UpdateQuestMarker;
        }
    }

    private void BuildEffectiveQuestIds()
    {
        _effectiveQuestIds.Clear();
        if (QuestIds != null)
        {
            foreach (string id in QuestIds)
            {
                if (!string.IsNullOrWhiteSpace(id) && !_effectiveQuestIds.Contains(id))
                {
                    _effectiveQuestIds.Add(id);
                }
            }
        }
        if (!string.IsNullOrWhiteSpace(QuestId) && !_effectiveQuestIds.Contains(QuestId))
        {
            _effectiveQuestIds.Add(QuestId);
        }
    }

    public IReadOnlyList<string> GetEffectiveQuestIds()
    {
        if (_effectiveQuestIds.Count == 0)
        {
            BuildEffectiveQuestIds();
        }
        return _effectiveQuestIds;
    }

    public string GetQuestMarkerSymbol()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return "";

        bool hasAvailable = false;
        foreach (string id in GetEffectiveQuestIds())
        {
            var q = qm.GetQuest(id);
            if (q == null || q.IsCompleted) continue;
            if (q.IsReadyToTurnIn)
            {
                return "[?]";
            }
            if (q.IsUnlocked && !q.IsAccepted)
            {
                hasAvailable = true;
            }
        }

        return hasAvailable ? "[!]" : "";
    }

    public void UpdateQuestMarker()
    {
        if (_questMarker == null) return;

        string symbol = GetQuestMarkerSymbol();
        if (symbol == "[?]")
        {
            _questMarker.Text = "[?]";
            _questMarker.Modulate = new Color(0.25f, 0.96f, 0.55f); // Emerald
            _questMarker.Visible = true;
        }
        else if (symbol == "[!]")
        {
            _questMarker.Text = "[!]";
            _questMarker.Modulate = new Color(1.0f, 0.84f, 0.22f); // Gold
            _questMarker.Visible = true;
        }
        else
        {
            _questMarker.Visible = false;
        }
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
        Texture2D? portrait = Portrait;
        if (portrait == null && !string.IsNullOrEmpty(PortraitPath) && ResourceLoader.Exists(PortraitPath))
        {
            portrait = GD.Load<Texture2D>(PortraitPath);
        }

        NpcDialogUI.Instance?.Open(NpcName, NpcRole, Greeting, _wares, GetEffectiveQuestIds(), HasShop, portrait);
    }

    public void Interact()
    {
        var hero = GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
        if (hero != null)
        {
            Interact(hero);
        }
    }
}
