using Godot;
using System.Linq;

public partial class HUD : CanvasLayer
{
    [Signal]
    public delegate void RestartRequestedEventHandler();

    private Label _healthLabel;
    private Label _waveLabel;
    private Label _killsLabel;
    
    private Label _resultsLabel, _weaponLabel;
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

        _weaponLabel = new Label
        {
            AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -420, OffsetRight = -24, OffsetTop = -64, OffsetBottom = -20,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _weaponLabel.AddThemeFontSizeOverride("font_size", 30);
        _weaponLabel.AddThemeConstantOverride("outline_size", 8);
        _weaponLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        AddChild(_weaponLabel);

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
            $"{i + 1}. {p.DisplayName}   {p.Kills} / {p.Deaths}"));
    }

    public void ShowWeapon(WeaponHolder weapons, int tick)
    {
        int bar = Mathf.RoundToInt(weapons.ReloadProgress(tick) * 10);
        _weaponLabel.Text = weapons.Reloading
            ? $"{weapons.Current.DisplayName}   Recargando {new string('|', bar)}{new string('.', 10 - bar)}"
            : $"{weapons.Current.DisplayName}   {weapons.Ammo} / {weapons.Current.MagazineSize}";
    }

    public void OnWaveChanged(int wave) => _waveLabel.Text = $"Wave: {wave}";

    public void OnSecondsChanged(int seconds)
    {
        if (seconds >= 0) _waveLabel.Text = $"{seconds / 60}:{seconds % 60:00}";
    }

    private void OnRestartPressed() => EmitSignal(SignalName.RestartRequested);

    private void OnMenuPressed() => GetNode<NetworkSystem>("/root/NetworkSystem").Leave();
}
