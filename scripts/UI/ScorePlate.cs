using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// El marcador, arriba en el centro: lo tuyo a la izquierda en azul, el reloj en medio y lo del rival a la derecha en
/// rojo. Por equipos, los puntos de cada uno; todos contra todos, los tuyos y los del mejor de los demás. En Zombies,
/// la oleada con tus puntos y tus bajas. Debajo, las banderas, las zonas o cuántos quedan.
/// </summary>
public partial class ScorePlate : VBoxContainer
{
    private const float Tall = 84, SideWidth = 212, MiddleWidth = 156;

    /// <summary>Un lado: un nombre, algo más pequeño debajo y su número.</summary>
    private sealed class Half
    {
        public PanelContainer Box;
        public Label Name, Under, Score;
        public float Pop;
        public string Shown = "";

        public void Show(string name, string under, string score, double delta)
        {
            if (Name.Text != name) Name.Text = name;
            if (Under.Text != under) Under.Text = under;
            Under.Visible = under != "";
            if (Shown != score)
            {
                if (Shown != "") Pop = 1; // al sumar, el número da un salto
                Score.Text = Shown = score;
                Score.AddThemeFontSizeOverride("font_size", score.Length switch { < 4 => 60, 4 => 44, _ => 36 }); // los puntos de Zombies
            }
            Pop = Mathf.MoveToward(Pop, 0, (float)delta * 4);
            Score.PivotOffset = Score.Size / 2;
            Score.Scale = Vector2.One * (1 + 0.4f * Pop * Pop);
        }
    }

    private readonly Half _mine, _theirs;
    private readonly Label _time, _goal, _change;
    private readonly PanelContainer _plate;
    private readonly ObjectiveStrip _strip;
    private int _points;
    private float _changed;

    public ScorePlate()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
        StyleBoxFlat frame = Look.Plate();
        frame.SetContentMarginAll(3);
        _plate = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        _plate.AddThemeStyleboxOverride("panel", frame);
        AddChild(_plate);
        HBoxContainer row = Ui.Row(_plate, 0);
        _mine = Side(row, Look.Blue, left: true);
        VBoxContainer middle = Ui.Column(row, -6);
        middle.Alignment = AlignmentMode.Center;
        middle.CustomMinimumSize = new Vector2(MiddleWidth, Tall);
        _time = Ui.Write(middle, "", 46, Tone.Title, HorizontalAlignment.Center);
        _goal = Ui.Write(middle, "", 23, Tone.Quiet, HorizontalAlignment.Center);
        _theirs = Side(row, Look.Red, left: false);
        _change = Ui.Title(this, "", 34, Look.Green, HorizontalAlignment.Center).Outlined();
        AddChild(_strip = new ObjectiveStrip { SizeFlagsHorizontal = SizeFlags.ShrinkCenter });
    }

    private static Half Side(Node parent, Color color, bool left)
    {
        StyleBoxFlat box = Look.Flat(color, 0, 0);
        (box.ContentMarginLeft, box.ContentMarginRight) = (16, 16);
        if (left) box.CornerRadiusTopLeft = box.CornerRadiusBottomLeft = 5;
        else box.CornerRadiusTopRight = box.CornerRadiusBottomRight = 5;
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(SideWidth, Tall) };
        panel.AddThemeStyleboxOverride("panel", box);
        parent.AddChild(panel);
        HBoxContainer row = Ui.Row(panel, 10);
        Label score = left ? null : Plates.Number(row, "", 60);
        VBoxContainer words = Ui.Column(row, -4);
        words.Alignment = AlignmentMode.Center;
        words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        HorizontalAlignment align = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Label name = Ui.Write(words, "", 25, Tone.Strong, align).Stretch(), under = Ui.Write(words, "", 20, Tone.Normal, align).Stretch();
        foreach (Label l in new[] { name, under }) l.AddThemeColorOverride("font_color", Colors.White);
        score ??= Plates.Number(row, "", 60);
        return new Half { Box = panel, Name = name, Under = under, Score = score };
    }

    /// <param name="ranking">De más a menos.</param>
    public void Show(SessionSystem session, Player me, List<Player> ranking, int tick, double delta)
    {
        GameStateManager state = session.GameState;
        GameMode mode = session.Mode;
        bool zombies = mode is ZombiesMode, teams = mode.HasTeams && me.Team != 0;
        int seconds = state.SecondsLeft;
        bool hurry = seconds is >= 0 and <= 30 && mode.CanShoot(tick);
        _time.Text = zombies ? state.Wave > 0 ? state.Wave.ToString() : "–" : seconds >= 0 ? $"{seconds / 60}:{seconds % 60:00}" : "";
        _time.Modulate = hurry ? new Color("ff8d7c") : Colors.White;
        _goal.Text = zombies ? state.Resting && state.Wave > 0 ? "Descanso" : "Oleada" : session.ScoreLimit > 0 ? $"a {session.ScoreLimit} {mode.ScoreName}" : "";
        if (zombies)
        {
            _mine.Show("Puntos", "", me.Points.ToString(), delta);
            _theirs.Show("Bajas", "", me.Kills.ToString(), delta);
        }
        else if (teams)
        {
            _mine.Show("Tu equipo", "", mode.TeamScore(me.Team).ToString(), delta);
            _theirs.Show("Rivales", "", mode.TeamScore(3 - me.Team).ToString(), delta);
        }
        else
        {
            // El que hay que alcanzar o del que hay que escapar.
            Player other = ranking.FirstOrDefault(p => p != me);
            _mine.Show("Tú", $"{ranking.IndexOf(me) + 1}.º de {ranking.Count}", mode.Score(me).ToString(), delta);
            _theirs.Show(other?.DisplayName ?? "Nadie más", other == null ? "" : $"{ranking.IndexOf(other) + 1}.º", other == null ? "" : mode.Score(other).ToString(), delta);
        }
        // En Zombies no hay rivales: ninguno de los dos lados va de color.
        Color left = zombies ? Look.Well : Look.Blue, right = zombies ? Look.Well : Look.Red;
        foreach (var (half, color) in new[] { (_mine, left), (_theirs, right) })
            if (half.Box.GetThemeStylebox("panel") is StyleBoxFlat box && box.BgColor != color) box.BgColor = color;

        // Lo último ganado o gastado, un momento.
        if (zombies && me.Points != _points)
        {
            bool still = _changed > 0.5f && int.TryParse(_change.Text, out int so) && so > 0 == me.Points > _points;
            _change.Text = $"{me.Points - _points + (still ? int.Parse(_change.Text) : 0):+0;-0}"; // seguidas, se van sumando
            _change.AddThemeColorOverride("font_color", me.Points > _points ? Look.Green : Look.Phosphor);
            _changed = 1.4f;
        }
        _points = me.Points;
        _changed -= (float)delta;
        _change.Visible = zombies;
        _change.Modulate = new Color(1, 1, 1, Mathf.Clamp(_changed * 2, 0, 1));
        _strip.Show(session, me);
    }
}

/// <summary>
/// Las banderas, las zonas o cuántos quedan en pie, según el modo. Cada estado tiene su forma además de su color: lo
/// vuestro, un cuadrado; lo del rival, un rombo; lo de nadie, un aro.
/// </summary>
public partial class ObjectiveStrip : HBoxContainer
{
    private string _said = "";
    private readonly List<Control> _marks = new();

    public ObjectiveStrip()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 10);
    }

    public void Show(SessionSystem session, Player me)
    {
        GameStateManager state = session.GameState;
        string said = "";
        switch (session.Mode)
        {
            case CaptureFlagMode flags when me.Team != 0:
                said = $"flag|{FlagText(flags, state, me.Team, true)}|{FlagText(flags, state, 3 - me.Team, false)}";
                break;
            case DominationMode when me.Team != 0:
                said = $"zone|{state.ZoneOwners}|{state.ZoneProgress}|{me.Team}";
                break;
            case LastStandingMode:
                said = $"left|{session.AlivePlayers}";
                break;
        }
        Visible = said != "";
        if (said == _said) return;
        _said = said;
        Ui.Clear(this);
        string[] parts = said.Split('|');
        if (parts[0] == "flag")
            foreach (bool ours in new[] { true, false })
            {
                HBoxContainer row = Small(ours ? Look.Blue : Look.Red);
                row.AddChild(new MomentIcon(Sign.Flag, 24));
                Ui.Write(row, parts[ours ? 1 : 2], 23, Tone.Strong).AddThemeColorOverride("font_color", Colors.White);
            }
        if (parts[0] == "zone")
            for (int z = 0; z < DominationMode.Zones; z++)
                AddChild(new ZoneMark { Letter = DominationMode.Names[z], Owner_ = Mine(state.ZoneOwners >> z * 2 & 3, me.Team), Taking = Mine(state.ZoneProgress[z] > 0 ? 1 : state.ZoneProgress[z] < 0 ? 2 : 0, me.Team), Share = Mathf.Abs(state.ZoneProgress[z]) / 20f });
        if (parts[0] == "left") Ui.Write(Small(Look.Deep), parts[1] == "1" ? "Queda 1 en pie" : $"Quedan {parts[1]} en pie", 23, Tone.Strong);
    }

    private static Side Mine(int team, int my) => team == 0 ? Side.Nobody : team == my ? Side.Ours : Side.Theirs;

    private static string FlagText(CaptureFlagMode mode, GameStateManager state, int team, bool mine) =>
        mode.Holder(team) is { } holder ? $"La lleva {holder.DisplayName}" : state.FlagReturns[team - 1] is > 0 and var left ? $"En el suelo · {left}" : mine ? "En vuestra base" : "En su base";

    private HBoxContainer Small(Color color)
    {
        StyleBoxFlat box = Look.Flat(new Color(color, 0.95f), 3, 3);
        (box.ContentMarginLeft, box.ContentMarginRight) = (10, 12);
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", box);
        AddChild(panel);
        return Ui.Row(panel, 8);
    }
}

/// <summary>Una zona de Dominio: su letra sobre la forma de quien la tiene, y debajo cuánto lleva tomada.</summary>
public partial class ZoneMark : Control
{
    public string Letter { get; init; } = "A";
    public Side Owner_ { get; init; }
    /// <summary>Hacia quién va y cuánto lleva, de 0 a 1.</summary>
    public Side Taking { get; init; }
    public float Share { get; init; }

    public ZoneMark() => (MouseFilter, CustomMinimumSize) = (MouseFilterEnum.Ignore, new Vector2(56, 56));

    private static Color Of(Side side) => side switch { Side.Ours => Look.Blue, Side.Theirs => Look.Red, _ => Look.Deep };

    public override void _Draw()
    {
        var center = new Vector2(28, 24);
        Color edge = Look.Cream, fill = Of(Owner_);
        if (Owner_ == Side.Ours)
        {
            DrawRect(new Rect2(center - Vector2.One * 21, Vector2.One * 42), edge);
            DrawRect(new Rect2(center - Vector2.One * 18, Vector2.One * 36), fill);
        }
        else if (Owner_ == Side.Theirs)
        {
            Vector2[] Diamond(float r) => new[] { center + Vector2.Up * r, center + Vector2.Right * r, center + Vector2.Down * r, center + Vector2.Left * r };
            DrawColoredPolygon(Diamond(27), edge);
            DrawColoredPolygon(Diamond(23), fill);
        }
        else
        {
            DrawCircle(center, 21, edge, antialiased: true);
            DrawCircle(center, 18, fill, antialiased: true);
        }
        Font font = Look.Bold;
        DrawString(font, center + new Vector2(-font.GetStringSize(Letter, fontSize: 28).X / 2, 10), Letter, fontSize: 28, modulate: Colors.White);
        if (Share is <= 0 or >= 1) return;
        DrawRect(new Rect2(4, 49, 48, 7), Look.Deep);
        DrawRect(new Rect2(5, 50, 46 * Share, 5), Taking == Side.Ours ? Ui.Mate : Ui.Rival);
    }
}
