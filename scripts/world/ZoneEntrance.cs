using Godot;
using Gravebound.Actors;
using Gravebound.Core;

namespace Gravebound.World;

[GlobalClass]
public partial class ZoneEntrance : Area3D
{
    [Export(PropertyHint.File, "*.tscn")] public string TargetScenePath { get; set; } = "";
    [Export] public string TargetSpawnMarker { get; set; } = "";
    [Export] public string EntranceTitle { get; set; } = "Dungeon Entrance";
    [Export] public float GraceSeconds { get; set; } = 0.6f;

    private Label3D? _label;
    private float _graceTimer;
    private float _elapsedSinceReady;
    private int _physicsTicksSinceReady;
    private bool _suppressInitialOverlap;
    private bool _transitioning;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2;
        Monitoring = true;
        Monitorable = false;

        _graceTimer = Mathf.Max(0.0f, GraceSeconds);

        _label = GetNodeOrNull<Label3D>("Label3D");
        if (_label != null && !string.IsNullOrWhiteSpace(EntranceTitle))
        {
            _label.Text = EntranceTitle;
        }

        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
        BodyExited -= OnBodyExited;
    }

    public override void _PhysicsProcess(double delta)
    {
        _elapsedSinceReady += (float)delta;
        _physicsTicksSinceReady++;
        if (_graceTimer > 0.0f)
        {
            _graceTimer -= (float)delta;
            if (_graceTimer <= 0.0f)
            {
                _graceTimer = 0.0f;
                TryTriggerFromOverlappingBodies();
            }
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_graceTimer > 0.0f)
        {
            if ((_elapsedSinceReady <= 0.05f || _physicsTicksSinceReady <= 2) && body is HeroController)
            {
                _suppressInitialOverlap = true;
            }
            return;
        }

        if (_transitioning || string.IsNullOrWhiteSpace(TargetScenePath))
        {
            return;
        }

        if (body is not HeroController hero || hero.IsDead)
        {
            return;
        }

        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        TriggerTransition(hero);
    }

    private void OnBodyExited(Node3D body)
    {
        if (body is HeroController)
        {
            _suppressInitialOverlap = false;
        }
    }

    private void TryTriggerFromOverlappingBodies()
    {
        if (_transitioning || _suppressInitialOverlap || string.IsNullOrWhiteSpace(TargetScenePath))
        {
            return;
        }

        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        foreach (Node3D body in GetOverlappingBodies())
        {
            if (body is HeroController hero && !hero.IsDead)
            {
                TriggerTransition(hero);
                return;
            }
        }
    }

    public void TriggerTransition(HeroController? hero = null)
    {
        if (_transitioning || string.IsNullOrWhiteSpace(TargetScenePath))
        {
            return;
        }

        _transitioning = true;
        AudioManager.Instance?.PlaySfx("sfx_obelisk");

        if (GameManager.Instance != null)
        {
            GameManager.Instance.TransitionToZone(TargetScenePath, TargetSpawnMarker, hero);
        }
        else
        {
            var packed = GameManager.GetOrLoadPinnedScene(TargetScenePath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, TargetScenePath);
            }
        }
    }
}
