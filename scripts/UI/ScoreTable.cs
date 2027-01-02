using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>La clasificación, en placas: una por jugador, con la tuya encendida. Por equipos, primero el que va ganando.</summary>
public partial class ScoreTable : VBoxContainer
{
    private const float Number = 118;
    private readonly bool _medals;
    private string _said = "";

    public ScoreTable() : this(false) { }
    /// <param name="medals">Con las medallas de cada uno, al acabar.</param>
    public ScoreTable(bool medals)
    {
        _medals = medals;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 5);
    }

    public void Show(GameMode mode, IReadOnlyList<Player> ranking, Player me, Func<Player, string> medals = null)
    {
        var rows = ranking.Select((p, i) => (Player: p, Place: i + 1, A: mode.Columns[0].Value(p), B: mode.Columns[1].Value(p), Medals: medals?.Invoke(p) ?? "")).ToList();
        string said = string.Join("\n", rows.Select(r => $"{r.Player.DisplayName}|{r.Player.Team}|{r.Player.Badge}|{r.A}|{r.B}|{r.Medals}")) + mode.TeamScore(1) + "/" + mode.TeamScore(2);
        if (said == _said) return;
        _said = said;
        Ui.Clear(this);
        bool teams = mode.HasTeams && me.Team != 0;
        if (!teams) Header("", -1, mode, Look.Well);
        int team = 0;
        foreach (var r in rows)
        {
            bool ours = teams && r.Player.Team == me.Team;
            if (teams && r.Player.Team != team)
            {
                team = r.Player.Team;
                Header(ours ? "Tu equipo" : "Rivales", mode.TeamScore(team), mode, ours ? Look.Blue : Look.Red);
            }
            StyleBoxFlat box = Look.Flat(new Color(r.Player == me ? Look.TableDark : Look.Deep, 0.95f), 3, 4);
            if (r.Player == me) box.SetBorderWidthAll(3);
            else if (teams) box.BorderWidthLeft = 8;
            box.BorderColor = r.Player == me ? Look.Phosphor : ours ? Look.Blue : Look.Red;
            (box.ContentMarginLeft, box.ContentMarginRight) = (18, 18);
            HBoxContainer row = Line(box);
            if (!teams) Ui.Write(row, $"{r.Place}", 28, Tone.Quiet).CustomMinimumSize = new Vector2(30, 0);
            Ui.Write(row, r.Player.DisplayName + (r.Player == me ? "  (tú)" : ""), 28, r.Player == me ? Tone.Loud : Tone.Strong);
            string badge = r.Player.Badge > 0 && r.Player.Badge <= Achievement.All.Length ? Achievement.All[r.Player.Badge - 1].Title : "";
            Ui.Write(row, _medals && r.Medals != "" ? r.Medals : badge, 21, Tone.Quiet).Stretch();
            Cell(row, r.A.ToString(), 30, Tone.Title);
            Cell(row, r.B.ToString(), 30, Tone.Quiet);
        }
    }

    private void Header(string title, int score, GameMode mode, Color color)
    {
        StyleBoxFlat box = Look.Flat(color, 3, 3);
        (box.ContentMarginLeft, box.ContentMarginRight) = (18, 18);
        HBoxContainer row = Line(box);
        Ui.Write(row, score < 0 ? "Jugador" : $"{title}   {score}", 26, Tone.Title).Stretch();
        foreach (ScoreColumn column in mode.Columns) Cell(row, column.Title, 23, Tone.Normal);
    }

    private HBoxContainer Line(StyleBox box)
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", box);
        AddChild(panel);
        return Ui.Row(panel, 14);
    }

    private static void Cell(Node row, string text, int size, string tone) => Ui.Write(row, text, size, tone, HorizontalAlignment.Right).CustomMinimumSize = new Vector2(Number, 0);
}
