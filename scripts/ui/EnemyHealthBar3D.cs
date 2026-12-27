using System.Collections.Generic;
using Godot;
using Gravebound.Actors;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class EnemyHealthBar3D : Node3D
{
    private const float BasePixelSize = 0.00052f;
    private const float ReferenceHalfFovTan = 0.4877326f; // tan(26 deg) for 52 deg FOV
    private const float MaxHeroDistanceSq = 20.0f * 20.0f;
    private const float MaxCameraDistanceSq = 24.0f * 24.0f;
    private const double CombatLingerSeconds = 2.5;
    private const double HoverMinLingerSeconds = 0.25;
    private const double FadeDurationSeconds = 0.4;

    private static readonly List<EnemyHealthBar3D> ActiveBars = new();
    private static readonly List<(EnemyHealthBar3D Bar, Vector2 ScreenPos)> LayoutScratch = new();
    private static readonly List<Vector2> PlacedScratch = new();
    private static ulong _lastLayoutFrame = ulong.MaxValue;

    [Export] public string EnemyName { get; set; } = "Training Dummy";
    [Export] public NodePath? HealthComponentPath { get; set; }

    private SubViewport _subViewport = null!;
    private Sprite3D _sprite3D = null!;
    private ProgressBar _progressBar = null!;
    private Label _nameLabel = null!;
    private Label _hpLabel = null!;

    private Node3D? _parentBody;
    private EnemyAI? _enemyAI;
    private BossController? _bossCtrl;
    private DummyEnemy? _dummy;
    private HealthComponent? _health;
    private HeroController? _hero;
    private EquipmentComponent? _equipment;
    private ViewportTexture? _viewportTexture;
    private float _lastMaxHealth = -1.0f;
    private float _lastCurrentHealth = -1.0f;
    private string _lastHpText = string.Empty;
    private bool _lastVisible;
    private double _lingerTimer;
    private Vector2 _currentOffsetPx;
    private bool _wasRenderedLastFrame;

    public override void _Ready()
    {
        _subViewport = GetNode<SubViewport>("SubViewport");
        _sprite3D = GetNode<Sprite3D>("Sprite3D");
        _progressBar = GetNode<ProgressBar>("SubViewport/Control/VBox/ProgressBar");
        _nameLabel = GetNode<Label>("SubViewport/Control/VBox/NameLabel");
        _hpLabel = GetNode<Label>("SubViewport/Control/VBox/ProgressBar/HPLabel");

        _parentBody = GetParent() as Node3D;
        _enemyAI = _parentBody?.GetNodeOrNull<EnemyAI>("EnemyAI");
        _bossCtrl = _parentBody?.GetNodeOrNull<BossController>("BossController");
        _dummy = _parentBody as DummyEnemy;

        _subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        if (_sprite3D.Texture is ViewportTexture existingVt)
        {
            _viewportTexture = existingVt;
        }
        else if (_sprite3D.Texture == null)
        {
            _viewportTexture = _subViewport.GetTexture();
            _sprite3D.Texture = _viewportTexture;
        }
        _nameLabel.Text = EnemyName;
        _hpLabel.Visible = false;
        _sprite3D.PixelSize = BasePixelSize;

        FindHealthComponent();
        ConnectHero();
        if (!ActiveBars.Contains(this))
        {
            ActiveBars.Add(this);
        }

        Visible = false;
        _sprite3D.Visible = false;
        _lastVisible = false;
        UpdateDisplay();
    }

    public void SetEnemyName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return;
        }
        EnemyName = name;
        if (_nameLabel != null && IsInstanceValid(_nameLabel))
        {
            _nameLabel.Text = name;
        }
        if (_subViewport != null && IsInstanceValid(_subViewport))
        {
            _subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
    }

    public override void _ExitTree()
    {
        ActiveBars.Remove(this);
        if (_health != null && IsInstanceValid(_health))
        {
            _health.HealthChanged -= OnHealthChanged;
            _health.Died -= OnDied;
        }
        if (_equipment != null && IsInstanceValid(_equipment))
        {
            _equipment.EquipmentUpdated -= OnHeroStatsChanged;
        }
        if (_sprite3D != null && IsInstanceValid(_sprite3D))
        {
            _sprite3D.Texture = null;
        }
        _viewportTexture = null;
        _health = null;
        _equipment = null;
        _hero = null;
        _parentBody = null;
        _enemyAI = null;
        _bossCtrl = null;
        _dummy = null;
    }

    private void FindHealthComponent()
    {
        if (HealthComponentPath != null && !HealthComponentPath.IsEmpty)
        {
            _health = GetNodeOrNull<HealthComponent>(HealthComponentPath);
        }

        if (_health == null)
        {
            _health = GetParent()?.GetNodeOrNull<HealthComponent>("HealthComponent");
        }

        if (_health != null)
        {
            _health.HealthChanged += OnHealthChanged;
            _health.Died += OnDied;
        }
    }

    private void ConnectHero()
    {
        if (_equipment != null && IsInstanceValid(_equipment))
        {
            _equipment.EquipmentUpdated -= OnHeroStatsChanged;
            _equipment = null;
        }

        _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
        if (_hero != null)
        {
            _equipment = _hero.GetNodeOrNull<EquipmentComponent>("EquipmentComponent");
            if (_equipment != null)
            {
                _equipment.EquipmentUpdated += OnHeroStatsChanged;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_hero == null || !IsInstanceValid(_hero))
        {
            ConnectHero();
            if (_hero != null)
            {
                UpdateDisplay();
            }
        }

        if (_sprite3D == null || _health == null || _health.IsDead || (_parentBody != null && !_parentBody.Visible))
        {
            _lingerTimer = 0.0;
            HideBar();
            return;
        }

        Camera3D? cam = GetViewport()?.GetCamera3D();
        bool hasHero = _hero != null && IsInstanceValid(_hero);
        bool hasCam = cam != null && IsInstanceValid(cam);
        bool withinRange = (hasHero && GlobalPosition.DistanceSquaredTo(_hero!.GlobalPosition) <= MaxHeroDistanceSq)
                        || (hasCam && GlobalPosition.DistanceSquaredTo(cam!.GlobalPosition) <= MaxCameraDistanceSq);

        if (withinRange)
        {
            bool isTargeted = hasHero && _hero!.CurrentAttackTarget == _parentBody;
            bool isHovered = hasHero && _hero!.HoveredEnemy == _parentBody;
            bool isDamaged = _health.CurrentHealth < _health.MaxHealth - 0.01f;
            bool inCombat = (_enemyAI != null && (_enemyAI.CurrentState == EnemyAI.State.Chase
                                               || _enemyAI.CurrentState == EnemyAI.State.Attack
                                               || _enemyAI.IsStunned
                                               || _enemyAI.IsStaggered))
                         || (_bossCtrl != null && _bossCtrl.IsEngaged)
                         || (_dummy != null && (_dummy.IsBurning || _dummy.IsStunned));

            if (isTargeted || isDamaged || inCombat)
            {
                _lingerTimer = CombatLingerSeconds;
            }
            else if (isHovered)
            {
                _lingerTimer = System.Math.Max(_lingerTimer, HoverMinLingerSeconds);
            }
            else
            {
                _lingerTimer = System.Math.Max(0.0, _lingerTimer - delta);
            }
        }
        else
        {
            _lingerTimer = System.Math.Max(0.0, _lingerTimer - delta);
        }

        if (_lingerTimer <= 0.0 || !withinRange)
        {
            HideBar();
            return;
        }

        Visible = true;
        UpdateDisplay();

        float alpha = Mathf.Clamp((float)(_lingerTimer / FadeDurationSeconds), 0.0f, 1.0f);
        _sprite3D.Modulate = new Color(1.0f, 1.0f, 1.0f, alpha);

        ulong frame = Engine.GetProcessFrames();
        if (_lastLayoutFrame != frame)
        {
            _lastLayoutFrame = frame;
            LayoutActiveBars(cam, (float)delta);
        }
    }

    private void HideBar()
    {
        if (Visible)
        {
            Visible = false;
        }
        if (_sprite3D != null)
        {
            _sprite3D.Visible = false;
            _sprite3D.Offset = Vector2.Zero;
        }
        _currentOffsetPx = Vector2.Zero;
        _wasRenderedLastFrame = false;
        _lastVisible = false;
    }

    private static void LayoutActiveBars(Camera3D? cam, float dt)
    {
        if (cam == null || !IsInstanceValid(cam))
        {
            return;
        }

        Viewport? viewport = cam.GetViewport();
        if (viewport == null)
        {
            return;
        }

        Vector2 vp = viewport.GetVisibleRect().Size;
        if (vp.X <= 1.0f || vp.Y <= 1.0f)
        {
            return;
        }

        float halfFovTan = Mathf.Tan(Mathf.DegToRad(cam.Fov * 0.5f));
        if (halfFovTan <= 0.001f)
        {
            return;
        }
        float fovPixelSize = BasePixelSize * (halfFovTan / ReferenceHalfFovTan);
        float screenPxPerSpritePx = Mathf.Max(0.001f, fovPixelSize * vp.Y / (2.0f * halfFovTan));

        LayoutScratch.Clear();
        for (int i = ActiveBars.Count - 1; i >= 0; i--)
        {
            EnemyHealthBar3D bar = ActiveBars[i];
            if (!IsInstanceValid(bar) || !bar.IsInsideTree())
            {
                ActiveBars.RemoveAt(i);
                continue;
            }
            if (!bar.Visible || bar._sprite3D == null || bar._health == null || bar._health.IsDead)
            {
                continue;
            }

            Vector3 worldPos = bar.GlobalPosition;
            if (cam.IsPositionBehind(worldPos))
            {
                bar._sprite3D.Visible = false;
                bar._wasRenderedLastFrame = false;
                continue;
            }

            Vector2 screenPos = cam.UnprojectPosition(worldPos);
            if (screenPos.X < -40.0f || screenPos.X > vp.X + 40.0f || screenPos.Y < -40.0f || screenPos.Y > vp.Y + 40.0f)
            {
                bar._sprite3D.Visible = false;
                bar._wasRenderedLastFrame = false;
                continue;
            }

            bar._sprite3D.PixelSize = fovPixelSize;
            bar._sprite3D.Visible = true;
            LayoutScratch.Add((bar, screenPos));
        }

        if (LayoutScratch.Count == 0)
        {
            return;
        }

        LayoutScratch.Sort((a, b) =>
        {
            int cmp = b.ScreenPos.Y.CompareTo(a.ScreenPos.Y);
            return cmp != 0 ? cmp : a.Bar.GetInstanceId().CompareTo(b.Bar.GetInstanceId());
        });

        Rect2 hotbarRect = DebugCombatUI.Instance?.GetBottomHotbarRect() ?? default;
        List<Rect2>? topRects = DebugCombatUI.Instance?.GetHudTopExclusionRects();
        PlacedScratch.Clear();

        for (int i = 0; i < LayoutScratch.Count; i++)
        {
            EnemyHealthBar3D bar = LayoutScratch[i].Bar;
            Vector2 basePos = LayoutScratch[i].ScreenPos;

            float targetX = Mathf.Clamp(basePos.X, 64.0f, vp.X - 64.0f);
            float maxAllowedY = vp.Y - 20.0f;
            if (hotbarRect.Size.X > 1.0f &&
                targetX + 56.0f > hotbarRect.Position.X &&
                targetX - 56.0f < hotbarRect.End.X)
            {
                maxAllowedY = Mathf.Min(maxAllowedY, hotbarRect.Position.Y - 14.0f);
            }
            maxAllowedY = Mathf.Max(20.0f, maxAllowedY);

            float targetY = Mathf.Clamp(basePos.Y, 20.0f, maxAllowedY);
            targetY = Mathf.Min(maxAllowedY, PushBelowTopHud(targetX, targetY, topRects));

            float candidateUp = targetY;
            bool upBlocked = false;
            bool moved = true;
            int guard = 0;
            while (moved && guard++ < 8)
            {
                moved = false;
                for (int j = 0; j < PlacedScratch.Count; j++)
                {
                    if (Mathf.Abs(targetX - PlacedScratch[j].X) < 108.0f &&
                        Mathf.Abs(candidateUp - PlacedScratch[j].Y) < 25.0f)
                    {
                        float nextY = PlacedScratch[j].Y - 25.0f;
                        if (nextY < 20.0f ||
                            nextY < basePos.Y - 120.0f - 0.1f ||
                            PushBelowTopHud(targetX, nextY, topRects) > nextY + 0.1f)
                        {
                            upBlocked = true;
                            moved = false;
                            break;
                        }
                        if (nextY < candidateUp - 0.1f)
                        {
                            candidateUp = nextY;
                            moved = true;
                        }
                    }
                }
            }

            if (!upBlocked)
            {
                targetY = candidateUp;
            }
            else
            {
                float candidateDown = targetY;
                float maxDownY = Mathf.Max(basePos.Y, targetY) + 120.0f;
                bool downBlocked = false;
                moved = true;
                guard = 0;
                while (moved && guard++ < 8)
                {
                    moved = false;
                    for (int j = 0; j < PlacedScratch.Count; j++)
                    {
                        if (Mathf.Abs(targetX - PlacedScratch[j].X) < 108.0f &&
                            Mathf.Abs(candidateDown - PlacedScratch[j].Y) < 25.0f)
                        {
                            float nextY = PushBelowTopHud(targetX, PlacedScratch[j].Y + 25.0f, topRects);
                            if (nextY > maxAllowedY + 0.1f || nextY > maxDownY + 0.1f)
                            {
                                downBlocked = true;
                                moved = false;
                                break;
                            }
                            if (nextY > candidateDown + 0.1f)
                            {
                                candidateDown = nextY;
                                moved = true;
                            }
                        }
                    }
                }

                if (!downBlocked)
                {
                    targetY = candidateDown;
                }
            }

            targetY = Mathf.Clamp(targetY, 20.0f, maxAllowedY);
            PlacedScratch.Add(new Vector2(targetX, targetY));

            Vector2 desiredOffsetPx = new Vector2(targetX - basePos.X, basePos.Y - targetY);
            if (!bar._wasRenderedLastFrame)
            {
                bar._currentOffsetPx = desiredOffsetPx;
                bar._wasRenderedLastFrame = true;
            }
            else
            {
                bar._currentOffsetPx = bar._currentOffsetPx.Lerp(desiredOffsetPx, Mathf.Clamp(dt * 16.0f, 0.0f, 1.0f));
            }

            bar._sprite3D.Offset = bar._currentOffsetPx / screenPxPerSpritePx;
        }
    }

    private static float PushBelowTopHud(float targetX, float targetY, List<Rect2>? topRects)
    {
        if (topRects == null || topRects.Count == 0)
        {
            return targetY;
        }

        for (int pass = 0; pass < topRects.Count; pass++)
        {
            bool pushed = false;
            for (int r = 0; r < topRects.Count; r++)
            {
                Rect2 rect = topRects[r];
                if (rect.Size.X <= 1.0f || rect.Size.Y <= 1.0f)
                {
                    continue;
                }
                if (targetX + 56.0f > rect.Position.X - 4.0f &&
                    targetX - 56.0f < rect.End.X + 4.0f &&
                    targetY + 12.0f > rect.Position.Y - 4.0f &&
                    targetY - 12.0f < rect.End.Y + 4.0f)
                {
                    float belowY = rect.End.Y + 16.0f;
                    if (belowY > targetY)
                    {
                        targetY = belowY;
                        pushed = true;
                    }
                }
            }
            if (!pushed)
            {
                break;
            }
        }

        return targetY;
    }

    private void OnHeroStatsChanged()
    {
        UpdateDisplay();
    }

    private void OnHealthChanged(float current, float max)
    {
        if (_health != null && !_health.IsDead && current < max - 0.01f)
        {
            _lingerTimer = CombatLingerSeconds;
        }
        UpdateDisplay();
    }

    private void OnDied()
    {
        _lingerTimer = 0.0;
        HideBar();
    }

    public void UpdateDisplay()
    {
        if (_health == null || _progressBar == null || _hpLabel == null)
        {
            return;
        }

        if (_health.IsDead)
        {
            HideBar();
            return;
        }

        float cur = _health.CurrentHealth;
        float max = _health.MaxHealth;

        float heroDamage = 25.0f;
        if (_hero != null)
        {
            heroDamage = Mathf.Max(1.0f, _hero.AttackDamage);
        }

        int hitsLeft = Mathf.CeilToInt(cur / heroDamage);
        string hitWord = hitsLeft == 1 ? "hit" : "hits";
        string newHpText = $"{Mathf.CeilToInt(cur)} / {Mathf.CeilToInt(max)} HP  ({hitsLeft} {hitWord})";

        bool changed = !_lastVisible
                    || !Mathf.IsEqualApprox(max, _lastMaxHealth)
                    || !Mathf.IsEqualApprox(cur, _lastCurrentHealth)
                    || !string.Equals(newHpText, _lastHpText, System.StringComparison.Ordinal);

        if (!changed)
        {
            return;
        }

        _lastVisible = Visible;
        _lastMaxHealth = max;
        _lastCurrentHealth = cur;
        _lastHpText = newHpText;

        _progressBar.MaxValue = max;
        _progressBar.Value = cur;
        _hpLabel.Text = newHpText;

        if (_subViewport != null)
        {
            _subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
    }
}
