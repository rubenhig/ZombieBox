using System.Collections.Generic;

/// <summary>Cómo ha acabado la partida para quien juega. Las mismas cuentas que hace el servidor, con lo ya replicado.</summary>
/// <param name="Winner">Quién gana, o vacío si es uno mismo o nadie.</param>
public readonly record struct MatchEnd(Side Side, string Winner)
{
    public string Word => Side switch { Side.Ours => "¡VICTORIA!", Side.Theirs => "DERROTA", _ => "EMPATE" };

    /// <summary>Por equipos, lo que diga el marcador.</summary>
    public static MatchEnd Teams(int mine, int theirs) => mine == theirs ? default : mine > theirs ? new(Side.Ours, "") : new(Side.Theirs, "Gana el equipo rival");

    /// <summary>Todos contra todos: empatan los dos primeros si tienen los mismos puntos y las mismas muertes.</summary>
    /// <param name="first">Si el primero es quien juega.</param>
    public static MatchEnd Alone((int Score, int Deaths) best, (int Score, int Deaths)? second, bool first, string name) =>
        best == second ? default : first ? new(Side.Ours, "") : new(Side.Theirs, $"Gana {name}");

    public static MatchEnd Of(GameMode mode, IReadOnlyList<Player> ranking, Player me) =>
        mode.HasTeams ? me.Team == 0 ? default : Teams(mode.TeamScore(me.Team), mode.TeamScore(3 - me.Team))
        : ranking.Count == 0 ? default
        : Alone((mode.Score(ranking[0]), ranking[0].Deaths), ranking.Count > 1 ? (mode.Score(ranking[1]), ranking[1].Deaths) : null, ranking[0] == me, ranking[0].DisplayName);
}
