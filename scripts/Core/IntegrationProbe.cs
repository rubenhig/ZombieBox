using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Prueba de integración dentro del juego real. Cada proceso sigue su guion y termina con
/// código 0 si todo se cumple o 1 si algo falla. Se lanza con tools/integration.sh.
/// </summary>
public partial class IntegrationProbe : Node
{
    private const double StepTimeout = 30;
    private SessionSystem Session => GetNodeOrNull<SessionSystem>("/root/Master/GameSession");
    private GameState State => Session.GetNode<GameStateManager>("Managers/GameStateManager").CurrentState;
    private Player Me => Session?.Players.FirstOrDefault(p => p.Name == Multiplayer.GetUniqueId().ToString());
    private int Count(string group) => GetTree().GetNodesInGroup(group).Count;

    public override async void _Ready()
    {
        try
        {
            switch (LaunchOptions.Probe)
            {
                case "server": await Server(); break;
                case "stays": await Client(leavesAfterRestart: false); break;
                case "leaves": await Client(leavesAfterRestart: true); break;
                case "single": await SinglePlayer(); break;
                default: throw new Exception($"prueba desconocida: {LaunchOptions.Probe}");
            }
            GD.Print($"PROBE {LaunchOptions.Probe}: OK");
            GetTree().Quit(0);
        }
        catch (Exception e)
        {
            GD.Print($"PROBE {LaunchOptions.Probe}: FAIL {e.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task Server()
    {
        await Until("empieza con dos jugadores", () => Session != null && State == GameState.Playing && Session.Players.Count() == 2);
        await Until("aparecen enemigos", () => Count("enemies") > 0);
        await Until("acaba al morir todos", () => State == GameState.GameOver && Session.AlivePlayers == 0);
        await Until("se reinicia con los dos vivos", () => State == GameState.Playing && Session.AlivePlayers == 2);
        await Until("descuenta al que se va", () => Session.Players.Count() == 1 && Session.AlivePlayers == 1);
        await Until("acaba al morir el que queda", () => State == GameState.GameOver);
        await Until("vuelve a la sala al quedarse vacío", () => State == GameState.WaitingToStart && Session.Players.Count() == 0 && Count("enemies") == 0);
    }

    private async Task Client(bool leavesAfterRestart)
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        await MovesAndSeesOther();
        await Until("recibe enemigos", () => Count("enemies") > 0);
        await Until("ve el final", () => State == GameState.GameOver && !Me.IsAlive);

        // Un muerto no puede disparar ni con la partida parada.
        int bullets = Count("bullets");
        Me.TryShoot();
        await Seconds(0.5);
        Check("un muerto no dispara", Count("bullets") <= bullets);

        if (leavesAfterRestart) Session.RequestRestart();
        await Until("vuelve a jugar sin reconectar", () => State == GameState.Playing && Me.IsAlive && Me.Health == Player.MaxHealth);
        if (leavesAfterRestart) { await Seconds(1); return; }

        Player other = Session.Players.First(p => p != Me);
        await ImpersonationIsRejected(other);
        await Until("desaparece quien se va", () => Session.Players.Count() == 1);
        await Until("ve el segundo final", () => State == GameState.GameOver);
    }

    private async Task MovesAndSeesOther()
    {
        Vector2 start = Me.GlobalPosition;
        await Until("me muevo", () => Me.GlobalPosition.DistanceTo(start) > 100);
        await Until("veo a otro jugador", () => Session.Players.Count() == 2);
        Player other = Session.Players.First(p => p != Me);
        Vector2 otherStart = other.GlobalPosition;
        float otherAim = other.Rotation;
        await Until("veo moverse y girar al otro", () => other.GlobalPosition.DistanceTo(otherStart) > 50 && other.Rotation != otherAim);
    }

    /// <summary>Pide cambiar el arma de otro. El servidor debe ignorarlo.</summary>
    private async Task ImpersonationIsRejected(Player other)
    {
        WeaponType before = other.CurrentWeapon;
        other.TrySwitchWeapon();
        await Seconds(0.5);
        Check("no puedo actuar por otro", !IsInstanceValid(other) || other.CurrentWeapon == before);
    }

    private async Task SinglePlayer()
    {
        await Until("aparece mi personaje", () => Me != null && State == GameState.Playing);
        Vector2 start = Me.GlobalPosition;
        await Until("me muevo", () => Me.GlobalPosition.DistanceTo(start) > 100);
        await Until("disparo y mato", () => Me.Kills > 0);
        await Until("cambio de arma", () => { if (Me.CurrentWeapon == WeaponType.Pistol) Me.TrySwitchWeapon(); return Me.CurrentWeapon == WeaponType.MachineGun; });
    }

    private async Task Until(string what, Func<bool> condition)
    {
        double deadline = Time.GetTicksMsec() / 1000.0 + StepTimeout;
        while (!condition())
        {
            if (Time.GetTicksMsec() / 1000.0 > deadline) throw new Exception($"no se cumple: {what}");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        GD.Print($"PROBE {LaunchOptions.Probe}: {what}");
    }

    private static void Check(string what, bool ok)
    {
        if (!ok) throw new Exception($"no se cumple: {what}");
        GD.Print($"PROBE {LaunchOptions.Probe}: {what}");
    }

    private async Task Seconds(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
}
