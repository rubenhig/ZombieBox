using Godot;
using System;
using System.Collections.Generic;

/// <summary>Cómo usa un bot las cámaras: dónde pone la suya y cuándo rompe una rival.</summary>
public class BotCameras
{
    private readonly Random _rng;
    /// <summary>La rival que ha decidido romper o dejar estar, y qué ha decidido.</summary>
    private int _judged = -1;
    private bool _breaks;

    public BotCameras(Random rng) => _rng = rng;

    /// <summary>Sin nadie a la vista, la pone en el mejor sitio que tenga a mano. En la preparación, casi siempre.</summary>
    public void Plan(Player player, SessionSystem session, ref ControlState state)
    {
        int slot = player.Gadgets.First == Gadget.Camera ? 1 : player.Gadgets.Second == Gadget.Camera ? 2 : 0;
        if (slot == 0 || player.Gadgets.Left(slot) == 0 || session?.Mode?.CanUse(Gadget.Camera, session.Netcode.Tick) != true) return;
        // Con una puesta, la segunda espera: solo puede haber una.
        foreach (SpyCamera c in session.Cameras.Field.All) if (c.Owner == player.PeerId && !c.IsOver(session.Netcode.Tick)) return;
        if (_rng.Next(session.Mode.CanShoot(session.Netcode.Tick) ? 180 : 90) != 0) return;
        if (BestSpot(session.Level.Visibility, player.Position, session.Mode.GoalFor(player)?.At) is not { } spot) return;
        (state.Aim, state.Holding, state.Distance, state.Throw, state.Fire) = (spot - player.Position, slot, player.Position.DistanceTo(spot), true, false);
    }

    /// <summary>El sitio al alcance, también detrás de una pared, desde el que más se ve de lo que uno no ve, mejor en un paso estrecho o junto al objetivo.</summary>
    public static Vector2? BestSpot(VisibilityMap map, Vector2 from, Vector2? goal)
    {
        const int directions = 16;
        (Vector2 At, float Score)? best = null;
        for (int d = 0; d < directions; d++)
            foreach (float reach in new[] { 180f, 300f, GadgetRules.MaxReach })
            {
                Vector2 at = GadgetRules.Landing(map, from, Mathf.Tau * d / directions, reach);
                if (at.DistanceTo(from) < 120) continue;
                float score = NewGround(map, from, at) + (IsNarrow(map, at) ? 8 : 0) + (goal is { } g && g.DistanceTo(at) < SpyCamera.Range * 0.7f && map.LineOfSight(at, g) ? 12 : 0);
                if (best == null || score > best.Value.Score) best = (at, score);
            }
        return best?.At;
    }

    /// <summary>De 24 sitios alrededor de la cámara, cuántos ve ella y desde aquí no.</summary>
    private static int NewGround(VisibilityMap map, Vector2 from, Vector2 camera)
    {
        int seen = 0;
        for (int i = 0; i < 24; i++)
        {
            Vector2 point = camera + Vector2.FromAngle(Mathf.Tau * i / 12) * SpyCamera.Range * (i < 12 ? 0.5f : 0.9f);
            if (map.LineOfSight(camera, point) && !map.LineOfSight(from, point)) seen++;
        }
        return seen;
    }

    /// <summary>Una puerta o un pasillo: pared cerca a los dos lados.</summary>
    private static bool IsNarrow(VisibilityMap map, Vector2 at)
    {
        float Free(Vector2 way) => map.FreeDistance(at, way * 200);
        return Mathf.Min(Free(Vector2.Left) + Free(Vector2.Right), Free(Vector2.Up) + Free(Vector2.Down)) < 200;
    }

    /// <summary>Sin nadie a la vista, dispara a una cámara rival. No siempre: el disparo lo delata.</summary>
    public void Shoot(Player player, SessionSystem session, int tick, ref ControlState state)
    {
        if (session?.Mode is not { } mode || session.Cameras.Field.All.Count == 0 || !mode.CanShoot(session.Netcode.Tick)) return;
        var eyes = new Eyes(player.Position, player.Rotation, mode.SightOf(player), Blind: session.Netcode.Sight.Blind.IsBlind(player.PeerId, session.Netcode.SeenTick));
        if (session.Cameras.RivalInSight(player, session.Netcode.SeenTick, eyes) is not { } camera) return;
        if (_judged != camera.Id) (_judged, _breaks) = (camera.Id, _rng.Next(4) > 0);
        if (!_breaks || camera.Position.DistanceTo(player.Position) > Mathf.Min(520, player.Weapons.Current.Range * 0.8f)) return;
        (state.Aim, state.Fire) = (camera.Position - player.Position, player.Weapons.Current.Automatic || tick % 20 < 3);
    }
}
