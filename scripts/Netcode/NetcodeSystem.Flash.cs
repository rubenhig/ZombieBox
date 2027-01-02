using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ZombieBox.Netcode
{
    /// <summary>La cegadora por la red: a quién se le cuenta, a quién ciega y qué recibe un cegado.</summary>
    public partial class NetcodeSystem
    {
        private FlashSystem Flashes => Gadgets.Flashes;

        /// <summary>Servidor: un cegado solo ve con sus propios ojos; lo de sus compañeros no le llega.</summary>
        private bool IsBlind(Player p) => Sight.Blind.IsBlind(p.PeerId, Tick);

        /// <summary>Servidor: antes de decidir qué se envía en este tick, para que quien quede cegado ya no lo reciba.</summary>
        private void TickFlashes()
        {
            var alive = _players.GetChildren().OfType<Player>().Where(p => p.IsAlive && !p.IsQueuedForDeletion()).ToList();
            foreach (Player p in alive) Flashes.Watch(p.PeerId, Tick, p.Position, p.Rotation);
            Flashes.Forget(Tick);
            Sight.Blind.Forget(Tick);
            // Se anuncia al caer, medio segundo antes: así todos lo deshacen en el mismo tick.
            foreach (Flash f in Flashes.All.Where(f => f.LandTick == Tick))
                foreach (Smoke s in f.Drowning(Sight.Smokes).ToList())
                {
                    if (s.ClearedTick <= f.PopTick) continue;
                    s.ClearedTick = f.PopTick;
                    Flashes.SmokesCleared++;
                    foreach (int peer in s.KnownBy) TellCleared(peer, s);
                }
            foreach (Flash f in Flashes.All.Where(f => f.PopTick == Tick))
            {
                if (!f.Drowning(Sight.Smokes).Any()) Flashes.CamerasBlinded += Cameras.Field.Blind(f.Position, Flash.Radius, Sight, Tick);
                int rivals = 0;
                foreach (Player p in alive.Where(p => !f.Spares(p.PeerId, p.Team) && Flashes.Blinds(f, p.PeerId)))
                {
                    Sight.Blind.Set(p.PeerId, Tick, Tick + Flash.BlindTicks);
                    Flashes.BlindedCount++;
                    if (p.PeerId != f.Owner) rivals++;
                }
                TellStruck(f.Owner, HitKind.Blind, rivals);
            }
        }

        /// <summary>Justo antes del snapshot, como las cámaras: solo cuentan los ojos que van en él.</summary>
        private void TellFlashes()
        {
            foreach (Flash f in Flashes.All)
            {
                if (Tick > f.PopTick) continue;
                foreach (int peer in Listeners)
                {
                    if (f.KnownBy.Contains(peer) || Watchers(peer) is not { Count: > 0 } watchers) continue;
                    // Como el humo: de quien no se sabe dónde está, solo el final de la caída.
                    bool known = KnowsThrower(peer, watchers, f.Owner);
                    if (!known && f.LandTick - Tick > GadgetRules.FallTicks) continue;
                    Vector2 at = known ? f.InFlight(Tick).Round() : GadgetRules.Falling(f.From, f.Position, f.LandTick - Tick);
                    if (Knows(peer, watchers, at, FlightBody)) TellFlash(peer, f, at, Math.Min(Tick, f.LandTick));
                    else if (Tick == f.PopTick && watchers[0].Position.DistanceTo(f.Position) < SoundSystem.OtherRange) SendNoise(peer, f.Position, StepNoiseCell, FlashNoise);
                }
            }
        }

        private void ThrowFlash(Player player, PlayerCommand command)
        {
            Flash flash = Flashes.Throw(player, command.Aim, command.Distance, Tick);
            foreach (int peer in Listeners) if (KnowsAllOf(peer, player.PeerId)) TellFlash(peer, flash, flash.From, flash.StartTick);
        }

        private void TellFlash(int peer, Flash f, Vector2 from, int start)
        {
            if (!f.KnownBy.Add(peer) || peer == Multiplayer.GetUniqueId()) return;
            Send(peer, Message.Flash, w =>
            {
                w.Write((short)f.Position.X);
                w.Write((short)f.Position.Y);
                w.Write(f.PopTick);
                w.Write((short)from.X);
                w.Write((short)from.Y);
                w.Write(start);
                w.Write((byte)(f.Owner == peer ? 2 : FindPlayer(peer) is { } p && f.Spares(peer, p.Team) ? 1 : 0));
            });
        }

        private void TellCleared(int peer, Smoke s)
        {
            if (peer == Multiplayer.GetUniqueId()) return;
            Send(peer, Message.SmokeCleared, w =>
            {
                // Dónde y cuándo se abrió: su número es al azar y puede repetirse.
                w.Write((short)s.Position.X);
                w.Write((short)s.Position.Y);
                w.Write(s.PopTick);
                w.Write(s.ClearedTick);
            });
        }

        // --- Cliente ---

        private void ReceiveFlash(BinaryReader r)
        {
            var flash = new Flash { Position = new Vector2(r.ReadInt16(), r.ReadInt16()), PopTick = r.ReadInt32(), From = new Vector2(r.ReadInt16(), r.ReadInt16()), StartTick = r.ReadInt32() };
            byte side = r.ReadByte();
            (flash.IsMine, flash.IsMates, flash.Drops) = (side == 2, side == 1, flash.LandTick - flash.StartTick <= GadgetRules.FallTicks);
            if (!flash.IsMine && flash.StartTick < flash.LandTick) _blindNews.Add((flash.StartTick, flash.From, 0, "cegadora"));
            if (side == 0 && flash.StartTick < flash.LandTick) ClaimFlight(flash.StartTick, flash.From, "cegadora");
            // Un aviso retrasado de la ronda anterior no cuenta.
            if (!flash.IsBefore(_gameState.RoundStart)) Flashes.Add(flash, Tick);
        }

        private void ReceiveCleared(BinaryReader r)
        {
            var at = new Vector2(r.ReadInt16(), r.ReadInt16());
            int opened = r.ReadInt32(), cleared = r.ReadInt32();
            foreach (Smoke s in Sight.Smokes.All.Where(s => s.PopTick == opened && s.Position == at)) s.ClearedTick = cleared;
        }

        /// <summary>Cliente: lo que dice un snapshot de si alguien está cegado, y cuánto le queda.</summary>
        private bool ReceiveBlindness(BinaryReader r, int id, int tick, byte state)
        {
            if ((state & BlindFlag) == 0)
            {
                Sight.Blind.Deny(id, tick);
                return false;
            }
            Sight.Blind.Set(id, tick, tick + r.ReadByte());
            return true;
        }

        /// <summary>
        /// Cliente: con la vista cegada no puede llegar nadie de más allá de lo cercano. Se mide aquí, aparte de
        /// Sight, para que un error en la cuenta común no se tape a sí mismo.
        /// </summary>
        private void JudgeBlind(int tick, Eyes viewer, IEnumerable<Vector2> others)
        {
            if (!viewer.Blind) return;
            Stats.BlindSnapshots++;
            foreach (Vector2 at in others)
            {
                float distance = at.DistanceTo(viewer.Position);
                if (distance <= GameSettings.Current.VisionNear) continue;
                Stats.Leaks++;
                GD.Print($"FUGA cegado tick={tick} a {distance:F0} px");
            }
        }

        /// <summary>Cliente: desde dónde se ha lanzado o disparado lo que ha ido llegando, y en qué tick se contó.</summary>
        private readonly List<(int Tick, Vector2 At, float Margin, string What)> _blindNews = new();

        /// <summary>Cliente: estando cegado, tampoco se puede saber desde dónde lanzan o disparan los compañeros.</summary>
        private void JudgeBlindNews()
        {
            foreach (var news in _blindNews.ToList())
            {
                if (_latestSnapshot < news.Tick) continue;
                _blindNews.Remove(news);
                // En el tick en que estalla, lo que ya se había contado valía: hace falta estarlo desde antes.
                if (ViewedId != Multiplayer.GetUniqueId() || !BlindAt(news.Tick - 1, out _) || !BlindAt(news.Tick, out Vector2 eyes)) continue;
                Stats.BlindNews++;
                float distance = news.At.DistanceTo(eyes);
                if (distance <= GameSettings.Current.VisionNear + news.Margin + 2) continue; // 2, por el redondeo
                Stats.Leaks++;
                GD.Print($"FUGA cegado: {news.What} tick={news.Tick} a {distance:F0} px");
            }
        }

        /// <summary>Cliente: si en ese tick el servidor me tenía por cegado, y dónde estaba.</summary>
        public bool BlindAt(int tick, out Vector2 position)
        {
            position = default;
            if (!_eyesAt.TryGet((uint)tick, out List<Eyes> eyes) || eyes.Count == 0 || !eyes.All(e => e.Blind)) return false;
            position = eyes[0].Position;
            return true;
        }

        private void StepFlashes(Player me)
        {
            if (!Playing || me is not { IsAlive: true }) return;
            Flashes.Watch(me.PeerId, Tick, me.Position, me.Rotation);
            Flashes.ForeseeBlindness(me.PeerId, Tick, _renderTick);
        }
    }
}
