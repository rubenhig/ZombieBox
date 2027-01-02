using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Reproduce los sonidos de la partida, situados respecto al personaje. Lo que no se ve
/// suena apagado, y su posición ya llega aproximada del servidor.
/// </summary>
public partial class SoundSystem : Node2D
{
    private const string Muffled = "Muffled";
    private const int Voices = 32;
    /// <summary>Hasta dónde se oye cada cosa, en píxeles.</summary>
    public const float ShotRange = 3000, StepRange = 450;
    public const float OtherRange = 1100, BlastRange = 2200;

    private static readonly Dictionary<string, AudioStream> Streams = new();
    private readonly AudioStreamPlayer2D[] _voices = new AudioStreamPlayer2D[Voices];
    private readonly AudioListener2D _ears = new();
    private int _next;

    // En un servidor dedicado no hay nadie escuchando.
    private bool Silent => GetNode<NetworkSystem>("/root/NetworkSystem").IsDedicatedServer;

    public Func<Player> Viewed { get; set; } = () => null;

    /// <summary>Cuántas veces ha sonado cada cosa, para las pruebas.</summary>
    public Dictionary<string, int> Played { get; } = new();

    public static void SetVolume(float volume)
    {
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Mathf.Max(volume, 0.0001f)));
        AudioServer.SetBusMute(0, volume <= 0);
    }

    public override void _Ready()
    {
        SetVolume(PlayerSettings.Volume);
        if (AudioServer.GetBusIndex(Muffled) < 0)
        {
            AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -1 });
            AudioServer.AddBus();
            int bus = AudioServer.BusCount - 1;
            AudioServer.SetBusName(bus, Muffled);
            AudioServer.AddBusEffect(bus, new AudioEffectLowPassFilter { CutoffHz = 900 });
        }
        for (int i = 0; i < Voices; i++) AddChild(_voices[i] = new AudioStreamPlayer2D());
        AddChild(_ears);
        _ears.MakeCurrent();
    }

    // La cámara no siempre está centrada en el personaje, y se oye desde él.
    public override void _Process(double delta)
    {
        if (Viewed() is { } me) _ears.GlobalPosition = me.GlobalPosition;
    }

    public void PlayAt(string sound, Vector2 position, bool hidden = false)
    {
        if (Silent) return;
        Count(sound);
        AudioStreamPlayer2D voice = _voices[_next++ % Voices];
        voice.Stream = Load(sound);
        voice.GlobalPosition = position;
        voice.Bus = hidden ? Muffled : "Master";
        voice.MaxDistance = sound == "silenced" ? OtherRange : IsShot(sound) ? ShotRange : sound == "step" ? StepRange : sound == "explosion" ? BlastRange : OtherRange;
        voice.Attenuation = 1.6f;
        voice.PitchScale = (float)GD.RandRange(0.94, 1.06); // que no suene a metrónomo
        voice.Play();
    }

    public static bool IsShot(string sound) => sound is "pistol" or "machine_gun" or "shotgun" or "rifle" or "silenced" or "heavy" or "grenade_launcher";

    /// <summary>Avisos para el jugador, sin posición.</summary>
    /// <param name="pitch">A cuánta velocidad: 2 es una octava más aguda.</param>
    /// <param name="volume">En decibelios sobre lo normal.</param>
    public void Play(string sound, float pitch = 1, float volume = 0)
    {
        if (Silent) return;
        Count(sound);
        var player = new AudioStreamPlayer { Stream = Load(sound), PitchScale = pitch, VolumeDb = volume };
        player.Finished += player.QueueFree;
        AddChild(player);
        player.Play();
    }

    private void Count(string sound) => Played[sound] = Played.GetValueOrDefault(sound) + 1;

    private static AudioStream Load(string sound)
    {
        if (!Streams.TryGetValue(sound, out AudioStream stream))
            Streams[sound] = stream = GD.Load<AudioStream>($"res://assets/sounds/{sound}.wav");
        return stream;
    }
}
