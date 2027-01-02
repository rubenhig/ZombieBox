using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Una marca tal como se ve ahora. Es todo lo que hace falta para dibujarla.</summary>
/// <param name="Life">De 1, recién puesta, a 0.</param>
public readonly record struct MarkView(Vector2 Position, MarkKind Kind, string Text, int AuthorId, string Author, float Life);

/// <summary>Las marcas del equipo que hay ahora en el mapa. Las cuenta el servidor; aquí se guardan, suenan y caducan.</summary>
public partial class MarkSystem : Node
{
    /// <summary>Tick en que se ven los demás, con decimales.</summary>
    public Func<float> ViewTick { get; set; } = () => 0;
    public Func<int, Player> FindPlayer { get; set; } = _ => null;
    public Func<Player> LocalPlayer { get; set; } = () => null;
    public Action<string> Sound { get; set; } = _ => { };

    private readonly List<TeamMark> _all = new();

    /// <summary>Lo que hay que dibujar en este instante.</summary>
    public IEnumerable<MarkView> All
    {
        get
        {
            float tick = ViewTick();
            return _all.Where(m => !m.IsOver(tick)).Select(m => new MarkView(m.Position, m.Kind, m.Text, m.Author, FindPlayer(m.Author)?.DisplayName ?? "", m.LifeAt(tick)));
        }
    }

    /// <summary>La rueda de mensajes, si está abierta.</summary>
    public WheelView? Wheel => LocalPlayer() is { } me && MarkRules.CanMark(me) ? WheelOf(me) : null;
    /// <summary>De dónde sale. Las pruebas la sustituyen: el cursor es el de verdad y no se puede mover.</summary>
    public Func<Player, WheelView?> WheelOf { get; set; } = player => (player.Input.Controls as KeyboardMouseControls)?.Marks.Wheel;

    /// <summary>Entre dos alarmas, como poco: 2 s. Las de en medio suenan como una marca cualquiera.</summary>
    public const int AlarmGapTicks = 120;
    private int? _lastAlarm;
    private readonly HashSet<int> _muted = new();

    /// <summary>De cada uno se ve solo la última. De quien se ha silenciado, ninguna.</summary>
    public void Add(TeamMark mark)
    {
        if (IsMuted(mark.Author)) return;
        _all.RemoveAll(m => m.Author == mark.Author);
        _all.Add(mark);
        bool alarm = mark.IsUrgent && (_lastAlarm is not { } last || mark.Born - last >= AlarmGapTicks);
        if (alarm) _lastAlarm = mark.Born;
        Sound(alarm ? "mark_alert" : "mark");
    }

    public bool IsMuted(int author) => _muted.Contains(author);

    /// <summary>Solo en esta pantalla y hasta salir de la partida. Él no se entera.</summary>
    public void Mute(int author, bool mute)
    {
        if (!mute) _muted.Remove(author);
        else if (_muted.Add(author)) _all.RemoveAll(m => m.Author == author);
    }

    public void Clear()
    {
        _all.Clear();
        _lastAlarm = null;
    }

    public override void _PhysicsProcess(double delta) => _all.RemoveAll(m => m.IsOver(ViewTick()));
}
