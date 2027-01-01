using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Ajuste en directo, solo si el servidor se arranca con --tuning. Cualquier jugador cambia
/// un valor desde el panel (F2); el servidor lo aplica y lo reparte a todos.
/// </summary>
public partial class TuningSystem : Node
{
    /// <summary>Lo guardado se vuelve a cargar en la siguiente partida con --tuning.</summary>
    public static string SavePath => System.IO.Path.Combine(LaunchOptions.PlaytestDir, "tuning.json");

    [Signal] public delegate void ChangedEventHandler();

    /// <summary>En los clientes, true cuando el servidor confirma que se puede ajustar.</summary>
    public bool Enabled { get; private set; }
    public List<TuningValue> Values { get; private set; }
    private Dictionary<string, float> _defaults;

    public override void _Ready()
    {
        var weapons = GD.Load<PackedScene>("res://scenes/entities/player/player.tscn").Instantiate<Player>();
        Values = TuningValue.All(weapons.Weapons.Weapons);
        weapons.Free();
        _defaults = Snapshot();

        if (!NetworkUtils.IsServer() || !LaunchOptions.Tuning) return;
        Enabled = true;
        if (!FileAccess.FileExists(SavePath)) return;
        if (Json.ParseString(FileAccess.GetFileAsString(SavePath)).Obj is not Godot.Collections.Dictionary saved) return;
        foreach (var (key, value) in saved) ApplyLocally(key.AsString(), value.AsSingle());
        GD.Print($"TuningSystem: Loaded {SavePath}");
    }

    public override void _ExitTree()
    {
        // Los recursos los comparte todo el proceso: se dejan como estaban.
        // Sin pasar por los límites del panel, que son para quien lo mueve.
        foreach (TuningValue v in Values) v.Set(_defaults[v.Key]);
    }

    public Dictionary<string, float> Snapshot() => Values.ToDictionary(v => v.Key, v => v.Get());

    /// <summary>Solo lo que no está como de fábrica. Guardarlo todo desharía los cambios que vengan después con el juego.</summary>
    public Dictionary<string, float> Changes() => Snapshot().Where(v => !Mathf.IsEqualApprox(v.Value, _defaults[v.Key])).ToDictionary(v => v.Key, v => v.Value);

    private void ApplyLocally(string key, float value)
    {
        TuningValue target = Values.FirstOrDefault(v => v.Key == key);
        if (target == null || !float.IsFinite(value)) return;
        target.Set(Mathf.Clamp(value, target.Min, target.Max));
        EmitSignal(SignalName.Changed);
    }

    // --- Lo llaman el panel y la sesión, en el cliente ---

    public void AskForValues() => RpcId(1, nameof(ServerSendAll));
    public void Change(string key, float value) => RpcId(1, nameof(ServerChange), key, value);
    public void Save() => RpcId(1, nameof(ServerSave));
    public void ResetAll() => RpcId(1, nameof(ServerReset));

    // --- Servidor ---

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerSendAll()
    {
        if (!NetworkUtils.IsServer() || !Enabled) return;
        int peer = Multiplayer.GetRemoteSenderId();
        foreach (var (key, value) in Snapshot()) RpcId(peer, nameof(ClientApply), key, value);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerChange(string key, float value)
    {
        if (NetworkUtils.IsServer() && Enabled) Rpc(nameof(ClientApply), key, value);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerReset()
    {
        if (!NetworkUtils.IsServer() || !Enabled) return;
        foreach (var (key, value) in _defaults) Rpc(nameof(ClientApply), key, value);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true)]
    private void ServerSave()
    {
        if (!NetworkUtils.IsServer() || !Enabled) return;
        var data = new Godot.Collections.Dictionary();
        foreach (var (key, value) in Changes()) data[key] = System.Math.Round(value, 3);
        using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        file?.StoreString(Json.Stringify(data, "  "));
        GD.Print(file != null ? $"TuningSystem: Saved {SavePath}" : $"TuningSystem: Cannot write {SavePath}");
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true)]
    private void ClientApply(string key, float value)
    {
        Enabled = true;
        ApplyLocally(key, value);
    }
}
