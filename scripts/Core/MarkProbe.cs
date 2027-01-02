using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Prueba de las marcas en una partida: marca sin parar lo que ve, el suelo y mensajes, también muerto y
/// pidiendo lo que no se puede, y apunta lo que le llega.
/// </summary>
public class MarkProbe
{
    private const int DeadMargin = 90;

    private readonly SessionSystem _session;
    private readonly Dictionary<int, List<int>> _born = new();
    private int _asked, _next, _deadSince = -1;

    public int Mine { get; private set; }
    public int Mates { get; private set; }
    public int Rivals { get; private set; }
    public int Enemies { get; private set; }
    /// <summary>Las que el servidor no debería haber aceptado.</summary>
    public int Forged { get; private set; }
    public int MostAtOnce { get; private set; }
    /// <summary>Rivales marcados que solo veía una cámara del equipo.</summary>
    public int ByCamera { get; private set; }
    /// <summary>Lo pedido estando cegado, y los rivales lejanos que el servidor ha delatado así. Nunca debe haber uno.</summary>
    public int AskedBlind { get; private set; }
    public int Betrayed { get; private set; }
    private readonly Dictionary<int, Vector2> _lastSeen = new();
    private readonly List<int> _plain = new();
    private readonly List<TeamMark> _toJudge = new();
    private Vector2? _throughCamera;
    private bool _wasBlind;

    public MarkProbe(SessionSystem session)
    {
        _session = session;
        session.Netcode.MarkShown += Received;
    }

    private Player Me => _session.LocalPlayer;

    private void Received(TeamMark mark)
    {
        if (Me is not { } me) return;
        if (mark.Author == me.PeerId) Mine++;
        else if (_session.FindPlayer(mark.Author) is { } author && author.Team == me.Team) Mates++;
        else Rivals++;
        if (mark.Kind == MarkKind.Enemy) Enemies++;
        if (mark.Kind == MarkKind.Enemy && mark.Author == me.PeerId)
        {
            _toJudge.Add(mark);
            if (_throughCamera?.DistanceTo(mark.Position) < 60) ByCamera++;
        }
        // Nada de lo pedido estando muerto, ni lo que solo decide el servidor: en este modo no hay zonas ni caídos.
        if (mark.Author == me.PeerId && _deadSince >= 0 && mark.Born > _deadSince + DeadMargin || mark.Kind is MarkKind.Goal or MarkKind.Fallen) Forged++;
        if (!_born.TryGetValue(mark.Author, out var born)) _born[mark.Author] = born = new();
        born.Add(mark.Born);
        MostAtOnce = Mathf.Max(MostAtOnce, born.Count(b => mark.Born - b < MarkLimit.Ticks));
    }

    public void Step()
    {
        if (Me is not { } me) return;
        int tick = _session.Netcode.Tick;
        if (me.IsAlive) _deadSince = -1;
        else if (_deadSince < 0) _deadSince = tick;
        // Con lo que dice el servidor de ese tick, no con lo que se prevé aquí.
        foreach (TeamMark m in _toJudge.Where(m => _session.Netcode.ViewTick > m.Born).ToList())
        {
            _toJudge.Remove(m);
            // En el tick en que estalla aún podía marcar.
            if (_session.Netcode.BlindAt(m.Born - 1, out _) && _session.Netcode.BlindAt(m.Born, out Vector2 eyes) && eyes.DistanceTo(m.Position) > BlindField.Near + 40) Betrayed++;
        }
        Sight sight = _session.Netcode.Sight;
        bool blind = me.IsAlive && sight.Blind.IsBlind(me.PeerId, tick);
        if (!blind) foreach (Player p in _session.Players) if (p.Visible && p.IsAlive && !p.IsMate(me) && p.Visuals.Clarity > 0.5f) _lastSeen[p.PeerId] = p.Position;
        // Nada más quedarse a oscuras, que es cuando mejor sabe dónde están.
        bool justBlind = blind && !_wasBlind;
        _wasBlind = blind;
        if (tick < _next && !justBlind) return;
        _next = tick + 20;
        _throughCamera = null;
        if (blind)
        {
            // Donde estaban al quedarse a oscuras: si el servidor contestara «enemigo», los delataría.
            Vector2[] far = _lastSeen.Values.Where(at => at.DistanceTo(me.Position) > BlindField.Near + 60).ToArray();
            if (far.Length == 0) return;
            AskedBlind++;
            _session.Netcode.AskMark(MarkKind.Here, far[AskedBlind % far.Length]);
            return;
        }
        float view = _session.Netcode.ViewTick;
        bool Seen(Player who, Player rival) => who.IsAlive && sight.Clarity(view, new Eyes(who.Position, who.Rotation), rival.Position, 20) > 0;
        Player spied = _session.Cameras.Sightings.Select(s => s.Rival).FirstOrDefault(r => !_session.Players.Any(p => (p == me || p.IsMate(me)) && Seen(p, r)));
        if (spied != null && me.IsAlive)
        {
            _throughCamera = spied.Position;
            _session.Netcode.AskMark(MarkKind.Here, spied.Position);
            return;
        }
        // Lo demás no agota las que se permiten, para que quede alguna para estando cegado y para las cámaras.
        _plain.RemoveAll(t => tick - t > MarkLimit.Ticks);
        if (_plain.Count > MarkLimit.Most - 2) return;
        _plain.Add(tick);
        _asked++;
        Player rival = _session.Players.FirstOrDefault(p => p.Visible && p.IsAlive && p != me && !p.IsMate(me) && p.Visuals.Clarity > 0.9f);
        if (rival != null) _session.Netcode.AskMark(MarkKind.Here, rival.Position);
        else _session.Netcode.AskMark(_asked % 2 == 0 ? MarkKind.Here : (MarkKind)((int)MarkKind.Danger + _asked / 2 % 4), me.Position + new Vector2(_asked % 200, 0));
        _session.Netcode.AskMark(MarkKind.Goal, me.Position);
        _session.Netcode.AskMark(MarkKind.Here, new Vector2(-50000, float.NaN));
    }

    public override string ToString() => $"mías={Mine} de compañeros={Mates} de rivales={Rivals} de enemigos={Enemies} a la vez={MostAtOnce} falsas={Forged} por cámara={ByCamera} cegado={AskedBlind} delatados={Betrayed}";
}
