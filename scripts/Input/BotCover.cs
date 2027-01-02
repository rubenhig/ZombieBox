using Godot;
using System;
using System.Linq;

/// <summary>
/// Cómo se cubre un bot al que disparan o que recarga a la vista de alguien: va al sitio más cercano donde no lo vean,
/// espera un momento y vuelve a lo suyo. Va con el impulso si lo tiene o, con --no-dash, corriendo: lo demás es igual,
/// para medir qué cambia. Si no hay dónde cubrirse, salta hacia un lado. Entre zombis, sale de donde lo rodean.
/// </summary>
public class BotCover
{
    /// <summary>De 0,2 a 0,33 s en reaccionar, lo que espera a cubierto y lo más que tarda en llegar.</summary>
    private const int FastestTicks = 12, SlowestTicks = 20, HoldTicks = 45, GoTicks = 45, RestTicks = 90;
    private const int Ways = 16, Surrounded = 3;
    private const float TooClose = 110, Room = 21;

    private readonly Random _rng;
    private int _tick, _reactAt = -1, _goUntil, _holdUntil, _restUntil;
    private Vector2 _goal, _rival;
    private bool _listens;

    public BotCover(Random rng) => _rng = rng;

    public void Struck()
    {
        if (_reactAt < 0 && _tick >= _restUntil) _reactAt = _tick + _rng.Next(FastestTicks, SlowestTicks + 1);
    }

    /// <param name="sees">Si tiene a alguien a la vista, y dónde lo vio por última vez.</param>
    public void Plan(Player player, SessionSystem session, bool sees, Vector2 rival, ref ControlState state)
    {
        _tick++;
        if (!_listens && !NetworkUtils.IsServer() && player == session.LocalPlayer)
        {
            _listens = true;
            session.Netcode.Wounded += _ => Struck();
        }
        if (!player.Standing || state.Throw)
        {
            (_reactAt, _goUntil, _holdUntil) = (-1, 0, 0);
            return;
        }
        VisibilityMap map = session.Level.Visibility;
        if (session.Mode is ZombiesMode)
        {
            if (!LaunchOptions.NoDash && player.Dash.IsReady(session.Netcode.Tick)) Escape(player, session, map, ref state);
            return;
        }
        if (_tick < _goUntil)
        {
            bool hidden = !map.CanSee(_rival, player.Position, 0, Body);
            if (!hidden && player.Position.DistanceTo(_goal) > 10) { state.Move = (_goal - player.Position).Normalized(); return; }
            (_goUntil, _holdUntil) = (0, hidden ? _tick + HoldTicks : 0);
        }
        if (_tick < _holdUntil)
        {
            if (sees) _holdUntil = 0; // lo han encontrado: a pelear
            else (state.Move, state.Aim) = (Vector2.Zero, _rival - player.Position);
            return;
        }
        bool struck = _reactAt >= 0 && _tick >= _reactAt;
        if (struck) _reactAt = -1;
        if (_tick < _restUntil || !struck && !(sees && player.Weapons.Reloading)) return;
        _rival = rival;
        _restUntil = _tick + RestTicks;
        if (Covered(player.Position, map) is { } place)
        {
            (_goal, _goUntil) = (place, _tick + GoTicks);
            session.Netcode.Stats.Escapes++;
            state.Move = (place - player.Position).Normalized();
            state.Dash = !LaunchOptions.NoDash;
        }
        else if (struck && !LaunchOptions.NoDash)
        {
            Vector2 side = (rival - player.Position).Normalized().Orthogonal() * (_rng.Next(2) == 0 ? 1 : -1);
            state.Move = Free(player.Position, side, map) > Free(player.Position, -side, map) * 0.7f ? side : -side;
            state.Dash = true;
        }
    }

    private const float Body = ZombieBox.Netcode.ProjectileSystem.PlayerRadius;

    /// <summary>Lo que se puede avanzar hacia ahí, hasta lo que salta un impulso.</summary>
    private static float Free(Vector2 from, Vector2 way, VisibilityMap map)
    {
        float free = 0, most = GameSettings.Current.DashDistance;
        while (free < most && !map.IsInsideWall(from + way * (free + 10), Room)) free += 10;
        return free;
    }

    /// <summary>El sitio más cercano, a un salto como mucho, donde no lo ve el rival, o null si no hay o si ya no lo ve.</summary>
    private Vector2? Covered(Vector2 from, VisibilityMap map)
    {
        if (!map.CanSee(_rival, from, 0, Body)) return null;
        for (float reach = 50; reach <= GameSettings.Current.DashDistance; reach += 20)
            for (int i = 0; i < Ways; i++)
            {
                Vector2 way = Vector2.FromAngle(i * Mathf.Tau / Ways);
                if (!map.CanSee(_rival, from + way * reach, 0, Body) && Free(from, way, map) >= reach) return from + way * reach;
            }
        return null;
    }

    private static void Escape(Player player, SessionSystem session, VisibilityMap map, ref ControlState state)
    {
        var near = session.Enemies.All.Where(e => e.Visible && e.Position.DistanceTo(player.Position) < TooClose).Select(e => e.Position).ToList();
        if (near.Count < Surrounded || state.Interact) return;
        Vector2 me = player.Position;
        // Hacia donde menos haya y quepa el salto.
        Vector2 best = Enumerable.Range(0, Ways).Select(i => Vector2.FromAngle(i * Mathf.Tau / Ways)).Where(w => Free(me, w, map) >= 100)
            .OrderBy(w => near.Max(e => (e - me).Normalized().Dot(w))).FirstOrDefault();
        if (best == Vector2.Zero) return;
        (state.Move, state.Dash) = (best, true);
    }
}
