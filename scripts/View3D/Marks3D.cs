using Godot;
using System.Collections.Generic;

public enum MarkShape { Circle, Cone, Lane }

/// <summary>Una marca en el suelo, en píxeles del juego. El borde de fuera mide exactamente Size.</summary>
/// <param name="At">El centro del círculo, la punta del cono o el principio del carril.</param>
/// <param name="Size">El radio en X; en el carril, largo y ancho.</param>
/// <param name="Angle">Hacia dónde apunta.</param>
/// <param name="Spread">Medio ángulo del cono.</param>
/// <param name="Dashes">Trozos en que se parte el borde; 0, seguido.</param>
/// <param name="Hatched">Rayada: no se puede.</param>
/// <param name="Progress">De 0 a 1, un relleno que crece desde el centro.</param>
public record struct Mark(MarkShape Shape, Vector2 At, Vector2 Size, Color Color, float Angle = 0, float Spread = 0, float Fill = 0.2f, float Edge = 4,
    float Dashes = 0, bool Hatched = false, float Progress = 0);

/// <summary>
/// Marcas en el suelo: hasta dónde llega algo y cuánto ocupa. Sirve para cualquier aparato: se pide cada una en
/// cada frame con Show. Se pintan en el suelo y sobre los tejados, y nunca encima de los personajes.
/// </summary>
public partial class Marks3D : Node3D
{
    private const float Margin = 6;
    private static readonly Mesh Sheet = new PlaneMesh { Size = Vector2.One };
    // Guardados: con el texto suelto se crea uno nuevo en cada uso (ver «Rendimiento» en la guía visual).
    private static readonly StringName ShapeKey = "shape", SizeKey = "size", SpreadKey = "spread", SheetKey = "sheet", TintKey = "tint", FillKey = "fill", EdgeKey = "edge", DashesKey = "dashes", HatchKey = "hatch", ProgressKey = "progress", ClockKey = "clock";

    private class Piece { public MeshInstance3D Floor, Top; public ShaderMaterial[] Paints; }

    public View3D View { get; set; }
    private readonly List<Piece> _pieces = new();
    private int _used;
    private float _clock;

    /// <summary>Antes de pedir las de este frame.</summary>
    public void Begin(float delta)
    {
        _used = 0;
        _clock += delta;
    }

    public void End()
    {
        for (int i = _used; i < _pieces.Count; i++) _pieces[i].Floor.Visible = _pieces[i].Top.Visible = false;
    }

    /// <param name="depth">Cuánto se hunde bajo el suelo, para prepararla sin que se vea.</param>
    public void Show(in Mark mark, float depth = 0)
    {
        if (_used == _pieces.Count) _pieces.Add(Make(_used));
        Piece piece = _pieces[_used++];
        // El carril se dibuja desde su principio: la lámina, centrada ahí, mide el doble.
        Vector2 sheet = (mark.Shape == MarkShape.Lane ? new Vector2(mark.Size.X * 2, mark.Size.Y) : Vector2.One * mark.Size.X * 2) + Vector2.One * Margin * 2;
        foreach (ShaderMaterial paint in piece.Paints)
        {
            paint.SetShaderParameter(ShapeKey, (int)mark.Shape);
            paint.SetShaderParameter(SizeKey, mark.Size);
            paint.SetShaderParameter(SpreadKey, mark.Spread);
            paint.SetShaderParameter(SheetKey, sheet);
            paint.SetShaderParameter(TintKey, mark.Color);
            paint.SetShaderParameter(FillKey, mark.Fill);
            paint.SetShaderParameter(EdgeKey, mark.Edge);
            paint.SetShaderParameter(DashesKey, mark.Dashes);
            paint.SetShaderParameter(HatchKey, mark.Hatched ? 1f : 0);
            paint.SetShaderParameter(ProgressKey, mark.Progress);
            paint.SetShaderParameter(ClockKey, _clock);
        }
        Basis basis = Space3D.Flat(mark.Angle, new Vector3(sheet.X, 1, sheet.Y));
        piece.Floor.Transform = new Transform3D(basis, Space3D.At(mark.At, 1.6f - depth));
        piece.Top.Transform = new Transform3D(basis, Space3D.At(mark.At, Space3D.WallHeight + 1 - depth));
        piece.Floor.Visible = piece.Top.Visible = true;
    }

    private Piece Make(int order)
    {
        var piece = new Piece { Paints = new ShaderMaterial[2] };
        MeshInstance3D Layer(int i)
        {
            ShaderMaterial paint = piece.Paints[i] = View.Material("mark");
            paint.SetShaderParameter("on_walls", i == 1);
            paint.RenderPriority = 3 + order; // en el orden en que se piden
            var layer = new MeshInstance3D { Mesh = Sheet, MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(layer);
            return layer;
        }
        (piece.Floor, piece.Top) = (Layer(0), Layer(1));
        return piece;
    }
}
