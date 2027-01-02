using System;

namespace ZombieBox.Netcode
{
    /// <summary>Medidas del netcode, para el panel de depuración (F1) y tools/netcode-bench.sh.</summary>
    public class NetStats
    {
        public int Snapshots, Corrections, ClockAdjusts, ClockJumps, RemoteFrames, RemoteStarved, Margin, Lead;
        /// <summary>Lo más cerca que se ha visto a un rival, en píxeles entre centros. Tocarse son 40.</summary>
        public double MinGap = 9999;
        public double ErrorSum, ErrorMax, RemoteStepMax, Seconds;
        public long BytesIn, BytesOut;

        public void AddCorrection(float error)
        {
            Corrections++;
            ErrorSum += error;
            ErrorMax = Math.Max(ErrorMax, error);
        }

        public double CorrectionPercent => 100.0 * Corrections / Math.Max(1, Snapshots);
        public double ErrorAverage => ErrorSum / Math.Max(1, Corrections);
        public double StarvedPercent => 100.0 * RemoteStarved / Math.Max(1, RemoteFrames);
        public double KbpsIn => BytesIn * 8 / 1000.0 / Math.Max(0.001, Seconds);
        public double KbpsOut => BytesOut * 8 / 1000.0 / Math.Max(0.001, Seconds);

        /// <summary>Servidor: comandos que no llegaron a tiempo.</summary>
        public int Missing;
        public int RewindSum, RewindMax, ServerShots;
        /// <summary>Rivales vivos que no llegaron por estar ocultos, y los que llegaron sin deber.</summary>
        public int HiddenRivals, Leaks;
        /// <summary>Servidor: disparos de silenciadas que no se han contado a alguien porque no los veía.</summary>
        public int SilentUntold;
        /// <summary>Cliente: estados recibidos estando cegado.</summary>
        public int BlindSnapshots;
        /// <summary>Lanzamientos y disparos de otros que han llegado estando cegado.</summary>
        public int BlindNews;
        /// <summary>Servidor: milisegundos que lleva simular y enviar un tick. Hay 16,7 disponibles.</summary>
        public double TickMsSum, TickMsMax;
        public int Ticks;
        public int Shots, SeenHits, ConfirmedHits, UnseenHits;
        /// <summary>Cliente: balas ajenas que me dan, que me cruzan en pantalla sin dar y que me dan sin tocarme en pantalla.</summary>
        public int IncomingHits, IncomingCrossed, IncomingUntouched;

        /// <summary>Servidor: impactos, a qué distancia de la víctima real fueron y cuántos con ella ya a cubierto de la bala.</summary>
        public int Hits, CoveredHits;
        public double HitGapSum, HitGapMax;

        public void AddHit(double gap, bool covered)
        {
            Hits++;
            HitGapSum += gap;
            HitGapMax = Math.Max(HitGapMax, gap);
            if (covered) CoveredHits++;
        }

        /// <summary>Cliente: balas que me dan, a qué distancia estoy ya en mi pantalla de donde me dieron, y cuántas estando ya lejos o tras una pared.</summary>
        public int Wounds, WoundsAway, WoundsCovered;
        public double WoundGapSum;
        /// <summary>Más que esto no es el ancho del cuerpo ni lo que avanza la bala en un tick.</summary>
        private const float Away = 70;
        /// <summary>Impulsos, y veces que un bot se ha ido a cubierto, con él o sin él.</summary>
        public int Dashes, Escapes;

        public void AddWound(float gap, bool covered)
        {
            Wounds++;
            WoundGapSum += gap;
            if (gap > Away) WoundsAway++;
            if (covered) WoundsCovered++;
        }

        public override string ToString() => FormattableString.Invariant(
            $"snaps={Snapshots} corrections={Corrections} ({CorrectionPercent:F2}%) errAvg={ErrorAverage:F1}px errMax={ErrorMax:F1}px starved={StarvedPercent:F2}% remoteStepMax={RemoteStepMax:F1}px minGap={MinGap:F0}px lead={Lead}t margin={Margin}t adjusts={ClockAdjusts} jumps={ClockJumps} shots={Shots} seenHits={SeenHits} confirmed={ConfirmedHits} ({100.0 * ConfirmedHits / Math.Max(1, SeenHits):F1}%) unseenHits={UnseenHits} hidden={HiddenRivals} leaks={Leaks} silentUntold={SilentUntold} blind={BlindSnapshots} viewDelayAvg={RewindSum / (double)Math.Max(1, ServerShots):F1}t viewDelayMax={RewindMax}t missing={Missing} hits={Hits} hitGapAvg={HitGapSum / Math.Max(1, Hits):F0}px hitGapMax={HitGapMax:F0}px covered={CoveredHits} tickAvg={TickMsSum / Math.Max(1, Ticks):F2}ms tickMax={TickMsMax:F1}ms in={KbpsIn:F0}kbps out={KbpsOut:F0}kbps inHits={IncomingHits} inCrossed={IncomingCrossed} inUntouched={IncomingUntouched} wounds={Wounds} woundGapAvg={WoundGapSum / Math.Max(1, Wounds):F0}px woundsAway={WoundsAway} woundsCovered={WoundsCovered} dashes={Dashes} escapes={Escapes}");
    }
}
