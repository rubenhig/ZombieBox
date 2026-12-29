using Godot;
using System;

public partial class HUD : CanvasLayer
{
    [Signal]
    public delegate void RestartRequestedEventHandler();

    private Label _healthLabel;
    private Label _waveLabel;
    private Label _killsLabel;
    
    private Control _gameOverPanel;
    private Button _btnRestart;
    private Button _btnMenu;

    public override void _Ready()
    {
        _healthLabel = GetNode<Label>("HealthLabel");
        _waveLabel = GetNode<Label>("WaveLabel");
        _killsLabel = GetNode<Label>("KillsLabel");
        
        _gameOverPanel = GetNode<Control>("GameOverPanel");
        _btnRestart = GetNode<Button>("GameOverPanel/CenterContainer/VBoxContainer/BtnRestart");
        _btnMenu = GetNode<Button>("GameOverPanel/CenterContainer/VBoxContainer/BtnMenu");

        _btnRestart.Pressed += OnRestartPressed;
        _btnMenu.Pressed += OnMenuPressed;

        // WaveSystem connection is handled by SessionSystem via dependency injection
    }

    public void RegisterPlayer(Player player)
    {

        // Disconnect first to avoid duplicates if re-registering
        player.HealthChanged -= OnPlayerHealthChanged;
        player.EnemyKilled -= OnPlayerKilledEnemy;

        player.HealthChanged += OnPlayerHealthChanged;
        player.EnemyKilled += OnPlayerKilledEnemy;

        // Refresh UI by asking player to re-emit all signals
        player.RefreshUI();
    }

    public void SetGameOverVisible(bool visible) => _gameOverPanel.Visible = visible;

    private void OnPlayerHealthChanged(int newHealth)
    {
        if (IsInstanceValid(_healthLabel))
        {
            _healthLabel.Text = "Health: " + newHealth;
        }
        else
        {
            GD.PrintErr("HUD: _healthLabel is not valid!");
        }
    }

    public void OnWaveChanged(int newWave)
    {
        if (IsInstanceValid(_waveLabel))
        {
            _waveLabel.Text = "Wave: " + newWave;
        }
        else
        {
            GD.PrintErr("HUD: _waveLabel is not valid!");
        }
    }

    private void OnPlayerKilledEnemy(int newKills)
    {
        if (IsInstanceValid(_killsLabel))
        {
            _killsLabel.Text = "Kills: " + newKills;
        }
        else
        {
            GD.PrintErr("HUD: _killsLabel is not valid!");
        }
    }

    private void OnRestartPressed() => EmitSignal(SignalName.RestartRequested);

    private void OnMenuPressed() => GetNode<NetworkSystem>("/root/NetworkSystem").Leave();
}
