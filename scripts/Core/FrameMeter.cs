using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Lo que cuesta cada frame al medir una partida: cuándo llega, cuánto trabaja el hilo del juego y cuánto la
/// gráfica. Apunta también lo ocupado que está el ordenador: con otros programas en marcha, los fps mienten.
/// </summary>
public class FrameMeter
{
    private const double Hitch = 0.03;

    private readonly List<double> _took = new(), _cpu = new(), _gpu = new();
    private readonly List<double>[] _parts = { new(), new(), new() };
    private readonly List<string> _hitches = new();
    private readonly string _busyBefore = Busy();
    private double _last = Now(), _start = Now(), _worked = MainThreadSeconds();
    private readonly long _garbage = GC.GetTotalAllocatedBytes();
    private readonly int _collected = GC.CollectionCount(0);

    public int Frames => _took.Count;
    public IEnumerable<double> Took => _took;

    /// <summary>Una vez por frame.</summary>
    public void Count()
    {
        double now = Now(), worked = MainThreadSeconds();
        if (now - _last > Hitch) _hitches.Add($"{(now - _last) * 1000:0} a los {now - _start:0.0} s");
        _took.Add(now - _last);
        _cpu.Add((worked - _worked) * 1000);
        (_last, _worked) = (now, worked);
        if (View3D.Current is not { } view) return;
        float[] parts = view.GpuParts();
        for (int i = 0; i < parts.Length; i++) _parts[i].Add(parts[i]);
        _gpu.Add(parts.Sum());
    }

    /// <summary>Lo que se ha parado el juego al entrar en una partida: cargar el mapa y compilar.</summary>
    public void PrintEntry(double mapSeconds) => GD.Print($"FILM entrada, con carga {Busy()}: el mapa en 3D tarda {mapSeconds * 1000:0} ms; parones: {string.Join(", ", _hitches)}");

    public void Print()
    {
        double seconds = _took.Sum();
        GD.Print($"FILM medida, con carga {_busyBefore} y {Busy()}: {Frames / seconds:0} fps sin límite, el frame más lento {_took.Max() * 1000:0} ms, {_took.Count(t => t > 1 / 60.0) * 100.0 / Frames:0.0} % por encima de 16,7 ms");
        GD.Print($"FILM gráfica: {Of(_gpu, 0.5)} ms de mediana, {Of(_gpu, 0.95)} el 5 % peor, {Of(_gpu, 0.99)} el 1 % peor (3D {Of(_parts[0], 0.5)}, niebla {Of(_parts[1], 0.5)}, suelo {Of(_parts[2], 0.5)})");
        GD.Print($"FILM procesador: {Of(_cpu, 0.5)} ms de mediana, {Of(_cpu, 0.99)} el 1 % peor, del hilo del juego");
        GD.Print($"FILM basura: {(GC.GetTotalAllocatedBytes() - _garbage) / Frames / 1000} kB por frame, {GC.CollectionCount(0) - _collected} recogidas");
        GD.Print("FILM tirones de más de 30 ms: " + string.Join(", ", _hitches));
    }

    private static string Of(List<double> values, double share) => values.Count == 0 ? "-" : $"{values.OrderBy(v => v).ElementAt((int)((values.Count - 1) * share)):0.0}";

    /// <summary>Cuántos procesos quieren procesador, de media en el último minuto. Solo en Linux.</summary>
    private static string Busy() => File.Exists("/proc/loadavg") ? File.ReadAllText("/proc/loadavg").Split(' ')[0] : "desconocida";

    /// <summary>Lo que ha trabajado el hilo del juego. A diferencia de los fps, casi no depende de lo ocupado que esté el ordenador. Solo en Linux.</summary>
    private static double MainThreadSeconds()
    {
        string path = $"/proc/self/task/{System.Environment.ProcessId}/schedstat";
        return File.Exists(path) ? double.Parse(File.ReadAllText(path).Split(' ')[0]) / 1e9 : 0;
    }

    private static double Now() => Time.GetTicksUsec() / 1e6;
}
