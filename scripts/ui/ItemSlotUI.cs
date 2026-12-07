using Godot;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class ItemSlotUI : PanelContainer
{
    [Signal]
    public delegate void SlotRightClickedEventHandler(int slotIndex);

    [Signal]
    public delegate void EquipSlotRightClickedEventHandler(int slotType);

    [Signal]
    public delegate void SlotHoveredEventHandler(ItemData item, Rect2 slotRect, bool isEquipSlot);

    [Signal]
    public delegate void SlotUnhoveredEventHandler();

    [Export] public bool IsEquipmentSlot { get; set; }
    [Export] public ItemType EquipmentSlotType { get; set; } = ItemType.MainHand;
    [Export] public int SlotIndex { get; set; } = -1;

    private static readonly Color NormalBgColor = new(0.067f, 0.067f, 0.086f, 0.94f);
    private static readonly Color HoverBgColor = new(0.125f, 0.122f, 0.145f, 0.98f);
    private static readonly Color NormalBorderColor = new(0.24f, 0.24f, 0.29f, 0.85f);
    private static readonly Color HoverBorderColor = new(0.78f, 0.64f, 0.36f, 0.95f);

    private TextureRect _iconRect = null!;
    private TextureRect _placeholderIcon = null!;
    private Panel _rarityBorder = null!;
    private Label _placeholderLabel = null!;
    private StyleBoxFlat _borderStyle = null!;
    private StyleBoxFlat _slotBgStyle = null!;

    public ItemData? CurrentItem { get; private set; }

    public override void _Ready()
    {
        _iconRect = GetNode<TextureRect>("%ItemIcon");
        _placeholderIcon = GetNode<TextureRect>("%PlaceholderIcon");
        _rarityBorder = GetNode<Panel>("%RarityBorder");
        _placeholderLabel = GetNode<Label>("%PlaceholderLabel");

        _slotBgStyle = new StyleBoxFlat
        {
            BgColor = NormalBgColor,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = NormalBorderColor,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4
        };
        AddThemeStyleboxOverride("panel", _slotBgStyle);

        _borderStyle = new StyleBoxFlat
        {
            DrawCenter = false,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4
        };
        _rarityBorder.AddThemeStyleboxOverride("panel", _borderStyle);

        MouseEntered += OnMouseEntered;
        MouseExited += OnMouseExited;
        GuiInput += OnGuiInput;

        UpdateSlotDisplay();
    }

    public override void _ExitTree()
    {
        MouseEntered -= OnMouseEntered;
        MouseExited -= OnMouseExited;
        GuiInput -= OnGuiInput;
    }

    public void SetItem(ItemData? item)
    {
        CurrentItem = item;
        UpdateSlotDisplay();
    }

    private void UpdateSlotDisplay()
    {
        if (_iconRect == null)
        {
            return;
        }

        if (CurrentItem != null)
        {
            _iconRect.Texture = CurrentItem.Icon;
            _iconRect.Visible = CurrentItem.Icon != null;
            _placeholderIcon.Visible = false;
            _placeholderLabel.Visible = false;

            Color rarityColor = CurrentItem.Rarity.GetColor();
            _borderStyle.BorderColor = rarityColor;
            _rarityBorder.Visible = true;
        }
        else
        {
            _iconRect.Texture = null;
            _iconRect.Visible = false;
            _rarityBorder.Visible = false;

            if (IsEquipmentSlot)
            {
                string? iconPath = GetPlaceholderIconPath(EquipmentSlotType);
                _placeholderIcon.Texture = !string.IsNullOrEmpty(iconPath)
                    ? Core.GameManager.GetOrLoadPinnedResource<Texture2D>(iconPath)
                    : null;
                _placeholderIcon.Visible = _placeholderIcon.Texture != null;

                _placeholderLabel.Text = EquipmentSlotType switch
                {
                    ItemType.Helmet => "HELM",
                    ItemType.MainHand => "WEAPON",
                    ItemType.OffHand => "SHIELD",
                    ItemType.BodyArmor => "ARMOR",
                    ItemType.Gloves => "GLOVES",
                    ItemType.Boots => "BOOTS",
                    ItemType.Amulet => "AMULET",
                    ItemType.Ring => "RING 1",
                    ItemType.Ring2 => "RING 2",
                    _ => string.Empty
                };
                _placeholderLabel.Visible = !string.IsNullOrEmpty(_placeholderLabel.Text);
            }
            else
            {
                _placeholderIcon.Texture = null;
                _placeholderIcon.Visible = false;
                _placeholderLabel.Visible = false;
            }
        }
    }

    private static string? GetPlaceholderIconPath(ItemType slotType)
    {
        return slotType switch
        {
            ItemType.Helmet => "res://assets/ui/icons/ic_slot_helm.svg",
            ItemType.BodyArmor => "res://assets/ui/icons/ic_slot_armor.svg",
            ItemType.Gloves => "res://assets/ui/icons/ic_slot_gloves.svg",
            ItemType.Boots => "res://assets/ui/icons/ic_slot_boots.svg",
            ItemType.MainHand => "res://assets/ui/icons/ic_slot_weapon.svg",
            ItemType.OffHand => "res://assets/ui/icons/ic_slot_shield.svg",
            ItemType.Amulet => "res://assets/ui/icons/ic_slot_amulet.svg",
            ItemType.Ring or ItemType.Ring2 => "res://assets/ui/icons/ic_slot_ring.svg",
            _ => null
        };
    }

    private void OnGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseBtn && mouseBtn.Pressed && mouseBtn.ButtonIndex == MouseButton.Right)
        {
            if (CurrentItem != null)
            {
                if (IsEquipmentSlot)
                {
                    EmitSignal(SignalName.EquipSlotRightClicked, (int)EquipmentSlotType);
                }
                else
                {
                    EmitSignal(SignalName.SlotRightClicked, SlotIndex);
                }
                EmitSignal(SignalName.SlotUnhovered);
            }
        }
    }

    private void OnMouseEntered()
    {
        if (_slotBgStyle != null)
        {
            _slotBgStyle.BgColor = HoverBgColor;
            _slotBgStyle.BorderColor = HoverBorderColor;
        }

        if (CurrentItem != null)
        {
            EmitSignal(SignalName.SlotHovered, CurrentItem, GetGlobalRect(), IsEquipmentSlot);
        }
    }

    private void OnMouseExited()
    {
        if (_slotBgStyle != null)
        {
            _slotBgStyle.BgColor = NormalBgColor;
            _slotBgStyle.BorderColor = NormalBorderColor;
        }

        EmitSignal(SignalName.SlotUnhovered);
    }
}
