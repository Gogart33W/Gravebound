using Godot;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class ItemTooltipUI : PanelContainer
{
    private static readonly Color BronzeBorder = new(0.56f, 0.45f, 0.27f, 0.92f);
    private static readonly Color StatPositiveColor = new(0.45f, 0.92f, 0.55f, 1.0f);
    private static readonly Color StatHealColor = new(0.95f, 0.52f, 0.50f, 1.0f);

    private Label _nameLabel = null!;
    private Label _typeLabel = null!;
    private VBoxContainer _statsContainer = null!;
    private HSeparator _descSeparator = null!;
    private Label _descriptionLabel = null!;
    private Label _actionHintLabel = null!;
    private StyleBoxFlat _panelStyle = null!;
    private Font? _boldFont;

    public override void _Ready()
    {
        _nameLabel = GetNode<Label>("%ItemName");
        _typeLabel = GetNode<Label>("%ItemType");
        _statsContainer = GetNode<VBoxContainer>("%StatsContainer");
        _descSeparator = GetNode<HSeparator>("%DescSeparator");
        _descriptionLabel = GetNode<Label>("%ItemDescription");
        _actionHintLabel = GetNode<Label>("%ActionHint");
        _boldFont = Core.GameManager.GetOrLoadPinnedResource<Font>("res://assets/ui/fonts/LiberationSans-Bold.ttf");

        _panelStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.058f, 0.075f, 0.97f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = BronzeBorder,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusBottomLeft = 6,
            ContentMarginLeft = 14.0f,
            ContentMarginTop = 12.0f,
            ContentMarginRight = 14.0f,
            ContentMarginBottom = 10.0f
        };
        AddThemeStyleboxOverride("panel", _panelStyle);

        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowItemAtPoint(ItemData item, Vector2 globalPos, bool isEquippedSlot = false)
    {
        ShowItem(item, new Rect2(globalPos, Vector2.Zero), isEquippedSlot);
    }

    public void ShowItem(ItemData item, Rect2 slotRect, bool isEquippedSlot = false)
    {
        _nameLabel.Text = item.ItemName.ToUpperInvariant();
        Color rarityColor = item.Rarity.GetColor();
        _nameLabel.AddThemeColorOverride("font_color", rarityColor);

        _typeLabel.Text = $"{item.Rarity} {FormatItemType(item.Type)}".ToUpperInvariant();
        _typeLabel.AddThemeColorOverride("font_color", rarityColor.Lerp(Colors.White, 0.35f));

        if (_panelStyle != null)
        {
            _panelStyle.BorderColor = rarityColor.Lerp(BronzeBorder, 0.4f);
        }

        // Synchronously detach previous stat labels so ResetSize measures exact current content
        while (_statsContainer.GetChildCount() > 0)
        {
            Node child = _statsContainer.GetChild(0);
            _statsContainer.RemoveChild(child);
            child.QueueFree();
        }

        bool hasStats = item.StatModifiers != null && item.StatModifiers.Count > 0;
        _statsContainer.Visible = hasStats;
        if (hasStats && item.StatModifiers != null)
        {
            foreach (var kvp in item.StatModifiers)
            {
                var statLabel = new Label
                {
                    Text = FormatStatModifier(kvp.Key, kvp.Value),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                bool isHeal = kvp.Key == "heal_amount" || kvp.Key == "health_restore";
                statLabel.AddThemeColorOverride("font_color", isHeal ? StatHealColor : StatPositiveColor);
                if (_boldFont != null)
                {
                    statLabel.AddThemeFontOverride("font", _boldFont);
                }
                statLabel.AddThemeFontSizeOverride("font_size", 12);
                _statsContainer.AddChild(statLabel);
            }
        }

        bool hasDesc = !string.IsNullOrWhiteSpace(item.Description);
        _descSeparator.Visible = hasStats && hasDesc;
        if (hasDesc)
        {
            _descriptionLabel.Text = $"\"{item.Description}\"";
            _descriptionLabel.Visible = true;
        }
        else
        {
            _descriptionLabel.Visible = false;
        }

        _actionHintLabel.Text = isEquippedSlot
            ? "[Right-Click] Unequip to Bag"
            : (item.Type == ItemType.Consumable ? "[Right-Click] Use" : "[Right-Click] Equip");

        Visible = true;
        Size = Vector2.Zero;
        ResetSize();

        Vector2 tipSize = Size.Max(GetCombinedMinimumSize());
        Vector2 vpSize = GetViewportRect().Size;
        const float gap = 10.0f;
        const float margin = 12.0f;

        float x = slotRect.End.X + gap;
        if (x + tipSize.X > vpSize.X - margin)
        {
            x = slotRect.Position.X - tipSize.X - gap;
        }
        x = Mathf.Clamp(x, margin, Mathf.Max(margin, vpSize.X - tipSize.X - margin));

        float y = Mathf.Clamp(slotRect.Position.Y, margin, Mathf.Max(margin, vpSize.Y - tipSize.Y - margin));
        GlobalPosition = new Vector2(x, y);
    }

    public void HideTooltip()
    {
        Visible = false;
    }

    private static string FormatItemType(ItemType type)
    {
        return type switch
        {
            ItemType.MainHand => "Main Hand",
            ItemType.OffHand => "Off-Hand",
            ItemType.Helmet => "Helmet",
            ItemType.BodyArmor => "Body Armor",
            ItemType.Gloves => "Gloves",
            ItemType.Boots => "Boots",
            ItemType.Amulet => "Amulet",
            ItemType.Ring or ItemType.Ring2 => "Ring",
            ItemType.Consumable => "Consumable",
            _ => type.ToString()
        };
    }

    private static string FormatStatModifier(string key, float value)
    {
        string prefix = value >= 0.0f ? "+" : string.Empty;
        return key switch
        {
            "attack_power" => $"{prefix}{value:0} Attack Power",
            "armor" => $"{prefix}{value:0} Armor",
            "max_health" => $"{prefix}{value:0} Max Health",
            "max_mana" => $"{prefix}{value:0} Max Mana",
            "move_speed" => $"{prefix}{value:0.##} Move Speed",
            "fire_resist" => $"{prefix}{value:0}% Fire Resist",
            "cold_resist" => $"{prefix}{value:0}% Cold Resist",
            "poison_resist" => $"{prefix}{value:0}% Poison Resist",
            "all_resist" => $"{prefix}{value:0}% All Resistances",
            "heal_amount" or "health_restore" => $"Restores {value:0} Health",
            "mana_restore" => $"Restores {value:0} Mana",
            _ => $"{prefix}{value:0.##} {key.Replace("_", " ").Capitalize()}"
        };
    }
}
