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

    private readonly List<Mark> _all = new();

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

    public void Add(Mark mark)
    {
        _all.Add(mark);
        Sound(mark.IsUrgent ? "mark_alert" : "mark");
    }

    public void Clear() => _all.Clear();

    public override void _PhysicsProcess(double delta) => _all.RemoveAll(m => m.IsOver(ViewTick()));
}
