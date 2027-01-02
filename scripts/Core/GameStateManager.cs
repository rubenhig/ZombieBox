using Godot;
using System;

public enum GameState
{
    WaitingToStart,
    /// <summary>Sorteando a qué se juega.</summary>
    Drawing,
    Playing,
    Paused, // Singleplayer only
    GameOver
}

public partial class GameStateManager : Node
{
    [Signal]
    public delegate void StateChangedEventHandler(long newState);

    private GameState _currentState = GameState.WaitingToStart;

    [Export]
    public GameState CurrentState
    {
        get => _currentState;
        set
        {
            if (_currentState != value)
            {
                _currentState = value;
                GD.Print($"GameStateManager: State synced/changed to {_currentState}");
                CallDeferred(nameof(ApplyStateLogic), (long)_currentState);
                EmitSignal(SignalName.StateChanged, (long)_currentState);
            }
        }
    }

    [Signal] public delegate void SetupChangedEventHandler(string setup);
    [Signal] public delegate void SecondsChangedEventHandler(int seconds);

    /// <summary>Modo y mapa que ha elegido el servidor (ver MatchSetup). Vacío hasta que se sabe.</summary>
    private string _setup = "";
    [Export]
    public string Setup
    {
        get => _setup;
        set
        {
            if (_setup == value) return;
            _setup = value;
            EmitSignal(SignalName.SetupChanged, value);
        }
    }

    /// <summary>Puntos para ganar, o 0 si no se gana así.</summary>
    [Export] public int ScoreLimit { get; set; }

    /// <summary>Puntos de cada equipo, en los modos que los tienen.</summary>
    [Export] public Vector2I TeamScores { get; set; }

    /// <summary>En los resultados, segundos hasta el siguiente sorteo, o -1 si hay que pedirlo.</summary>
    [Export] public int NextIn { get; set; } = -1;

    /// <summary>Tiempo restante, o -1 si el modo no tiene límite.</summary>
    private int _secondsLeft = -1;
    [Export]
    public int SecondsLeft
    {
        get => _secondsLeft;
        set
        {
            if (_secondsLeft == value) return;
            _secondsLeft = value;
            EmitSignal(SignalName.SecondsChanged, value);
        }
    }

    // --- Ronda. En los modos que no las tienen, toda la partida es una ---

    [Signal] public delegate void RoundStartedEventHandler();

    /// <summary>Tick en que empezó la ronda, o -1. Llega antes que CurrentState: al empezar hay que saber ya qué es de antes.</summary>
    private int _roundStart = -1;
    [Export]
    public int RoundStart
    {
        get => _roundStart;
        set
        {
            if (_roundStart == value) return;
            _roundStart = value;
            EmitSignal(SignalName.RoundStarted);
        }
    }
    /// <summary>Carta de la ronda, por su posición en RoundCard.All.</summary>
    [Export] public int Card { get; set; }
    [Export] public int RoundSeconds { get; set; }
    /// <summary>Punto hacia el que se cierra la caja.</summary>
    [Export] public Vector2 BoxCenter { get; set; }
    [Export] public bool RoundOver { get; set; }
    [Export] public string RoundWinner { get; set; } = "";

    // --- Zombies ---

    [Export] public int Wave { get; set; }
    /// <summary>Entre una oleada y la siguiente.</summary>
    [Export] public bool Resting { get; set; }

    [Signal] public delegate void DoorsChangedEventHandler();
    private int _doors;
    /// <summary>Puertas abiertas, un bit por cada una.</summary>
    [Export]
    public int Doors
    {
        get => _doors;
        set
        {
            if (_doors == value) return;
            _doors = value;
            EmitSignal(SignalName.DoorsChanged);
        }
    }
    /// <summary>En cuál de sus sitios está la caja misteriosa.</summary>
    [Export] public int BoxSpot { get; set; }

    /// <summary>Evento de la oleada: su posición en WaveEvent.Create más uno, o 0. Qué es lo demás lo dice cada evento.</summary>
    [Export] public int Event { get; set; }
    [Export] public Vector2 EventSpot { get; set; }
    /// <summary>Número de quien lleva algo, o 0.</summary>
    [Export] public int EventHolder { get; set; }
    [Export] public int EventValue { get; set; }
    [Export] public int EventCount { get; set; }

    // --- Objetivos por equipos ---

    /// <summary>Quién lleva la bandera de cada equipo, o 0. Nunca dónde está: eso lo sabe quien lo ve.</summary>
    [Export] public Vector2I FlagHolders { get; set; }
    /// <summary>Dónde está la bandera de cada equipo si no la lleva nadie.</summary>
    [Export] public Vector2 FlagA { get; set; }
    [Export] public Vector2 FlagB { get; set; }
    /// <summary>La casilla en que se ha visto por última vez a quien lleva demasiado con cada bandera: la del equipo 1 en X e Y, la del 2 en Z y W. Cero si no se sabe.</summary>
    [Export] public Vector4 FlagsSeen { get; set; }
    /// <summary>Segundos para que la bandera caída de cada equipo vuelva sola a su base, o 0 si no está en el suelo.</summary>
    [Export] public Vector2I FlagReturns { get; set; }
    /// <summary>De quién es cada zona, dos bits por zona.</summary>
    [Export] public int ZoneOwners { get; set; }
    /// <summary>Cuánto lleva tomada cada zona, de -20 (equipo 2) a 20 (equipo 1).</summary>
    [Export] public Vector3I ZoneProgress { get; set; }
    /// <summary>Placas en el suelo: dónde y de qué equipo.</summary>
    [Export] public Vector3[] Tags { get; set; } = System.Array.Empty<Vector3>();

    private Node _worldNode;

    // Called by SessionSystem to inject dependencies
    public void Initialize(Node worldNode)
    {
        _worldNode = worldNode;
        // Don't reset state here if it was already synced by network!
        // Only set if we are server/offline
        if (Multiplayer.IsServer())
        {
            SetState(GameState.WaitingToStart);
        }
        else
        {
            // Apply initial state received (or default)
            ApplyStateLogic((long)CurrentState);
        }
    }

    public void SetState(GameState newState)
    {
        // Only server can set state
        if (!Multiplayer.IsServer()) return;

        // Validation logic can go here (e.g., prevent Paused in Multiplayer)
        if (Multiplayer.MultiplayerPeer != null && 
            !(Multiplayer.MultiplayerPeer is OfflineMultiplayerPeer) && 
            newState == GameState.Paused)
        {
            GD.PrintErr("GameStateManager: Cannot pause in online multiplayer!");
            return;
        }

        // Setting the property triggers the logic locally and updates the value for sync
        CurrentState = newState;
    }

    private void ApplyStateLogic(long stateIdx)
    {
        GameState state = (GameState)stateIdx;
        if (_worldNode == null) return;

        switch (state)
        {
            case GameState.WaitingToStart:
            case GameState.Drawing:
                // World exists but logic is frozen until start
                _worldNode.ProcessMode = ProcessModeEnum.Disabled;
                break;
            case GameState.Playing:
                _worldNode.ProcessMode = ProcessModeEnum.Inherit;
                break;
            case GameState.Paused:
                _worldNode.ProcessMode = ProcessModeEnum.Disabled;
                break;
            case GameState.GameOver:
                // Freeze game but keep UI running
                _worldNode.ProcessMode = ProcessModeEnum.Disabled;
                break;
        }
    }
}
