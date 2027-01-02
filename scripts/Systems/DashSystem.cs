using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Quién va con el impulso en esta pantalla, para dibujarlo y que suene. De los demás no lo dice la red: se nota en que
/// van más deprisa de lo que se corre. Así no se sabe nada que no se vea.
/// </summary>
public partial class DashSystem : Node
{
    public SessionSystem Session { get; set; }

    /// <summary>Alguien a la vista, o uno mismo, acaba de empezar uno.</summary>
    public event Action<Player> Started;

    private readonly HashSet<Player> _dashing = new(), _fast = new();
    public bool IsDashing(Player p) => _dashing.Contains(p);
    /// <summary>Los que van con él ahora.</summary>
    public IReadOnlyCollection<Player> Now => _dashing;

    public override void _Ready()
    {
        ProcessPhysicsPriority = 101; // NetcodeSystem ya ha movido a todos, y View3D aún no los ha dibujado
        if (GetNode<NetworkSystem>("/root/NetworkSystem").IsDedicatedServer) SetPhysicsProcess(false);
    }

    public override void _PhysicsProcess(double delta)
    {
        _dashing.RemoveWhere(p => !IsInstanceValid(p));
        _fast.RemoveWhere(p => !IsInstanceValid(p));
        foreach (Player p in Session.Players)
        {
            if (!(p.Standing && p.Visible && Moves(p))) _dashing.Remove(p);
            else if (_dashing.Add(p))
            {
                if (p != Session.LocalPlayer && !NetworkUtils.IsServer()) Session.Netcode.Stats.Dashes++;
                Started?.Invoke(p);
            }
        }
    }

    private bool Moves(Player p)
    {
        if (p == Session.LocalPlayer || NetworkUtils.IsServer()) return p.Dash.IsActive(Session.Netcode.Tick);
        // Dos ticks seguidos: al asomar alguien, el primero cuenta lo que anduvo sin que se le viera.
        float speed = p.Velocity.Length(), run = GameSettings.Current.PlayerSpeed, dash = Dash.Step * 60;
        bool before = _fast.Contains(p), fast = speed > (run + dash) / 2 && speed < dash * 1.5f;
        if (fast) _fast.Add(p);
        else _fast.Remove(p);
        return before && fast;
    }
}
