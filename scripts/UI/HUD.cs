using Godot;
using System.Linq;

public partial class HUD : CanvasLayer
{
    [Signal]
    public delegate void RestartRequestedEventHandler();

    private Label _healthLabel;
    private Label _waveLabel;
    private Label _killsLabel;
    
    private Label _resultsLabel;
    private Control _gameOverPanel;
    private Button _btnRestart;
    private Button _btnMenu;

    public override void _Ready()
    {
        _healthLabel = GetNode<Label>("HealthLabel");
        _waveLabel = GetNode<Label>("WaveLabel");
        _killsLabel = GetNode<Label>("KillsLabel");
        
        _gameOverPanel = GetNode<Control>("GameOverPanel");
        _resultsLabel = GetNode<Label>("GameOverPanel/CenterContainer/VBoxContainer/Label");
        _btnRestart = GetNode<Button>("GameOverPanel/CenterContainer/VBoxContainer/BtnRestart");
        _btnMenu = GetNode<Button>("GameOverPanel/CenterContainer/VBoxContainer/BtnMenu");

        _btnRestart.Pressed += OnRestartPressed;
        _btnMenu.Pressed += OnMenuPressed;

        // WaveSystem connection is handled by SessionSystem via dependency injection
    }

    public void SetMode(string modeId)
    {
        _waveLabel.Text = modeId == GameMode.Zombies ? "Wave: 1" : "";
    }

    public void RegisterPlayer(Player player)
    {
        player.HealthChanged += health => _healthLabel.Text = $"Health: {health}";
        player.ScoreChanged += () => _killsLabel.Text = $"Kills: {player.Kills}  Deaths: {player.Deaths}";
        _healthLabel.Text = $"Health: {player.Health}";
        _killsLabel.Text = $"Kills: {player.Kills}  Deaths: {player.Deaths}";
    }

    public void SetGameOver(bool visible, SessionSystem session)
    {
        _gameOverPanel.Visible = visible;
        if (visible) _resultsLabel.Text = "GAME OVER\n" + string.Join("\n", session.Ranking.Select((p, i) =>
            $"{i + 1}. {(p.PeerId == Multiplayer.GetUniqueId() ? "Tú" : $"Jugador {p.PeerId % 1000}")}   {p.Kills} / {p.Deaths}"));
    }

    public void OnWaveChanged(int wave) => _waveLabel.Text = $"Wave: {wave}";

    public void OnSecondsChanged(int seconds)
    {
        if (seconds >= 0) _waveLabel.Text = $"{seconds / 60}:{seconds % 60:00}";
    }

    private void OnRestartPressed() => EmitSignal(SignalName.RestartRequested);

    private void OnMenuPressed() => GetNode<NetworkSystem>("/root/NetworkSystem").Leave();
}
