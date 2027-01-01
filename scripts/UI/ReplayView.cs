using Godot;
using System;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// La repetición de cómo te han eliminado: lleva el tiempo y los textos. En 3D ocupa la pantalla y la
/// dibuja Replay3D; en la vista 2D, que queda para comparar, es una ventana pequeña. Los últimos
/// instantes van más despacio. Se quita con un clic.
/// </summary>
public partial class ReplayView : CanvasLayer
{
    private const float SlowTicks = 45, SlowSpeed = 0.3f, HoldSeconds = 1.6f, Margin = 130;
    private const float BarHeight = 96, PixelsPerMeter = 32;
    private static readonly Vector2 WindowSize = new(500, 310);

    private Replay _replay;
    private Level _level;
    private WeaponData[] _weapons;
    private Texture2D _killer, _victim;
    private string _killerName;
    private float _tick, _held;
    private Label _title;
    private PanelContainer _panel;
    private Control _picture, _cinema;
    private Label _from, _cause, _knew, _skip;
    private Replay3D _stage; // null en la vista 2D

    public bool Playing => Visible;
    /// <summary>Si tapa la partida entera.</summary>
    public bool Covers => Visible && _stage != null;
    /// <summary>De 0 a 1, cuánto lleva.</summary>
    public float Progress => _tick / Replay.Ticks;

    public override void _Ready()
    {
        Visible = false;
        Control root = Ui.Root(this);
        root.MouseFilter = Control.MouseFilterEnum.Ignore;
        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(_panel);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 24);
        (_panel.GrowHorizontal, _panel.GrowVertical) = (Control.GrowDirection.Both, Control.GrowDirection.Begin);
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _panel.AddChild(column);
        _title = Ui.Label(column, "", 22, null, HorizontalAlignment.Center);
        _picture = new Control { CustomMinimumSize = WindowSize, ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        _picture.Draw += DrawPicture;
        column.AddChild(_picture);
        ProcessPriority = 7; // antes que Replay3D
        Ui.Label(column, "Clic para quitarla", 16, Ui.Muted, HorizontalAlignment.Center);
        BuildCinema(root);
    }

    /// <summary>Dos franjas, como en el cine: así se sabe que no es la partida.</summary>
    private void BuildCinema(Control root)
    {
        _cinema = Ui.Full(root, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _cinema.Draw += DrawCinema;
        HBoxContainer Bar(Control.LayoutPreset preset)
        {
            var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, BarHeight), MouseFilter = Control.MouseFilterEnum.Ignore };
            bar.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.02f, 0.02f, 0.03f, 0.94f), ContentMarginLeft = 48, ContentMarginRight = 48 });
            _cinema.AddChild(bar);
            bar.SetAnchorsAndOffsetsPreset(preset);
            if (preset == Control.LayoutPreset.BottomWide) bar.GrowVertical = Control.GrowDirection.Begin;
            HBoxContainer row = Ui.Row(bar, 24);
            row.MouseFilter = Control.MouseFilterEnum.Ignore; // el clic que la quita vale en cualquier sitio
            return row;
        }
        Label Text(HBoxContainer bar, int size, Color color, HorizontalAlignment align)
        {
            Label label = Ui.Label(bar, "", size, color, align);
            (label.SizeFlagsHorizontal, label.SizeFlagsVertical) = (Control.SizeFlags.ExpandFill, Control.SizeFlags.ShrinkCenter);
            return label;
        }
        HBoxContainer top = Bar(Control.LayoutPreset.TopWide), bottom = Bar(Control.LayoutPreset.BottomWide);
        _from = Text(top, 32, Ui.Text, HorizontalAlignment.Left);
        _skip = Text(top, 20, Ui.Muted, HorizontalAlignment.Right);
        _cause = Text(bottom, 30, Ui.Text, HorizontalAlignment.Left);
        _knew = Text(bottom, 24, Ui.Muted, HorizontalAlignment.Right);
    }

    public void Play(Replay replay, Level level, Player killer, Player victim)
    {
        if (killer == null || victim == null || replay.Killer[^1] == null || replay.Victim[^1] == null) return;
        (_replay, _level, _weapons, _tick, _held) = (replay, level, killer.Weapons.Weapons, 0, 0);
        (_killer, _victim) = (CharacterSkins.Get(killer.Skin, "gun"), CharacterSkins.Get(victim.Skin, "gun"));
        _killerName = killer.DisplayName;
        _title.Text = $"Así lo vio {_killerName}";
        Stop();
        _stage = View3D.Current?.Replay;
        (_cinema.Visible, _panel.Visible) = (_stage != null, _stage == null);
        Visible = true;
        if (_stage == null) return;
        _stage.Play(replay, level, killer, victim);
        _from.Text = $"Así te vio {_killerName}";
        _skip.Text = "Clic para quitarla";
        float meters = replay.Killer[^1].Value.Position.DistanceTo(replay.Victim[^1].Value.Position) / PixelsPerMeter;
        string by = _stage.Cause?.DisplayName ?? (replay.BlastRadius > 0 ? "Una explosión" : "");
        _cause.Text = by == "" ? $"A {meters:0} m" : $"{by}  ·  a {meters:0} m";
    }

    public void Stop()
    {
        Visible = false;
        if (IsInstanceValid(_stage)) _stage.Stop();
        _stage = null;
    }

    public override void _ExitTree() => Stop();

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (!IsInstanceValid(_level)) { Stop(); return; }
        // Frena poco a poco, no de golpe.
        float speed = Mathf.Lerp(1, SlowSpeed, Mathf.SmoothStep(Replay.Ticks - SlowTicks - 12, Replay.Ticks - SlowTicks + 12, _tick));
        _tick = Mathf.Min(Replay.Ticks, _tick + (float)delta * Engine.PhysicsTicksPerSecond * speed);
        if (_tick >= Replay.Ticks && (_held += (float)delta) > HoldSeconds) { Stop(); return; }
        if (_stage == null) { _picture.QueueRedraw(); return; }
        (_stage.Tick, _stage.After) = (_tick, _held);
        bool seen = _stage.Seen > 0.5f;
        _knew.Text = seen ? "Te está viendo" : "No te ve";
        _knew.Modulate = seen ? Ui.Danger : Colors.White;
        _cinema.QueueRedraw();
    }

    /// <summary>Quién es cada uno, y por dónde va.</summary>
    private void DrawCinema()
    {
        if (_stage == null) return;
        Vector2 size = _cinema.Size;
        _cinema.DrawRect(new Rect2(0, size.Y - BarHeight - 4, size.X, 4), new Color(1, 1, 1, 0.14f));
        _cinema.DrawRect(new Rect2(0, size.Y - BarHeight - 4, size.X * Progress, 4), Ui.Danger);
        foreach (var (at, text, color) in new[] { (_stage.KillerAt, _killerName, Ui.Rival), (_stage.VictimAt, "Tú", Ui.Good) })
        {
            bool fallen = text == "Tú" && _tick >= Replay.Ticks;
            Vector2 place = _stage.View.OnScreen(at, fallen ? 30 : 112) + new Vector2(-200, 0);
            _cinema.DrawStringOutline(Ui.Heavy, place, text, HorizontalAlignment.Center, 400, 24, 8, new Color(0, 0, 0, 0.85f));
            _cinema.DrawString(Ui.Heavy, place, text, HorizontalAlignment.Center, 400, 24, color);
        }
        // Entra desde negro, que el cambio de sitio no sea un salto.
        float black = 1 - Mathf.Min(1, _tick / 14);
        if (black > 0) _cinema.DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, black));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Visible && _tick > 10 && @event is InputEventMouseButton { Pressed: true }) Stop();
    }

    private void DrawPicture()
    {
        if (_replay == null || !IsInstanceValid(_level)) return;
        // Un encuadre fijo en el que caben los dos al final: si se moviera, costaría seguirlo.
        (Vector2 Position, float Rotation) killerEnd = _replay.Killer[^1].Value, victimEnd = _replay.Victim[^1].Value;
        Rect2 frame = new Rect2(killerEnd.Position, Vector2.Zero).Expand(victimEnd.Position).Grow(Margin);
        float scale = Mathf.Min(1.1f, Mathf.Min(WindowSize.X / frame.Size.X, WindowSize.Y / frame.Size.Y));
        _picture.DrawRect(new Rect2(Vector2.Zero, WindowSize), new Color("a87b4f"));
        Vector2 origin = WindowSize / 2 - frame.GetCenter() * scale;
        void Base() => _picture.DrawSetTransform(origin, 0, Vector2.One * scale);
        Base();
        foreach (Rect2 wall in _level.Visibility.Walls) _picture.DrawRect(wall, new Color("39404a"));
        foreach (ReplayBarrel b in _replay.Barrels.Where(b => _tick < b.Gone)) _picture.DrawCircle(b.Position, Barrel.Size / 2, new Color("c4392f"));

        var killer = Replay.At(_replay.Killer, _tick);
        var victim = Replay.At(_replay.Victim, _tick);
        foreach (ReplayShot shot in _replay.Shots.Where(s => _tick >= s.Tick)) DrawShot(shot);
        Body(_victim, victim, Ui.Good);
        Body(_killer, killer, Ui.Danger);
        Base();
        // Encima de los dos, pero que se adivinen: aquí se enseña lo que no dejaba ver.
        foreach (ReplaySmoke s in _replay.Smokes)
            if (Smoke.RadiusAfter(_tick - s.Popped) is > 0 and var radius)
            {
                _picture.DrawCircle(s.Position, radius, new Color(0.8f, 0.83f, 0.87f, 0.6f));
                _picture.DrawArc(s.Position, radius, 0, Mathf.Tau, 48, new Color(1, 1, 1, 0.9f), 4);
            }
        if (_tick >= Replay.Ticks)
        {
            if (_replay.BlastRadius > 0) _picture.DrawArc(_replay.BlastAt, _replay.BlastRadius, 0, Mathf.Tau, 48, Ui.Accent, 5);
            Vector2 at = victimEnd.Position;
            foreach (int side in new[] { -1, 1 }) _picture.DrawLine(at + new Vector2(-22 * side, -22), at + new Vector2(22 * side, 22), Ui.Danger, 7);
        }
        // El color del aro no basta: se dice quién es cada uno.
        Name(_killerName, killer);
        Name("Tú", victim);

        void Body(Texture2D texture, (Vector2 Position, float Rotation)? at, Color color)
        {
            if (at is not { } a) return;
            Base();
            _picture.DrawArc(a.Position, 30, 0, Mathf.Tau, 32, color, 4);
            _picture.DrawSetTransform(origin + a.Position * scale, a.Rotation, Vector2.One * scale);
            _picture.DrawTexture(texture, -texture.GetSize() / 2);
        }

        void Name(string text, (Vector2 Position, float Rotation)? at)
        {
            if (at is not { } a) return;
            _picture.DrawSetTransform(Vector2.Zero);
            Vector2 position = origin + a.Position * scale + new Vector2(-100, -36 * scale - 4);
            _picture.DrawStringOutline(ThemeDB.FallbackFont, position, text, HorizontalAlignment.Center, 200, 16, 6, new Color(0, 0, 0, 0.85f));
            _picture.DrawString(ThemeDB.FallbackFont, position, text, HorizontalAlignment.Center, 200, 16, Ui.Text);
        }
    }

    private void DrawShot(ReplayShot shot)
    {
        WeaponData weapon = _weapons[Mathf.Min(shot.Weapon, _weapons.Length - 1)];
        float age = (_tick - shot.Tick) / Engine.PhysicsTicksPerSecond;
        if (age > weapon.LifetimeTicks / (float)Engine.PhysicsTicksPerSecond) return;
        Vector2 direction = Vector2.FromAngle(shot.Angle), at = shot.Position + direction * weapon.BulletSpeed * age;
        if (!_level.Visibility.LineOfSight(shot.Position, at)) return;
        // Se queda en quien la recibe.
        var other = Replay.At(shot.ByKiller ? _replay.Victim : _replay.Killer, _tick);
        if (other is { } o && Geometry2D.GetClosestPointToSegment(o.Position, shot.Position, at).DistanceTo(o.Position) < ProjectileSystem.PlayerRadius && at.DistanceTo(shot.Position) > o.Position.DistanceTo(shot.Position)) return;
        _picture.DrawLine(at - direction * Mathf.Min(34, weapon.BulletSpeed * age), at, new Color("ffe65a"), 6);
    }
}
