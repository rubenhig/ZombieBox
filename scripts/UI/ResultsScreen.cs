using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// El final: cómo ha quedado, en grande; la clasificación, y al lado lo mejor que ha hecho quien juega, que va
/// saliendo de uno en uno.
/// </summary>
public partial class ResultsScreen : Control
{
    private const int MostPlays = 5;
    private const double Each = 0.22, First = 0.35;

    private readonly Label _word, _detail, _score, _none;
    private readonly ScoreTable _table = new(medals: true);
    private readonly VBoxContainer _plays;
    private readonly Button _next;
    private readonly List<Control> _cards = new();
    private string _said = "";
    private double _age;

    public ResultsScreen() : this(() => { }, null) { }
    /// <param name="leave">Salir al menú, o null si se vuelve a la sala con el otro botón.</param>
    public ResultsScreen(Action next, Action leave)
    {
        this.On(Surface.Desk).Visible = false;
        Ui.Full(this, new ColorRect { Color = new Color(0.05f, 0.03f, 0.02f, 0.82f) });
        // Con márgenes y sin medidas fijas: en los dos tamaños de pantalla queda centrado.
        MarginContainer page = Ui.Full(this, new MarginContainer());
        foreach (string side in new[] { "left", "right" }) page.AddThemeConstantOverride($"margin_{side}", 200);
        foreach (string side in new[] { "top", "bottom" }) page.AddThemeConstantOverride($"margin_{side}", 60);
        VBoxContainer all = Ui.Column(page, 18);
        all.Alignment = BoxContainer.AlignmentMode.Center;
        HBoxContainer top = Ui.Row(all, 40);
        top.Alignment = BoxContainer.AlignmentMode.Center;
        _word = Ui.Write(top, "", 120, Tone.Title);
        _score = Ui.Write(top, "", 84, Tone.Title);
        _score.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _detail = Ui.Write(all, "", 32, Tone.Quiet, HorizontalAlignment.Center);

        HBoxContainer body = Ui.Row(all, 32);
        VBoxContainer left = Ui.Column(body, 10), right = Ui.Column(body, 10);
        (left.SizeFlagsHorizontal, left.SizeFlagsStretchRatio) = (SizeFlags.ExpandFill, 1.75f);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        left.AddChild(_table);
        Ui.Write(right, "Tus mejores jugadas", 30, Tone.Title);
        _plays = Ui.Column(right, 9);
        _none = Ui.Write(right, "Esta vez, ninguna. La próxima será.", 25, Tone.Quiet).Wrap();

        HBoxContainer keys = Ui.Row(all, 20);
        keys.Alignment = BoxContainer.AlignmentMode.Center;
        _next = Ui.Button(keys, "Revancha", next, primary: true);
        _next.CustomMinimumSize = new Vector2(460, 0);
        if (leave != null) Ui.Button(keys, "Salir al menú", leave).SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    /// <summary>Otra partida: lo de la anterior no cuenta.</summary>
    public void Forget()
    {
        Visible = false;
        _said = "";
        _age = 0;
    }

    public void Show(SessionSystem session, List<Player> ranking, Player me, string next, double delta)
    {
        GameMode mode = session.Mode;
        bool zombies = mode is ZombiesMode;
        MatchEnd end = MatchEnd.Of(mode, ranking, me);
        _word.Text = zombies ? $"OLEADA {session.GameState.Wave}" : end.Word;
        _word.AddThemeColorOverride("font_color", zombies || end.Side == Side.Nobody ? Look.Cream : end.Side == Side.Ours ? Look.Phosphor : Ui.Rival);
        _score.Text = mode.HasTeams && me.Team != 0 ? $"{mode.TeamScore(me.Team)} – {mode.TeamScore(3 - me.Team)}" : "";
        _score.Visible = _score.Text != "";
        _detail.Text = zombies ? "Hasta aquí habéis llegado" : end.Winner != "" ? end.Winner : end.Side == Side.Ours ? mode.HasTeams ? "Gana tu equipo" : "Nadie ha podido contigo" : "Nadie gana";
        _next.Text = next;
        _table.Show(mode, ranking, me, p => Medals(session, p, 3));
        Plays(session, me);
        _age += delta;
        for (int i = 0; i < _cards.Count; i++)
        {
            double age = _age - First - i * Each;
            _cards[i].Modulate = age > 0 ? Colors.White : Colors.Transparent;
            _cards[i].PivotOffset = new Vector2(0, _cards[i].Size.Y / 2);
            _cards[i].Scale = Vector2.One * Popping.Scale(age, 0.22f);
        }
    }

    /// <summary>Lo mejor de quien juega: sus logros nuevos, su mejor jugada, su racha y sus medallas.</summary>
    private void Plays(SessionSystem session, Player me)
    {
        KillRun run = session.Moments.Run;
        var plays = new List<(Sign Sign, string Title, string What)>();
        foreach (string title in session.EarnedNow) plays.Add((Sign.Crown, title, "Logro conseguido"));
        // Lo que da puntos en el modo: capturas, zonas, placas o rondas.
        if (session.Mode is ObjectiveMode or LastStandingMode && me.Wins > 0) plays.Add((Sign.Crown, $"{session.Mode.Columns[0].Title}: {me.Wins}", "Tu parte del marcador"));
        if (run.BestBurst > 1) plays.Add((Sign.Cross, KillRun.Named(run.BestBurst), "Tu mejor jugada"));
        if (run.BestStreak > 2) plays.Add((Sign.Cross, $"{run.BestStreak} sin morir", "Tu mejor racha"));
        if (session.MedalTable.TryGetValue(me.PeerId, out int[] counts))
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0 && !Medal.All[i].Id.StartsWith("streak")) plays.Add((Medal.All[i].Id == Medal.Flag ? Sign.Flag : Medal.All[i].Id == "guard" ? Sign.Zone : Sign.Star, Medal.All[i].Title + (counts[i] > 1 ? $" ×{counts[i]}" : ""), Medal.All[i].Description));
        if (session.Mode is ZombiesMode && me.Kills > 0) plays.Add((Sign.Wave, $"{me.Kills} zombis", "Los que has eliminado"));
        string said = string.Join("|", plays);
        _none.Visible = plays.Count == 0;
        if (said == _said) return;
        _said = said;
        Ui.Clear(_plays);
        _cards.Clear();
        foreach (var (sign, title, what) in plays.Take(MostPlays))
        {
            (Label name, Label why) = Plates.Notice(_plays, new MomentIcon(sign, 46), title, what);
            name.AddThemeFontSizeOverride("font_size", 32);
            why.AddThemeFontSizeOverride("font_size", 22);
            why.Wrap();
            var card = _plays.GetChild<PanelContainer>(-1);
            card.SizeFlagsHorizontal = SizeFlags.Fill;
            // El texto, a lo ancho: la descripción larga se parte en vez de salirse.
            var text = why.GetParent().GetParent<MarginContainer>();
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            card.GetChild(0).GetChild<PanelContainer>(0).SizeFlagsVertical = SizeFlags.Fill;
            _cards.Add(card);
        }
        if (plays.Count > MostPlays) Ui.Write(_plays, $"y {plays.Count - MostPlays} más", 24, Tone.Quiet);
    }

    /// <summary>Las medallas de alguien al acabar, las mejores primero, y cuántas más hay si no caben.</summary>
    private static string Medals(SessionSystem session, Player p, int most)
    {
        if (!session.MedalTable.TryGetValue(p.PeerId, out int[] counts)) return "";
        var won = Enumerable.Range(0, counts.Length).Where(i => counts[i] > 0).ToList();
        int more = won.Skip(most).Sum(i => counts[i]);
        return string.Join("  ·  ", won.Take(most).Select(i => Medal.All[i].Title + (counts[i] > 1 ? $" ×{counts[i]}" : ""))) + (more > 0 ? $"  +{more}" : "");
    }
}
