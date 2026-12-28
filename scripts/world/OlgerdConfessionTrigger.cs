using Godot;
using Gravebound.Actors;
using Gravebound.Core;
using Gravebound.UI;

namespace Gravebound.World;

[GlobalClass]
public partial class OlgerdConfessionTrigger : Area3D
{
    [Export] public string TriggerId { get; set; } = "olgerd_confession";

    public bool HasTriggered => GameManager.Instance?.CollectedWorldPickups.Contains($"trigger:{TriggerId}") == true;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2;
        BodyEntered += OnBodyEntered;
    }

    public override void _ExitTree()
    {
        BodyEntered -= OnBodyEntered;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (GameManager.Instance?.IsSpectatorMode != true && body is HeroController && !HasTriggered)
        {
            TriggerConfession();
        }
    }

    public void TriggerConfession()
    {
        if (HasTriggered)
        {
            return;
        }

        GameManager.Instance?.CollectedWorldPickups.Add($"trigger:{TriggerId}");
        AudioManager.Instance?.PlaySfx("sfx_obelisk", -16.0f);
        AudioManager.Instance?.PlayVo("vo_olgerd_confession");

        DebugCombatUI.ShowGlobalBanner(
            "ELDER OLGERD — CONFESSION",
            "\"Forgive me, brother... I was Mor-Gul's first apprentice and helped unseal the Gate.\nThe Order is my penance. End this madness!\"",
            6.5f);
    }
}
