using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Un mapa: dónde se aparece y hasta dónde llega la cámara.</summary>
public partial class Level : Node2D
{
    /// <summary>Puntos de aparición de enemigos.</summary>
    public Node SpawnPoints => GetNodeOrNull("SpawnPoints");
    public virtual IReadOnlyList<Vector2> PlayerSpawns => SpawnPoints.GetChildren().OfType<Marker2D>().Select(m => m.Position).ToList();
    /// <summary>Por dónde salen los enemigos.</summary>
    public virtual IReadOnlyList<Vector2> EnemySpawns => PlayerSpawns;
    /// <summary>Límites del mapa, o null si cabe en una pantalla y la cámara no se mueve.</summary>
    public virtual Rect2? Bounds => null;
    /// <summary>Paredes que tapan la vista.</summary>
    public VisibilityMap Visibility => _visibility ??= new VisibilityMap(Walls());
    private VisibilityMap _visibility;
    protected virtual IEnumerable<Rect2> Walls() => Enumerable.Empty<Rect2>();
}
