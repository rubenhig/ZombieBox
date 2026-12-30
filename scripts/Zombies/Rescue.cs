using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Servidor: los caídos. Se desangran si nadie los reanima, y reanimar cuesta un corazón propio:
/// quien lo hace con el último cae en su lugar.
/// </summary>
public class Rescue
{
    public const float Reach = 75;
    public const int BleedSeconds = 30, ReviveTicks = 150, ProtectTicks = 90;
    /// <summary>Soltar el botón un instante, o perder un paquete, no lo echa todo a perder.</summary>
    private const int SlackTicks = 8;

    private readonly Dictionary<Player, (int Ticks, int Last)> _progress = new();
    private readonly Dictionary<Player, int> _bleed = new();

    public void Clear()
    {
        _progress.Clear();
        _bleed.Clear();
    }

    /// <summary>El caído que tiene a mano, o null.</summary>
    public static Player Near(Player helper, IEnumerable<Player> players) => helper.Downed ? null :
        players.Where(p => p != helper && p.Downed && p.Position.DistanceTo(helper.Position) < Reach).MinBy(p => p.Position.DistanceSquaredTo(helper.Position));

    /// <summary>Un tick más de ayuda. Cuando se completa, el caído se levanta y quien ayuda lo paga.</summary>
    public bool Help(Player helper, Player fallen, int tick)
    {
        int ticks = _progress.TryGetValue(fallen, out var p) && tick - p.Last <= SlackTicks ? p.Ticks : 0;
        // Varios a la vez no van más rápido: solo cuenta uno por tick.
        if (p.Last == tick && ticks > 0) return false;
        ticks += helper.Has(Perk.Medic) ? 2 : 1;
        _progress[fallen] = (ticks, tick);
        fallen.ReviveShare = Mathf.Min(100, ticks * 100 / ReviveTicks);
        if (ticks < ReviveTicks) return false;

        _progress.Remove(fallen);
        _bleed.Remove(fallen);
        fallen.GetUp(ZombiesMode.Heart, ProtectTicks);
        if (!helper.Has(Perk.Medic)) helper.TakeDamage(new DamageInfo(ZombiesMode.Heart, null, helper.Position));
        return true;
    }

    /// <summary>Cuenta el tiempo de los caídos. No corre mientras los ayudan.</summary>
    public void Step(IEnumerable<Player> players, int tick)
    {
        foreach (Player fallen in players.Where(p => p.Downed).ToList())
        {
            if (_progress.TryGetValue(fallen, out var p) && tick - p.Last <= SlackTicks) continue;
            _progress.Remove(fallen);
            fallen.ReviveShare = 0;
            int left = _bleed.GetValueOrDefault(fallen, BleedSeconds * Engine.PhysicsTicksPerSecond) - 1;
            _bleed[fallen] = left;
            fallen.BleedSeconds = Mathf.CeilToInt(left / (float)Engine.PhysicsTicksPerSecond);
            if (left > 0) continue;
            _bleed.Remove(fallen);
            fallen.Die();
        }
    }
}
