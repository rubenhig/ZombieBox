using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Prepara lo que aún no ha salido, para que la primera bala o el primer zombi no den un tirón: la tarjeta
/// gráfica compila cada material la primera vez que lo dibuja. Lo pone unos frames bajo el suelo, donde
/// no se ve. Siempre lo mismo, sin mirar quién hay en la partida.
/// </summary>
public partial class Warmup : Node
{
    private const int Hold = 3; // frames que pasa cada cosa bajo el suelo
    private const float Depth = 3; // unidades

    public View3D View { get; set; }
    private readonly Queue<(CharacterModel Model, bool Enemy, WeaponData Weapon)> _waiting = new();
    private readonly List<(Character3D Body, int Frames)> _shown = new();
    private int _effects;

    public override void _Ready() => ProcessPriority = 14;

    /// <summary>Al cargar un mapa.</summary>
    public void Start()
    {
        if (OS.GetEnvironment("NOWARM") != "") return; // TEMPORAL
        IReadOnlyList<WeaponData> guns = View.Session.LocalPlayer?.Weapons.Weapons.ToList() ?? new List<WeaponData>();
        int i = 0;
        foreach (CharacterModel model in CharacterModels.People) _waiting.Enqueue((model, false, guns.Count > 0 ? guns[i++ % guns.Count] : null));
        if (View.Session.Mode is ZombiesMode)
            for (int copy = 0; copy < 8; copy++)
                foreach (CharacterModel model in CharacterModels.Monsters) _waiting.Enqueue((model, true, null));
        foreach (string path in _waiting.Select(w => w.Model.Path).Distinct()) ResourceLoader.LoadThreadedRequest(path);
        _effects = 12;
    }

    public override void _Process(double delta)
    {
        Vector2 at = View.Frame.GetCenter();
        for (int i = _shown.Count - 1; i >= 0; i--)
        {
            var (body, frames) = _shown[i];
            if (frames > 0)
            {
                _shown[i] = (body, frames - 1);
                continue;
            }
            body.Sink(0);
            View.Actors.Return(body);
            _shown.RemoveAt(i);
        }
        if (_effects > 0 && _effects-- % 2 == 0) View.Effects.Warm(at, _effects > 6);
        if (_waiting.Count == 0) return;
        // Uno por frame, y solo cuando su archivo ya está leído.
        var next = _waiting.Peek();
        if (ResourceLoader.LoadThreadedGetStatus(next.Model.Path) == ResourceLoader.ThreadLoadStatus.InProgress) return;
        _waiting.Dequeue();
        Character3D made = View.Actors.Make(next.Model, next.Enemy);
        if (next.Weapon != null) made.Hold(next.Weapon);
        made.Pose(at, 0, Vector2.Zero, false, 0);
        made.Sink(Depth);
        made.Shade(1, true, 0);
        _shown.Add((made, Hold));
    }
}
