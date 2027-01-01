using Godot;
using System.Collections.Generic;

/// <summary>Lo que se escribe en pantalla sobre el mundo 3D: nombres, precios y de dónde viene el disparo recibido.</summary>
public partial class Labels3D : Node2D
{
    private const float HeadHeight = 106, WoundSeconds = 1.2f;

    public View3D View { get; set; }
    private SessionSystem Session => View.Session;
    private readonly List<(float Angle, double Born)> _wounds = new();
    private double _now;

    public override void _Ready()
    {
        ProcessPriority = 13;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Session.Netcode.Wounded += angle => _wounds.Add((angle, _now));
    }

    public override void _Process(double delta)
    {
        _now += delta;
        _wounds.RemoveAll(w => _now - w.Born > WoundSeconds);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Session.Level == null) return;
        Player me = Session.LocalPlayer;
        foreach (Player p in Session.Players)
        {
            if (p == me || !p.Visible || !p.IsAlive) continue;
            float clarity = View.Actors.ClarityOf(p);
            if (clarity <= 0) continue;
            Color color = me == null || p.Team == 0 ? Ui.Text : me.IsMate(p) ? Ui.Mate : Ui.Rival;
            Text(View.OnScreen(View.Actors.PlaceOf(p), HeadHeight), p.DisplayName, 17, new Color(color, clarity));
        }
        foreach (var (at, height, text, color) in View.GetNode<Props3D>("Props").Tags())
            if (View.Frame.HasPoint(at)) Text(View.OnScreen(at, height), text, 17, color);

        foreach (var (at, height, text, color) in View.GetNode<Objectives3D>("Objectives").Tags())
            if (View.Frame.HasPoint(at)) Text(View.OnScreen(at, height), text, 24, color);

        if (me is not { IsAlive: true }) return;
        foreach (var (angle, born) in _wounds)
        {
            float t = (float)((_now - born) / WoundSeconds);
            var arc = new Vector2[17];
            for (int i = 0; i < arc.Length; i++)
                arc[i] = View.OnScreen(View.Actors.PlaceOf(me) + Vector2.FromAngle(angle - 0.38f + 0.76f * i / (arc.Length - 1)) * 62, Space3D.GunHeight);
            DrawPolyline(arc, new Color(Ui.Danger, 1 - t * t), 7, true);
        }
    }

    private void Text(Vector2 at, string text, int size, Color color)
    {
        Font font = ThemeDB.FallbackFont;
        at += new Vector2(-150, 0);
        DrawStringOutline(font, at, text, HorizontalAlignment.Center, 300, size, 6, new Color(0, 0, 0, 0.8f * color.A));
        DrawString(font, at, text, HorizontalAlignment.Center, 300, size, color);
    }
}
