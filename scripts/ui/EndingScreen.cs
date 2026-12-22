using Godot;
using Gravebound.Core;

namespace Gravebound.UI;

public partial class EndingScreen : Control
{
    private const string HubScenePath = "res://scenes/world/ValgardOverworld.tscn";
    private const string MainMenuPath = "res://scenes/ui/MainMenu.tscn";

    private sealed record FinaleBeat(string Title, string Body, Color AccentColor);

    private static readonly FinaleBeat[] Beats =
    {
        new(
            "I. ЧАШУ ЕФІРНОГО ВОГНЮ ВІДНОВЛЕНО",
            "Мор-Гул упав у попелі Обсидіанового Некрополя. Уламки Чаші злилися воєдино, і чисте полум'я Ефірного Вогню знову розігнало морок Великого Затемнення над Валґардом.",
            new Color(1.0f, 0.72f, 0.28f)),
        new(
            "II. ОРДЕН МОГИЛОНАРОДЖЕНИХ ВІЛЬНИЙ",
            "Клятву предків виконано. Душі лицарів Ордену, що віками тримали варту біля рунічних обелісків, знаходять спокій, а Мертвий Попіл більше не підіймає мерців.",
            new Color(0.45f, 0.88f, 1.0f)),
        new(
            "III. ОСТАННІ СЛОВА СТАРІЙШИНИ ОЛЬГЕРДА",
            "«Ти спокутував мій давній гріх і врятував Валґард, брате по попелу. Повертайся до Оукхейвена з перемогою — відтепер цей світ знову належить живим.»",
            new Color(0.92f, 0.86f, 0.56f))
    };

    private Label _beatTitleLabel = null!;
    private Label _beatBodyLabel = null!;
    private Label _beatCounterLabel = null!;
    private Label _statsSummaryLabel = null!;
    private PanelContainer _statsCard = null!;
    private Button _nextBeatBtn = null!;
    private Button _continueBtn = null!;
    private Button _mainMenuBtn = null!;

    private int _currentBeat;

    public int CurrentBeatIndex => _currentBeat;
    public int TotalBeats => Beats.Length;

    public override void _Ready()
    {
        GetTree().Paused = false;

        _beatTitleLabel = GetNode<Label>("%BeatTitleLabel");
        _beatBodyLabel = GetNode<Label>("%BeatBodyLabel");
        _beatCounterLabel = GetNode<Label>("%BeatCounterLabel");
        _statsSummaryLabel = GetNode<Label>("%StatsSummaryLabel");
        _statsCard = GetNode<PanelContainer>("%StatsCard");
        _nextBeatBtn = GetNode<Button>("%NextBeatButton");
        _continueBtn = GetNode<Button>("%ContinueButton");
        _mainMenuBtn = GetNode<Button>("%MainMenuButton");

        _nextBeatBtn.Pressed += AdvanceBeat;
        _continueBtn.Pressed += ContinueExploring;
        _mainMenuBtn.Pressed += ReturnToMainMenu;

        PopulateStatsSummary();
        ShowBeat(0);

        AudioManager.Instance?.PlaySfx("sfx_obelisk");
        AudioManager.Instance?.PlayMusic("mus_hub", 1.2f);
    }

    public override void _ExitTree()
    {
        if (_nextBeatBtn != null) _nextBeatBtn.Pressed -= AdvanceBeat;
        if (_continueBtn != null) _continueBtn.Pressed -= ContinueExploring;
        if (_mainMenuBtn != null) _mainMenuBtn.Pressed -= ReturnToMainMenu;
    }

    public void AdvanceBeat()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        if (_currentBeat < Beats.Length - 1)
        {
            ShowBeat(_currentBeat + 1);
        }
    }

    private void ShowBeat(int index)
    {
        _currentBeat = Mathf.Clamp(index, 0, Beats.Length - 1);
        var beat = Beats[_currentBeat];
        _beatTitleLabel.Text = beat.Title;
        _beatTitleLabel.AddThemeColorOverride("font_color", beat.AccentColor);
        _beatBodyLabel.Text = beat.Body;
        _beatCounterLabel.Text = $"Хроніка {_currentBeat + 1} / {Beats.Length}";

        bool isFinalBeat = _currentBeat >= Beats.Length - 1;
        _nextBeatBtn.Visible = !isFinalBeat;
        _statsCard.Visible = isFinalBeat;
    }

    private void PopulateStatsSummary()
    {
        var gm = GameManager.Instance;
        if (gm == null)
        {
            _statsSummaryLabel.Text = "Кампанію Пакету A завершено.";
            return;
        }

        int bossCount = 0;
        if (gm.IsBossDefeated("horn")) bossCount++;
        if (gm.IsBossDefeated("mor_gul")) bossCount++;

        int activeShards = WorldMapHotspotEvaluator.GetActiveShardCount(p => ResourceLoader.Exists(p));
        int activeObelisks = WorldMapHotspotEvaluator.GetActiveObeliskCount(p => ResourceLoader.Exists(p));
        _statsSummaryLabel.Text =
            $"Рівень героя: {gm.Level}   •   Золото: {gm.Gold}   •   Уламки Чаші: {gm.OwnedChaliceShards}/{activeShards}\n" +
            $"Подолані боси: {bossCount}/2   •   Обеліски: {gm.ActivatedObelisks.Count}/{activeObelisks}   •   Фрагменти лору: {gm.CollectedLore.Count}/4";
    }

    public void ContinueExploring()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        var gm = GameManager.Instance;
        if (gm != null && ResourceLoader.Exists(HubScenePath))
        {
            string spawn = gm.ActivatedObelisks.Contains("obelisk_oakhaven")
                ? "obelisk_oakhaven"
                : "SpawnFromAshgraves";
            gm.TransitionToZone(HubScenePath, spawn);
        }
        else if (ResourceLoader.Exists(HubScenePath))
        {
            var packed = GameManager.GetOrLoadPinnedScene(HubScenePath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, HubScenePath);
            }
        }
    }

    public void ReturnToMainMenu()
    {
        AudioManager.Instance?.PlaySfx("sfx_ui_click");
        var gm = GameManager.Instance;
        if (gm != null && ResourceLoader.Exists(MainMenuPath))
        {
            gm.ChangeSceneDeferred(MainMenuPath);
        }
        else if (ResourceLoader.Exists(MainMenuPath))
        {
            var packed = GameManager.GetOrLoadPinnedScene(MainMenuPath);
            if (packed != null)
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToPacked, packed);
            }
            else
            {
                GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MainMenuPath);
            }
        }
    }
}
