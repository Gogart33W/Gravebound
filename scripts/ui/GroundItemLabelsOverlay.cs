using System;
using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class GroundItemLabelsOverlay : Control
{
    private const string ThemePath = "res://assets/ui/themes/gravebound_theme.tres";
    private const string BoldFontPath = "res://assets/ui/fonts/LiberationSans-Bold.ttf";
    private const float EdgePaddingPx = 10.0f;
    private const float StackGapPx = 4.0f;
    private const float MaxStackShiftPx = 180.0f;
    public const float MaxFocusDistance = 48.0f;
    public const float MaxCameraFocusDistance = 60.0f;
    private const float MaxFocusDistanceSq = MaxFocusDistance * MaxFocusDistance;
    private const float MaxCameraFocusDistanceSq = MaxCameraFocusDistance * MaxCameraFocusDistance;

    private static readonly Color DefaultBgColor = new(0.04f, 0.042f, 0.055f, 0.86f);
    private static readonly Color HoverBgColor = new(0.11f, 0.105f, 0.135f, 0.96f);

    public static GroundItemLabelsOverlay? Instance { get; private set; }
    public static bool IsOverlayActive => Instance != null && IsInstanceValid(Instance) && Instance.IsInsideTree();

    private sealed class PillEntry
    {
        public PanelContainer Panel = null!;
        public Label TextLabel = null!;
        public StyleBoxFlat Style = null!;
        public WorldItem? BoundItem;
        public Color RarityColor;
        public bool IsHovered;
        public string CachedText = "";
    }

    private readonly List<PillEntry> _pool = new();
    private readonly List<(WorldItem Item, Vector2 ScreenPos)> _visibleScratch = new();
    private readonly List<Rect2> _placedRectsScratch = new();
    private readonly List<Rect2> _activeRectsReadOnly = new();

    private Theme? _theme;
    private FontFile? _boldFont;

    public int ActivePillCount { get; private set; }

    public IReadOnlyList<Rect2> GetActivePillRects() => _activeRectsReadOnly;

    public Control? GetPillControlForItem(WorldItem item)
    {
        for (int i = 0; i < ActivePillCount && i < _pool.Count; i++)
        {
            if (_pool[i].BoundItem == item && _pool[i].Panel.Visible)
            {
                return _pool[i].Panel;
            }
        }
        return null;
    }

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        for (int i = 0; i < _pool.Count; i++)
        {
            _pool[i].BoundItem = null;
        }
        _visibleScratch.Clear();
        _placedRectsScratch.Clear();
        _activeRectsReadOnly.Clear();
        ActivePillCount = 0;
    }

    public override void _Ready()
    {
        AnchorRight = 1.0f;
        AnchorBottom = 1.0f;
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        ClipContents = true;

        _theme = Core.GameManager.GetOrLoadPinnedResource<Theme>(ThemePath);
        _boldFont = Core.GameManager.GetOrLoadPinnedResource<FontFile>(BoldFontPath);
        if (_theme != null)
        {
            Theme = _theme;
        }

        Visible = false;
    }

    public void HideAllPills()
    {
        Visible = false;
        ActivePillCount = 0;
        _activeRectsReadOnly.Clear();
        for (int i = 0; i < _pool.Count; i++)
        {
            PillEntry entry = _pool[i];
            entry.BoundItem = null;
            entry.IsHovered = false;
            if (IsInstanceValid(entry.Panel))
            {
                entry.Panel.Visible = false;
            }
        }
    }

    public override void _Process(double delta)
    {
        SceneTree? tree = GetTree();
        if (tree == null ||
            !WorldItem.LabelsVisible ||
            Core.GameManager.Instance?.IsSpectatorMode == true ||
            tree.Paused ||
            HeroController.IsModalUiOpen(tree))
        {
            HideAllPills();
            return;
        }

        Viewport? viewport = GetViewport();
        Camera3D? cam = viewport?.GetCamera3D();
        Vector2 vpSize = viewport?.GetVisibleRect().Size ?? Vector2.Zero;
        if (cam == null || !IsInstanceValid(cam) || vpSize.X <= 1.0f || vpSize.Y <= 1.0f)
        {
            HideAllPills();
            return;
        }

        Vector3 camWorldPos = cam.GlobalPosition;
        Node3D? hero = tree.GetFirstNodeInGroup("Hero") as Node3D;
        Vector3? heroWorldPos = (hero != null && IsInstanceValid(hero) && hero.IsInsideTree())
            ? hero.GlobalPosition
            : null;

        _visibleScratch.Clear();
        foreach (Node node in tree.GetNodesInGroup("WorldItems"))
        {
            if (node is not WorldItem item || !IsInstanceValid(item) || !item.IsInsideTree() || !item.Visible || item.Item == null)
            {
                continue;
            }

            if (!IsWithinFocusDistance(item.GlobalPosition, heroWorldPos, camWorldPos))
            {
                continue;
            }

            Vector3 anchorWorld = item.LabelAnchorWorldPos;
            if (cam.IsPositionBehind(anchorWorld))
            {
                continue;
            }

            Vector2 screenPos = cam.UnprojectPosition(anchorWorld);
            if (screenPos.X < -120.0f || screenPos.X > vpSize.X + 120.0f ||
                screenPos.Y < -60.0f || screenPos.Y > vpSize.Y + 60.0f)
            {
                continue;
            }

            _visibleScratch.Add((item, screenPos));
        }

        if (_visibleScratch.Count == 0)
        {
            HideAllPills();
            return;
        }

        _visibleScratch.Sort((a, b) =>
        {
            int cmp = b.ScreenPos.Y.CompareTo(a.ScreenPos.Y);
            return cmp != 0 ? cmp : a.Item.GetInstanceId().CompareTo(b.Item.GetInstanceId());
        });

        Visible = true;
        Rect2 hotbarRect = DebugCombatUI.Instance?.GetBottomHotbarRect() ?? default;
        List<Rect2>? topRects = DebugCombatUI.Instance?.GetHudTopExclusionRects();

        _placedRectsScratch.Clear();
        _activeRectsReadOnly.Clear();

        for (int i = 0; i < _visibleScratch.Count; i++)
        {
            WorldItem item = _visibleScratch[i].Item;
            Vector2 screenPos = _visibleScratch[i].ScreenPos;
            ItemData itemData = item.Item!;

            PillEntry entry = GetOrCreatePill(i);
            entry.BoundItem = item;

            string displayText = itemData.ItemName.ToUpperInvariant();
            Color rarityColor = itemData.Rarity.GetColor();
            bool textChanged = !string.Equals(entry.CachedText, displayText, StringComparison.Ordinal);
            if (textChanged)
            {
                entry.CachedText = displayText;
                entry.TextLabel.Text = displayText;
            }

            if (entry.RarityColor != rarityColor)
            {
                entry.RarityColor = rarityColor;
                entry.TextLabel.AddThemeColorOverride("font_color", rarityColor);
                ApplyPillVisualStyle(entry);
            }

            Vector2 minSize = entry.Panel.GetCombinedMinimumSize();
            float estWidth = MathF.Max(56.0f, displayText.Length * 7.2f + 18.0f);
            Vector2 pillSize = new(
                minSize.X >= 16.0f && !textChanged ? minSize.X : MathF.Max(minSize.X, estWidth),
                minSize.Y >= 12.0f ? minSize.Y : 24.0f);

            Rect2 resolvedRect = ResolvePillRect(
                screenPos,
                pillSize,
                vpSize,
                hotbarRect,
                topRects,
                _placedRectsScratch);

            _placedRectsScratch.Add(resolvedRect);
            _activeRectsReadOnly.Add(resolvedRect);

            entry.Panel.Size = pillSize;
            entry.Panel.Position = resolvedRect.Position;
            entry.Panel.Visible = true;
        }

        ActivePillCount = _visibleScratch.Count;
        for (int i = ActivePillCount; i < _pool.Count; i++)
        {
            PillEntry unused = _pool[i];
            unused.BoundItem = null;
            unused.IsHovered = false;
            unused.Panel.Visible = false;
        }
    }

    public static bool IsWithinFocusDistance(Vector3 itemWorldPos, Vector3? heroWorldPos, Vector3 cameraWorldPos)
    {
        if (heroWorldPos.HasValue)
        {
            return itemWorldPos.DistanceSquaredTo(heroWorldPos.Value) <= MaxFocusDistanceSq;
        }

        return itemWorldPos.DistanceSquaredTo(cameraWorldPos) <= MaxCameraFocusDistanceSq;
    }

    public static Rect2 ResolvePillRect(
        Vector2 screenPos,
        Vector2 pillSize,
        Vector2 viewportSize,
        Rect2 hotbarRect,
        IReadOnlyList<Rect2>? topRects,
        IReadOnlyList<Rect2> placedRects)
    {
        float maxX = MathF.Max(EdgePaddingPx, viewportSize.X - pillSize.X - EdgePaddingPx);
        float maxY = MathF.Max(EdgePaddingPx, viewportSize.Y - pillSize.Y - EdgePaddingPx);

        float baseX = Math.Clamp(screenPos.X - pillSize.X * 0.5f, EdgePaddingPx, maxX);
        float baseY = Math.Clamp(screenPos.Y - pillSize.Y - 18.0f, EdgePaddingPx, maxY);

        float maxAllowedY = maxY;
        if (hotbarRect.Size.X > 1.0f && hotbarRect.Size.Y > 1.0f &&
            baseX + pillSize.X > hotbarRect.Position.X - 4.0f &&
            baseX < hotbarRect.End.X + 4.0f)
        {
            maxAllowedY = MathF.Max(EdgePaddingPx, MathF.Min(maxAllowedY, hotbarRect.Position.Y - pillSize.Y - 6.0f));
            if (baseY > maxAllowedY)
            {
                baseY = maxAllowedY;
            }
        }

        baseY = MathF.Min(maxAllowedY, PushBelowTopHud(baseX, baseY, pillSize, topRects));

        // Pass 1: Stack upward
        float candUpY = baseY;
        bool upOk = true;
        for (int iter = 0; iter < 12; iter++)
        {
            Rect2 cand = new(baseX, candUpY, pillSize.X, pillSize.Y);
            if (!TryFindFirstOverlap(cand, placedRects, StackGapPx, out Rect2 hit))
            {
                break;
            }

            float nextY = hit.Position.Y - pillSize.Y - StackGapPx;
            if (nextY < EdgePaddingPx ||
                nextY < screenPos.Y - MaxStackShiftPx ||
                PushBelowTopHud(baseX, nextY, pillSize, topRects) > nextY + 0.1f)
            {
                upOk = false;
                break;
            }
            candUpY = nextY;
        }

        Rect2 upRect = new(baseX, candUpY, pillSize.X, pillSize.Y);
        if (upOk && !TryFindFirstOverlap(upRect, placedRects, StackGapPx, out _))
        {
            return upRect;
        }

        // Pass 2: Stack downward
        float candDownY = baseY;
        float maxDownY = MathF.Min(maxAllowedY, MathF.Max(baseY, screenPos.Y) + MaxStackShiftPx);
        bool downOk = true;
        for (int iter = 0; iter < 12; iter++)
        {
            Rect2 cand = new(baseX, candDownY, pillSize.X, pillSize.Y);
            if (!TryFindFirstOverlap(cand, placedRects, StackGapPx, out Rect2 hit))
            {
                break;
            }

            float nextY = PushBelowTopHud(baseX, hit.End.Y + StackGapPx, pillSize, topRects);
            if (nextY > maxDownY + 0.1f)
            {
                downOk = false;
                break;
            }
            candDownY = nextY;
        }

        Rect2 downRect = new(baseX, candDownY, pillSize.X, pillSize.Y);
        if (downOk && !TryFindFirstOverlap(downRect, placedRects, StackGapPx, out _))
        {
            return downRect;
        }

        // Pass 3: Horizontal nudge fallback
        float stepX = pillSize.X + 8.0f;
        for (int k = 1; k <= 8; k++)
        {
            for (int sign = 1; sign >= -1; sign -= 2)
            {
                float nudgeX = Math.Clamp(baseX + sign * k * stepX, EdgePaddingPx, maxX);
                float nudgeMaxY = maxY;
                if (hotbarRect.Size.X > 1.0f && hotbarRect.Size.Y > 1.0f &&
                    nudgeX + pillSize.X > hotbarRect.Position.X - 4.0f &&
                    nudgeX < hotbarRect.End.X + 4.0f)
                {
                    nudgeMaxY = MathF.Max(EdgePaddingPx, MathF.Min(nudgeMaxY, hotbarRect.Position.Y - pillSize.Y - 6.0f));
                }
                float nudgeY = Math.Clamp(PushBelowTopHud(nudgeX, baseY, pillSize, topRects), EdgePaddingPx, nudgeMaxY);
                Rect2 cand = new(nudgeX, nudgeY, pillSize.X, pillSize.Y);
                if (!TryFindFirstOverlap(cand, placedRects, StackGapPx, out _))
                {
                    return cand;
                }
            }
        }

        return new Rect2(baseX, Math.Clamp(baseY, EdgePaddingPx, maxAllowedY), pillSize.X, pillSize.Y);
    }

    private static float PushBelowTopHud(float x, float y, Vector2 size, IReadOnlyList<Rect2>? topRects)
    {
        if (topRects == null || topRects.Count == 0)
        {
            return y;
        }

        for (int pass = 0; pass < topRects.Count; pass++)
        {
            bool pushed = false;
            for (int i = 0; i < topRects.Count; i++)
            {
                Rect2 r = topRects[i];
                if (r.Size.X <= 1.0f || r.Size.Y <= 1.0f)
                {
                    continue;
                }
                if (x + size.X > r.Position.X - 4.0f &&
                    x < r.End.X + 4.0f &&
                    y + size.Y > r.Position.Y - 4.0f &&
                    y < r.End.Y + 4.0f)
                {
                    float below = r.End.Y + 6.0f;
                    if (below > y)
                    {
                        y = below;
                        pushed = true;
                    }
                }
            }
            if (!pushed)
            {
                break;
            }
        }
        return y;
    }

    private static bool TryFindFirstOverlap(Rect2 cand, IReadOnlyList<Rect2> placedRects, float gap, out Rect2 overlapping)
    {
        for (int i = 0; i < placedRects.Count; i++)
        {
            Rect2 p = placedRects[i];
            if (cand.Position.X < p.End.X + gap &&
                cand.End.X + gap > p.Position.X &&
                cand.Position.Y < p.End.Y + gap &&
                cand.End.Y + gap > p.Position.Y)
            {
                overlapping = p;
                return true;
            }
        }
        overlapping = default;
        return false;
    }

    private PillEntry GetOrCreatePill(int index)
    {
        if (index < _pool.Count)
        {
            return _pool[index];
        }

        var style = new StyleBoxFlat
        {
            BgColor = DefaultBgColor,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.85f, 0.85f, 0.85f, 0.82f),
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomRight = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginLeft = 8.0f,
            ContentMarginTop = 3.0f,
            ContentMarginRight = 8.0f,
            ContentMarginBottom = 3.0f
        };

        var panel = new PanelContainer
        {
            Name = $"GroundItemPill_{index}",
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        panel.AddThemeStyleboxOverride("panel", style);

        var label = new Label
        {
            Name = "ItemNameLabel",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (_boldFont != null)
        {
            label.AddThemeFontOverride("font", _boldFont);
        }
        label.AddThemeFontSizeOverride("font_size", 12);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 2);
        panel.AddChild(label);

        var entry = new PillEntry
        {
            Panel = panel,
            TextLabel = label,
            Style = style,
            RarityColor = Colors.White
        };

        panel.MouseEntered += () =>
        {
            entry.IsHovered = true;
            ApplyPillVisualStyle(entry);
        };
        panel.MouseExited += () =>
        {
            entry.IsHovered = false;
            ApplyPillVisualStyle(entry);
        };
        panel.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                if (entry.BoundItem != null && IsInstanceValid(entry.BoundItem) && entry.BoundItem.Item != null)
                {
                    var hero = GetTree()?.GetFirstNodeInGroup("Hero") as HeroController;
                    if (hero != null && IsInstanceValid(hero) && !hero.IsDead)
                    {
                        hero.TargetItem(entry.BoundItem);
                        panel.AcceptEvent();
                    }
                }
            }
        };

        AddChild(panel);
        _pool.Add(entry);
        return entry;
    }

    private static void ApplyPillVisualStyle(PillEntry entry)
    {
        Color r = entry.RarityColor;
        entry.Style.BgColor = entry.IsHovered ? HoverBgColor : DefaultBgColor;
        entry.Style.BorderColor = new Color(r.R, r.G, r.B, entry.IsHovered ? 1.0f : 0.82f);
    }
}
