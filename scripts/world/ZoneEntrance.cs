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
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_graceTimer > 0.0f)
        {
            _graceTimer -= (float)delta;
        }
    }

    private void OnBodyEntered(Node3D body)
    {
        if (_transitioning || _graceTimer > 0.0f || string.IsNullOrWhiteSpace(TargetScenePath))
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
