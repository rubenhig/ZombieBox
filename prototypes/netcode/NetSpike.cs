using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Prototipo desechable de netcode (issue #48). No reutilizar tal cual.
/// Inputs por tick con redundancia, predicción, interpolación y compensación de lag
/// para proyectiles, todo con mensajes propios sobre ENet.
/// </summary>
public partial class NetSpike : Node2D
{
    const float Speed = 300, BulletSpeed = 900, Radius = 20, Dt = 1f / 60f;
    const int InputRedundancy = 8, History = 256, BulletLife = 90, FireEvery = 8;
    string _shot; bool _shotDone;
    static readonly Rect2 Wall = new(860, 340, 200, 400);
    static readonly Rect2 Arena = new(200, 100, 1520, 880);

    struct Cmd { public int Tick; public Vector2 Move; public float Aim; public bool Fire; public int ViewTick; }
    struct Bullet { public int Owner, ShotTick, Born, Rewind; public Vector2 Pos, Dir; }
    class Actor
    {
        public CharacterBody2D Body; public float Aim;
        public readonly Dictionary<int, Cmd> Cmds = new();
        public readonly Vector2[] Pos = new Vector2[History]; public readonly int[] PosTick = Enumerable.Repeat(-1, History).ToArray();
        public Cmd Last; public int NewestCmd = -1, LastShot = -100, Missing, Applied;
        public void Record(int t, Vector2 p) { Pos[t % History] = p; PosTick[t % History] = t; }
        public bool At(int t, out Vector2 p) { p = default; if (t < 0 || PosTick[t % History] != t) return false; p = Pos[t % History]; return true; }
    }
    class Packet { public double Due; public long To; public byte[] Data; public MultiplayerPeer.TransferModeEnum Mode; }

    bool _server, _bot, _started; string _decay = "const"; int _port = 7801, _interp = 4, _cap = 12, _me;
    double _oneWay, _jitter, _loss, _seconds = 30, _clock;
    readonly Random _rng = new();
    readonly List<Packet> _out = new();
    // Los paquetes llegan fuera del frame de física. Resimular ahí hace que MoveAndSlide use el
    // delta de render y avance de menos, así que se guardan y se procesan dentro del tick.
    readonly Queue<(long, byte[])> _in = new();
    readonly Dictionary<int, Actor> _actors = new();
    readonly List<Bullet> _bullets = new();
    SceneMultiplayer _net;

    int _tick, _latestServer = -1, _renderTick = -1, _margin, _adjusts;
    readonly Dictionary<int, bool> _seenHit = new(); readonly HashSet<int> _confirmed = new();
    Vector2 _botDir; int _botUntil;
    int _snaps, _corrections, _hits; double _errSum, _errMax, _remoteJump, _victimSum, _victimMax, _rewindSum; int _remoteFrames, _starved, _fired, _capped; long _bytesOut;

    public override void _Ready()
    {
        var a = OS.GetCmdlineUserArgs(); var ci = System.Globalization.CultureInfo.InvariantCulture;
        string Get(string k, string d) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
        _server = Get("--role", "client") == "server"; _bot = Array.IndexOf(a, "--bot") >= 0;
        _oneWay = double.Parse(Get("--rtt", "0"), ci) / 2000; _jitter = double.Parse(Get("--jitter", "0"), ci) / 1000; _loss = double.Parse(Get("--loss", "0"), ci);
        _seconds = double.Parse(Get("--seconds", "30"), ci); _decay = Get("--rewind", "const"); _interp = int.Parse(Get("--interp", "4")); _cap = int.Parse(Get("--cap", "12")); _port = int.Parse(Get("--port", "7801"));
        _shot = Get("--screenshot", "");
        AddWall(Wall);
        AddWall(new Rect2(Arena.Position - new Vector2(50, 50), new Vector2(Arena.Size.X + 100, 50))); AddWall(new Rect2(Arena.Position.X - 50, Arena.End.Y, Arena.Size.X + 100, 50));
        AddWall(new Rect2(Arena.Position - new Vector2(50, 0), new Vector2(50, Arena.Size.Y))); AddWall(new Rect2(Arena.End.X, Arena.Position.Y, 50, Arena.Size.Y));
        _net = (SceneMultiplayer)Multiplayer; _net.PeerPacket += (from, data) => _in.Enqueue((from, data));
        var peer = new ENetMultiplayerPeer();
        var err = _server ? peer.CreateServer(_port, 8) : peer.CreateClient(Get("--host", "127.0.0.1"), _port);
        if (err != Error.Ok) { GD.PrintErr($"ERROR red {err}"); GetTree().Quit(1); return; }
        _net.MultiplayerPeer = peer;
        if (_server) { _net.PeerConnected += id => { var s = _actors.Count; Spawn((int)id, new Vector2(350 + 250 * s, 300 + 120 * s)); }; _net.PeerDisconnected += id => Remove((int)id); }
        else _net.ConnectedToServer += () => _me = _net.GetUniqueId();
    }

    void AddWall(Rect2 r)
    {
        var b = new StaticBody2D { Position = r.GetCenter(), CollisionLayer = 1 };
        b.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = r.Size } }); AddChild(b);
    }
    Actor Spawn(int id, Vector2 p)
    {
        var body = new CharacterBody2D { Position = p, CollisionLayer = 2, CollisionMask = 1, MotionMode = CharacterBody2D.MotionModeEnum.Floating };
        body.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } }); AddChild(body);
        return _actors[id] = new Actor { Body = body };
    }
    void Remove(int id) { if (_actors.Remove(id, out var x)) x.Body.QueueFree(); }

    // --- Red simulada ---
    void Send(long to, byte[] d, bool reliable)
    {
        _bytesOut += d.Length;
        if (!reliable && _rng.NextDouble() < _loss) return;
        _out.Add(new Packet { Due = _clock + _oneWay + (_rng.NextDouble() * 2 - 1) * _jitter, To = to, Data = d, Mode = reliable ? MultiplayerPeer.TransferModeEnum.Reliable : MultiplayerPeer.TransferModeEnum.Unreliable });
    }
    void Flush()
    {
        for (int i = 0; i < _out.Count;)
        {
            if (_out[i].Due > _clock) { i++; continue; }
            var p = _out[i]; _out.RemoveAt(i);
            if (_server ? _actors.ContainsKey((int)p.To) : _me != 0) _net.SendBytes(p.Data, (int)p.To, p.Mode, 0);
        }
    }
    void OnPacket(long from, byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        byte kind = r.ReadByte();
        if (_server && kind == 1 && _actors.TryGetValue((int)from, out var a))
        {
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                var c = new Cmd { Tick = r.ReadInt32(), Move = new Vector2(r.ReadSByte() / 127f, r.ReadSByte() / 127f), Aim = r.ReadSingle(), Fire = r.ReadBoolean(), ViewTick = r.ReadInt32() };
                a.NewestCmd = Math.Max(a.NewestCmd, c.Tick);
                if (c.Tick > _tick && c.Tick < _tick + 120) a.Cmds[c.Tick] = c;
            }
        }
        else if (!_server && kind == 2) OnSnapshot(r);
        else if (!_server && kind == 3) { int owner = r.ReadInt32(), shot = r.ReadInt32(); if (owner == _me) _confirmed.Add(shot); }
    }

    public override void _PhysicsProcess(double delta)
    {
        _clock += delta;
        while (_in.TryDequeue(out var m)) OnPacket(m.Item1, m.Item2);
        if (_server) ServerTick(); else ClientFrame();
        Flush(); QueueRedraw();
        if (_shot != "" && !_shotDone && _clock > 5) { _shotDone = true; GetViewport().GetTexture().GetImage().SavePng(_shot); }
        if (_clock > _seconds) { Report(); GetTree().Quit(); }
    }

    static void Move(CharacterBody2D b, Vector2 m) { b.Velocity = m.LimitLength(1) * Speed; b.MoveAndSlide(); }

    // --- Servidor ---
    void ServerTick()
    {
        _tick++;
        foreach (var (id, a) in _actors)
        {
            if (a.Cmds.Remove(_tick, out var c)) { a.Last = c; a.Applied++; }
            else { if (a.NewestCmd > 0) a.Missing++; a.Last.Fire = false; }
            a.Aim = a.Last.Aim; Move(a.Body, a.Last.Move); a.Record(_tick, a.Body.Position);
            if (a.Last.Fire && _tick - a.LastShot >= FireEvery)
            {
                a.LastShot = _tick; int want = Math.Max(0, _tick - a.Last.ViewTick); if (want > _cap) _capped++;
                _fired++; _rewindSum += want;
                _bullets.Add(new Bullet { Owner = id, ShotTick = _tick, Born = _tick, Rewind = Math.Min(want, _cap), Pos = a.Body.Position, Dir = Vector2.FromAngle(a.Aim) });
            }
        }
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            var b = _bullets[i]; int age = _tick - b.Born; int rew = _decay == "decay" ? Math.Max(0, b.Rewind - age / 2) : b.Rewind;
            bool dead = !Step(ref b, out var from);
            foreach (var (id, a) in _actors)
                if (!dead && id != b.Owner && a.At(_tick - rew, out var p) && Hits(from, b.Pos, p))
                {
                    dead = true; _hits++; double off = p.DistanceTo(a.Body.Position); _victimSum += off; _victimMax = Math.Max(_victimMax, off);
                    using var ms = new MemoryStream(); using var w = new BinaryWriter(ms); w.Write((byte)3); w.Write(b.Owner); w.Write(b.ShotTick);
                    foreach (var t in _actors.Keys) Send(t, ms.ToArray(), true);
                }
            if (dead || age > BulletLife) _bullets.RemoveAt(i); else _bullets[i] = b;
        }
        foreach (var (to, me) in _actors)
        {
            using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
            w.Write((byte)2); w.Write(_tick); w.Write((sbyte)Math.Clamp(me.NewestCmd - _tick, -100, 100)); w.Write((byte)_actors.Count);
            foreach (var (id, a) in _actors) { w.Write(id); w.Write(a.Body.Position.X); w.Write(a.Body.Position.Y); w.Write(a.Aim); }
            Send(to, ms.ToArray(), false);
        }
    }

    /// <summary>Avanza una bala un tick. Devuelve false si choca con una pared.</summary>
    static bool Step(ref Bullet b, out Vector2 from)
    {
        from = b.Pos; b.Pos += b.Dir * BulletSpeed * Dt;
        return Arena.HasPoint(b.Pos) && !Wall.HasPoint(b.Pos);
    }
    static bool Hits(Vector2 a, Vector2 b, Vector2 c) => Geometry2D.GetClosestPointToSegment(c, a, b).DistanceTo(c) <= Radius;

    // --- Cliente ---
    void OnSnapshot(BinaryReader r)
    {
        int t = r.ReadInt32(); if (t <= _latestServer) return;
        _latestServer = t; _margin = r.ReadSByte(); int n = r.ReadByte(); _snaps++;
        var seen = new HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            int id = r.ReadInt32(); var p = new Vector2(r.ReadSingle(), r.ReadSingle()); float aim = r.ReadSingle(); seen.Add(id);
            if (!_actors.TryGetValue(id, out var a)) a = Spawn(id, p);
            if (id != _me) { a.Record(t, p); a.Aim = aim; continue; }
            if (!_started) { _started = true; _tick = t + (int)Math.Ceiling(_oneWay * 2 * 60) + 3; a.Body.Position = p; continue; }
            if (!a.At(t, out var mine)) continue;
            double e = mine.DistanceTo(p); if (e <= 0.5) continue;
            if (_corrections < 6) GD.Print(FormattableString.Invariant($"TRACE t={t} local={_tick} e={e:F2} mine={mine} server={p} cmd={(a.Cmds.TryGetValue(t, out var q) ? q.Move : default)}"));
            _corrections++; _errSum += e; _errMax = Math.Max(_errMax, e);
            a.Body.Position = p; a.Record(t, p);
            for (int k = t + 1; k <= _tick; k++) if (a.Cmds.TryGetValue(k, out var c)) { Move(a.Body, c.Move); a.Record(k, a.Body.Position); }
        }
        foreach (var id in _actors.Keys.Where(k => !seen.Contains(k)).ToList()) Remove(id);
    }

    void ClientFrame()
    {
        if (!_started || !_actors.TryGetValue(_me, out var me)) return;
        // Reloj de los rivales: avanza un tick por frame y se corrige poco a poco.
        int want = _latestServer - _interp;
        if (_renderTick < 0 || Math.Abs(want - _renderTick) > 20) _renderTick = want;
        else if (_clock % 0.5 < Dt && want != _renderTick) _renderTick += 1 + Math.Sign(want - _renderTick); else _renderTick++;
        foreach (var (id, a) in _actors)
        {
            if (id == _me) continue;
            var before = a.Body.Position; _remoteFrames++;
            if (Sample(a, _renderTick, out var p)) { a.Body.Position = p; _remoteJump = Math.Max(_remoteJump, before.DistanceTo(p) * (_remoteFrames > 120 ? 1 : 0)); } else _starved++;
        }
        // Reloj propio: el servidor informa de cuánto margen llegan los inputs.
        int steps = 1; if (_clock % 0.5 < Dt && _snaps > 30) { if (_margin < 2) steps = 2; else if (_margin > 5) steps = 0; if (steps != 1) _adjusts++; }
        for (int s = 0; s < steps; s++) ClientTick(me);
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            var b = _bullets[i]; bool dead = !Step(ref b, out var from);
            foreach (var (id, a) in _actors) if (!dead && id != _me && Hits(from, b.Pos, a.Body.Position)) { dead = true; _seenHit[b.ShotTick] = true; }
            if (dead || _tick - b.Born > BulletLife) _bullets.RemoveAt(i); else _bullets[i] = b;
        }
    }

    static bool Sample(Actor a, int t, out Vector2 p)
    {
        if (a.At(t, out p)) return true;
        for (int lo = 1; lo < 12; lo++) if (a.At(t - lo, out var x)) for (int hi = 1; hi < 12; hi++) if (a.At(t + hi, out var y)) { p = x.Lerp(y, lo / (float)(lo + hi)); return true; }
        return false;
    }

    void ClientTick(Actor me)
    {
        _tick++;
        var c = _bot ? BotCmd(me) : HumanCmd(me); c.Tick = _tick; c.ViewTick = _renderTick;
        c.Move = new Vector2((sbyte)(c.Move.X * 127) / 127f, (sbyte)(c.Move.Y * 127) / 127f); // igual que lo verá el servidor
        me.Cmds[_tick] = c; me.Cmds.Remove(_tick - History); me.Aim = c.Aim;
        Move(me.Body, c.Move); me.Record(_tick, me.Body.Position);
        if (c.Fire) { _seenHit[_tick] = false; me.LastShot = _tick; _bullets.Add(new Bullet { ShotTick = _tick, Born = _tick, Pos = me.Body.Position, Dir = Vector2.FromAngle(c.Aim) }); }
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        int from = Enumerable.Range(0, InputRedundancy).Count(k => me.Cmds.ContainsKey(_tick - k)); w.Write((byte)1); w.Write((byte)from);
        for (int k = 0; k < InputRedundancy; k++) if (me.Cmds.TryGetValue(_tick - k, out var o)) { w.Write(o.Tick); w.Write((sbyte)MathF.Round(o.Move.X * 127)); w.Write((sbyte)MathF.Round(o.Move.Y * 127)); w.Write(o.Aim); w.Write(o.Fire); w.Write(o.ViewTick); }
        Send(1, ms.ToArray(), false);
    }

    Cmd HumanCmd(Actor me) => new() { Move = Input.GetVector("move_left", "move_right", "move_up", "move_down"), Aim = (GetGlobalMousePosition() - me.Body.Position).Angle(), Fire = Input.IsActionPressed("shoot") && _tick - me.LastShot >= FireEvery };
    Cmd BotCmd(Actor me)
    {
        if (_tick >= _botUntil) { _botDir = Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau)); _botUntil = _tick + _rng.Next(12, 45); }
        var c = new Cmd { Move = _botDir }; var foe = _actors.Where(k => k.Key != _me).Select(k => k.Value).FirstOrDefault(); if (foe == null) return c;
        // Pelea a media distancia: se acerca si está lejos y se separa si está encima.
        float d = foe.Body.Position.DistanceTo(me.Body.Position); var dir = (foe.Body.Position - me.Body.Position).Normalized();
        c.Move = (_botDir + dir * (d > 420 ? 0.9f : d < 200 ? -0.9f : 0)).LimitLength(1);
        // Apunta anticipando la velocidad que ve en pantalla.
        Vector2 v = Vector2.Zero; if (Sample(foe, _renderTick, out var p1) && Sample(foe, _renderTick - 4, out var p0)) v = (p1 - p0) / 4 * 60;
        var to = foe.Body.Position + v * (foe.Body.Position.DistanceTo(me.Body.Position) / BulletSpeed) - me.Body.Position;
        c.Aim = to.Angle(); c.Fire = _tick - me.LastShot >= FireEvery; return c;
    }

    void Report()
    {
        GD.Print(FormattableString.Invariant($"RESULT config server={_server} rtt={_oneWay * 2000} jitter={_jitter * 1000} loss={_loss} cap={_cap} rewind={_decay} interp={_interp}"));
        if (_server)
        {
            foreach (var (id, a) in _actors) GD.Print($"RESULT server player={id} applied={a.Applied} missing={a.Missing}");
            GD.Print(FormattableString.Invariant($"RESULT server fired={_fired} hits={_hits} viewDelayAvg={_rewindSum / Math.Max(1, _fired):F1}t capped={_capped} victimOffsetAvg={_victimSum / Math.Max(1, _hits):F1}px max={_victimMax:F1}px kbps={_bytesOut * 8 / 1000.0 / _clock:F0}"));
            return;
        }
        // Se ignoran los disparos recientes: su confirmación puede no haber llegado.
        var shots = _seenHit.Where(k => k.Key < _tick - 150).ToList(); int seen = shots.Count(k => k.Value), both = shots.Count(k => k.Value && _confirmed.Contains(k.Key)), ghost = shots.Count(k => !k.Value && _confirmed.Contains(k.Key));
        GD.Print(FormattableString.Invariant($"RESULT client shots={shots.Count} seenHits={seen} confirmed={both} ({100.0 * both / Math.Max(1, seen):F1}%) unseenHits={ghost} | snaps={_snaps} corrections={_corrections} ({100.0 * _corrections / Math.Max(1, _snaps):F2}%) errAvg={_errSum / Math.Max(1, _corrections):F1}px max={_errMax:F1}px | remote starved={100.0 * _starved / Math.Max(1, _remoteFrames):F2}% maxStep={_remoteJump:F1}px | lead={_tick - _latestServer}t margin={_margin} adjusts={_adjusts}"));
    }

    public override void _Draw()
    {
        DrawRect(Arena, new Color(0.2f, 0.22f, 0.25f)); DrawRect(Wall, new Color(0.55f, 0.55f, 0.6f));
        foreach (var (id, a) in _actors) { DrawCircle(a.Body.Position, Radius, id == _me ? Colors.DeepSkyBlue : Colors.OrangeRed); DrawLine(a.Body.Position, a.Body.Position + Vector2.FromAngle(a.Aim) * 34, Colors.White, 4); }
        foreach (var b in _bullets) DrawCircle(b.Pos, 5, Colors.Yellow);
    }
}
