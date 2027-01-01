using Godot;
using System;
using System.Linq;
using ZombieBox.Netcode;

/// <summary>
/// La repetición de cómo te han eliminado, en una ventana pequeña y sin niebla. La partida sigue
/// viéndose detrás. Los últimos instantes van más despacio. Se quita con un clic.
/// </summary>
public partial class ReplayView : CanvasLayer
{
    private const float SlowTicks = 40, SlowSpeed = 0.45f, HoldSeconds = 1.2f, Margin = 130;
    private static readonly Vector2 WindowSize = new(500, 310);

    private Replay _replay;
    private Level _level;
    private WeaponData[] _weapons;
    private Texture2D _killer, _victim;
    private string _killerName;
    private float _tick, _held;
    private Label _title;
    private PanelContainer _panel;
    private Control _picture;

    public bool Playing => Visible;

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
        Ui.Label(column, "Clic para quitarla", 16, Ui.Muted, HorizontalAlignment.Center);
    }

    public void Play(Replay replay, Level level, Player killer, Player victim)
    {
        if (killer == null || victim == null || replay.Killer[^1] == null || replay.Victim[^1] == null) return;
        (_replay, _level, _weapons, _tick, _held) = (replay, level, killer.Weapons.Weapons, 0, 0);
        (_killer, _victim) = (CharacterSkins.Get(killer.Skin, "gun"), CharacterSkins.Get(victim.Skin, "gun"));
        _killerName = killer.DisplayName;
        _title.Text = $"Así lo vio {_killerName}";
        Visible = true;
    }

    public void Stop() => Visible = false;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (!IsInstanceValid(_level)) { Stop(); return; }
        float speed = _tick > Replay.Ticks - SlowTicks ? SlowSpeed : 1;
        _tick = Mathf.Min(Replay.Ticks, _tick + (float)delta * Engine.PhysicsTicksPerSecond * speed);
        if (_tick >= Replay.Ticks && (_held += (float)delta) > HoldSeconds) Stop();
        _picture.QueueRedraw();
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
