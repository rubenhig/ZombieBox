using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>F4: una línea para saber si un tirón es del dibujo, del procesador o de la red.</summary>
public partial class StatusLine : CanvasLayer
{
    public View3D View { get; set; }
    private readonly Queue<(double At, double Took)> _frames = new();
    private Label _text;
    private double _last, _next;

    public override void _Ready()
    {
        Layer = 90;
        Visible = false;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_text = new Label { Position = new Vector2(24, 8) });
        _text.AddThemeFontSizeOverride("font_size", 20);
        _text.AddThemeColorOverride("font_outline_color", Colors.Black);
        _text.AddThemeConstantOverride("outline_size", 6);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F4 }) return;
        Visible = !Visible;
        View.Measure(Visible);
    }

    public override void _Process(double delta)
    {
        double now = Time.GetTicksUsec() / 1e6;
        _frames.Enqueue((now, now - _last));
        _last = now;
        while (_frames.Peek().At < now - 1) _frames.Dequeue();
        if (!Visible || now < _next) return;
        _next = now + 0.25;
        float gpu = View.GpuMilliseconds;
        string drawing = gpu > 0 ? $"gráfica {gpu:0.0} ms" : "gráfica: no lo dice";
        _text.Text = $"{_frames.Count} fps · el más lento {_frames.Max(f => f.Took) * 1000:0} ms · {drawing} · {Network()} · calidad {(View3D.Current == View ? View.Quality.Current.Name : "2D")} ({GetViewport().Scaling3DScale * GetTree().Root.Size.Y:0} líneas)";
    }

    private string Network()
    {
        if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer net || Multiplayer.IsServer()) return "sin red";
        double ping = net.GetPeer(1)?.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime) ?? 0;
        return $"ping {ping:0} ms, {View.Session.Netcode.Stats.StarvedPercent:0.0} % de huecos";
    }
}
