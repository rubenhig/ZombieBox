using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>Un disparo de la repetición. El tick cuenta desde el principio de esta.</summary>
    public readonly record struct ReplayShot(int Tick, bool ByKiller, Vector2 Position, float Angle, int Weapon);
    /// <summary>Bidón que había, hasta qué tick.</summary>
    public readonly record struct ReplayBarrel(Vector2 Position, int Gone);
    /// <summary>Humo que había y cuándo se abrió, que pudo ser antes de que empiece.</summary>
    /// <param name="Cleared">Cuándo lo empezó a deshacer una cegadora.</param>
    public readonly record struct ReplaySmoke(Vector2 Position, int Popped, int Cleared = Smoke.Never)
    {
        public float RadiusAt(float tick) => new Smoke { PopTick = Popped, ClearedTick = Cleared }.RadiusAt(tick);
    }

    /// <summary>
    /// Los últimos segundos de quien ha caído y de quien lo eliminó, tal como los vio este: la víctima
    /// va con el retraso con el que él la veía, que es también con el que el servidor juzgó sus balas.
    /// </summary>
    public class Replay
    {
        public const int Ticks = 150, Step = 3, Samples = Ticks / Step + 1;

        public int KillerId, VictimId;
        /// <summary>Servidor: con cuántos ticks de retraso veía quien lo eliminó.</summary>
        public int Delay;
        /// <summary>Posición y giro cada Step ticks. Sin posición si aún no estaba en la partida.</summary>
        public readonly (Vector2 Position, float Rotation)?[] Killer = new (Vector2, float)?[Samples], Victim = new (Vector2, float)?[Samples];
        public readonly List<ReplayShot> Shots = new();
        public readonly List<ReplayBarrel> Barrels = new();
        public readonly List<ReplaySmoke> Smokes = new();
        /// <summary>Si lo mató una explosión, dónde y de qué radio.</summary>
        public Vector2 BlastAt;
        public float BlastRadius;

        /// <summary>Dónde estaba en un tick, que puede no ser entero.</summary>
        public static (Vector2 Position, float Rotation)? At((Vector2 Position, float Rotation)?[] track, float tick)
        {
            float at = Mathf.Clamp(tick / Step, 0, Samples - 1);
            int i = Math.Min((int)at, Samples - 2);
            if (track[i] is not { } a || track[i + 1] is not { } b) return track[i + 1];
            return (a.Position.Lerp(b.Position, at - i), Mathf.LerpAngle(a.Rotation, b.Rotation, at - i));
        }

        public void Write(BinaryWriter w)
        {
            w.Write(KillerId);
            w.Write(VictimId);
            foreach (var track in new[] { Killer, Victim })
                foreach (var sample in track)
                {
                    w.Write(sample != null);
                    if (sample is not { } s) continue;
                    WritePoint(w, s.Position);
                    w.Write(PackAngle(s.Rotation));
                }
            w.Write((byte)Math.Min(255, Shots.Count));
            foreach (ReplayShot s in Shots.TakeLast(255))
            {
                w.Write((byte)s.Tick);
                w.Write((byte)(s.Weapon | (s.ByKiller ? 128 : 0)));
                WritePoint(w, s.Position);
                w.Write(PackAngle(s.Angle));
            }
            w.Write((byte)Barrels.Count);
            foreach (ReplayBarrel b in Barrels)
            {
                WritePoint(w, b.Position);
                w.Write((byte)b.Gone);
            }
            w.Write((byte)Smokes.Count);
            foreach (ReplaySmoke s in Smokes)
            {
                WritePoint(w, s.Position);
                w.Write((short)s.Popped);
                w.Write(s.Cleared);
            }
            WritePoint(w, BlastAt);
            w.Write((short)BlastRadius);
        }

        public static Replay Read(BinaryReader r)
        {
            var replay = new Replay { KillerId = r.ReadInt32(), VictimId = r.ReadInt32() };
            foreach (var track in new[] { replay.Killer, replay.Victim })
                for (int i = 0; i < Samples; i++)
                    if (r.ReadBoolean()) track[i] = (ReadPoint(r), UnpackAngle(r.ReadUInt16()));
            for (int n = r.ReadByte(); n > 0; n--)
            {
                int tick = r.ReadByte(), weapon = r.ReadByte();
                replay.Shots.Add(new ReplayShot(tick, (weapon & 128) != 0, ReadPoint(r), UnpackAngle(r.ReadUInt16()), weapon & 127));
            }
            for (int n = r.ReadByte(); n > 0; n--) replay.Barrels.Add(new ReplayBarrel(ReadPoint(r), r.ReadByte()));
            for (int n = r.ReadByte(); n > 0; n--) replay.Smokes.Add(new ReplaySmoke(ReadPoint(r), r.ReadInt16(), r.ReadInt32()));
            (replay.BlastAt, replay.BlastRadius) = (ReadPoint(r), r.ReadInt16());
            return replay;
        }

        private static void WritePoint(BinaryWriter w, Vector2 p)
        {
            w.Write((short)Mathf.RoundToInt(p.X));
            w.Write((short)Mathf.RoundToInt(p.Y));
        }
        private static Vector2 ReadPoint(BinaryReader r) => new(r.ReadInt16(), r.ReadInt16());
        private static ushort PackAngle(float angle) => (ushort)Mathf.RoundToInt(Mathf.PosMod(angle, Mathf.Tau) / Mathf.Tau * 65535);
        private static float UnpackAngle(ushort packed) => packed / 65535f * Mathf.Tau;
    }

    /// <summary>Servidor: recuerda lo justo para montar una repetición.</summary>
    public class ReplayRecorder
    {
        private readonly Dictionary<int, CircularBuffer<(Vector2 Position, float Rotation)>> _tracks = new();
        private readonly Queue<(int Tick, int Shooter, Vector2 Position, float Angle, int Weapon)> _shots = new();
        private readonly Dictionary<int, int> _delays = new();

        public void Clear()
        {
            _tracks.Clear();
            _shots.Clear();
            _delays.Clear();
        }

        public void Record(int tick, int id, Vector2 position, float rotation)
        {
            if (!_tracks.TryGetValue(id, out var track)) _tracks[id] = track = new(256);
            track.Add((uint)tick, (position, rotation));
        }

        /// <summary>Dónde estaba alguien en un tick reciente, o null si no estaba vivo.</summary>
        public (Vector2 Position, float Rotation)? At(int tick, int id) => tick >= 0 && _tracks.TryGetValue(id, out var track) && track.TryGet((uint)tick, out var at) ? at : null;

        /// <param name="viewDelay">Con cuántos ticks de retraso veía a los demás al disparar.</param>
        public void RecordShot(int tick, int shooter, Vector2 position, float angle, int weapon, int viewDelay)
        {
            _shots.Enqueue((tick, shooter, position, angle, weapon));
            _delays[shooter] = viewDelay;
            while (_shots.Count > 0 && _shots.Peek().Tick < tick - 256) _shots.Dequeue();
        }

        public Replay Build(int tick, int killer, int victim)
        {
            int delay = Math.Clamp(_delays.GetValueOrDefault(killer), 0, ProjectileSystem.MaxRewindTicks), start = tick - Replay.Ticks;
            var replay = new Replay { KillerId = killer, VictimId = victim, Delay = delay };
            for (int i = 0; i < Replay.Samples; i++)
            {
                int at = start + i * Replay.Step;
                if (_tracks.TryGetValue(killer, out var k) && at >= 0 && k.TryGet((uint)at, out var a)) replay.Killer[i] = a;
                if (_tracks.TryGetValue(victim, out var v) && at - delay >= 0 && v.TryGet((uint)(at - delay), out var b)) replay.Victim[i] = b;
            }
            foreach (var s in _shots)
            {
                int at = s.Tick - start + (s.Shooter == victim ? delay : 0);
                if ((s.Shooter == killer || s.Shooter == victim) && at is >= 0 and <= Replay.Ticks) replay.Shots.Add(new ReplayShot(at, s.Shooter == killer, s.Position, s.Angle, s.Weapon));
            }
            return replay;
        }
    }
}
