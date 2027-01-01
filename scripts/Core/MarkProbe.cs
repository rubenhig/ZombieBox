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

    public MarkProbe(SessionSystem session)
    {
        _session = session;
        session.Netcode.MarkShown += Received;
    }

    private Player Me => _session.LocalPlayer;

    private void Received(Mark mark)
    {
        if (Me is not { } me) return;
        if (mark.Author == me.PeerId) Mine++;
        else if (_session.FindPlayer(mark.Author) is { } author && author.Team == me.Team) Mates++;
        else Rivals++;
        if (mark.Kind == MarkKind.Enemy) Enemies++;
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
        if (tick < _next) return;
        _next = tick + 20;
        _asked++;
        Player rival = _session.Players.FirstOrDefault(p => p.Visible && p.IsAlive && p != me && !p.IsMate(me) && p.Visuals.Clarity > 0.9f);
        if (rival != null) _session.Netcode.AskMark(MarkKind.Here, rival.Position);
        else _session.Netcode.AskMark(_asked % 2 == 0 ? MarkKind.Here : (MarkKind)((int)MarkKind.Danger + _asked / 2 % 4), me.Position + new Vector2(_asked % 200, 0));
        _session.Netcode.AskMark(MarkKind.Goal, me.Position);
        _session.Netcode.AskMark(MarkKind.Here, new Vector2(-50000, float.NaN));
    }

    public override string ToString() => $"mías={Mine} de compañeros={Mates} de rivales={Rivals} de enemigos={Enemies} a la vez={MostAtOnce} falsas={Forged}";
}
