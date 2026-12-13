using Godot;
using Gravebound.Actors;
using Gravebound.Combat;
using Gravebound.Items;

namespace Gravebound.UI;

public partial class EnemyHealthBar3D : Node3D
{
    [Export] public string EnemyName { get; set; } = "Training Dummy";
    [Export] public NodePath? HealthComponentPath { get; set; }

    private SubViewport _subViewport = null!;
    private Sprite3D _sprite3D = null!;
    private ProgressBar _progressBar = null!;
    private Label _nameLabel = null!;
    private Label _hpLabel = null!;

    private HealthComponent? _health;
    private HeroController? _hero;
    private EquipmentComponent? _equipment;
    private ViewportTexture? _viewportTexture;
    private float _lastMaxHealth = -1.0f;
    private float _lastCurrentHealth = -1.0f;
    private string _lastHpText = string.Empty;
    private bool _lastVisible;

    public override void _Ready()
    {
        _subViewport = GetNode<SubViewport>("SubViewport");
        _sprite3D = GetNode<Sprite3D>("Sprite3D");
        _progressBar = GetNode<ProgressBar>("SubViewport/Control/VBox/ProgressBar");
        _nameLabel = GetNode<Label>("SubViewport/Control/VBox/NameLabel");
        _hpLabel = GetNode<Label>("SubViewport/Control/VBox/ProgressBar/HPLabel");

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

        FindHealthComponent();
        ConnectHero();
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
        if (_viewportTexture != null)
        {
            _viewportTexture.Dispose();
            _viewportTexture = null;
        }
        _health = null;
        _equipment = null;
        _hero = null;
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

    private const float MaxBarDistanceSq = 22.0f * 22.0f;
    private double _distanceCheckTimer;

    public override void _Process(double delta)
    {
        if (_hero == null)
        {
            _hero = GetTree().GetFirstNodeInGroup("Hero") as HeroController;
            if (_hero != null)
            {
                ConnectHero();
                UpdateDisplay();
            }
        }

        _distanceCheckTimer -= delta;
        if (_distanceCheckTimer > 0.0 || _sprite3D == null)
        {
            return;
        }
        _distanceCheckTimer = 0.12;

        var cam = GetViewport()?.GetCamera3D();
        if (cam != null && IsInstanceValid(cam))
        {
            _sprite3D.Visible = GlobalPosition.DistanceSquaredTo(cam.GlobalPosition) <= MaxBarDistanceSq;
        }
        else if (_hero != null && IsInstanceValid(_hero))
        {
            _sprite3D.Visible = GlobalPosition.DistanceSquaredTo(_hero.GlobalPosition) <= MaxBarDistanceSq;
        }
    }

    private void OnHeroStatsChanged()
    {
        UpdateDisplay();
    }

    private void OnHealthChanged(float current, float max)
    {
        UpdateDisplay();
    }

    private void OnDied()
    {
        Visible = false;
        _lastVisible = false;
    }

    public void UpdateDisplay()
    {
        if (_health == null || _progressBar == null || _hpLabel == null)
        {
            return;
        }

        bool shouldBeVisible = !_health.IsDead;
        Visible = shouldBeVisible;
        if (!shouldBeVisible)
        {
            _lastVisible = false;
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

        _lastVisible = true;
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
