using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Lo que se acaba de conseguir con una jugada, entre el marcador y el personaje: a quién se ha eliminado, cuántos
/// van seguidos y, encima, la medalla si la hay. Una baja suelta dura menos de un segundo. La primera vez que sale una
/// medalla explica por qué; después, solo su nombre.
/// </summary>
public partial class MedalPopup : Control
{
    /// <summary>Lo que dura cada una, y lo que dura si hay más esperando o si además hay que leerla.</summary>
    private const double Seconds = 1.6, HurriedSeconds = 0.9, ReadingSeconds = 2.4;
    /// <summary>Lo que dura el nombre, y si es una jugada de varias.</summary>
    private const double KillSeconds = 0.9, BurstSeconds = 1.3;
    /// <summary>Las que se enseñan de una misma baja, y lo que puede esperar una: después ya no se sabe de qué jugada es.</summary>
    private const int MostAtOnce = 2;
    private const double StaleSeconds = 3;
    /// <summary>Lo que ocupa la medalla, lo que ocupa el nombre y dónde va si su sitio está cogido.</summary>
    private const float CardRoom = 94, NameRoom = 98;

    private static readonly HashSet<int> Explained = new();
    private readonly Queue<(int Medal, double Since)> _waiting = new();
    private Label _title, _why, _name, _streak, _burst;
    private PanelContainer _card, _square;
    private VBoxContainer _kill;
    private double _left, _age, _killLeft, _killAge, _now;
    private float _cardClear = 1, _killClear = 1;

    /// <summary>Cada vez que sale una.</summary>
    public Action Shown { get; set; } = () => { };
    public int Count { get; private set; }
    public string Title => _title.Text;
    /// <summary>Hasta dónde llega lo escrito bajo el reloj, y dónde está el personaje en la pantalla.</summary>
    public Func<float> Top { get; set; } = () => 0;
    public Func<Vector2?> Character { get; set; } = () => null;
    /// <summary>Lo que no se puede tapar: los rivales a la vista y la mirilla.</summary>
    public Func<IEnumerable<Vector2>> Busy { get; set; } = Array.Empty<Vector2>;
    /// <summary>Si en el sitio de la medalla hay otro aviso.</summary>
    public Func<bool> Taken { get; set; } = () => false;
    /// <summary>Si se está viendo el nombre de alguien. Para las pruebas.</summary>
    public string Fallen => _killLeft > 0 ? _name.Text : "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        (_title, _why) = Plates.Notice(this, new MomentIcon(Sign.Star), "", "");
        _card = GetChild<PanelContainer>(-1);
        _square = _card.GetChild(0).GetChild<PanelContainer>(0);
        _square.SizeFlagsVertical = SizeFlags.Fill;

        _kill = Ui.Column(this, 2);
        _kill.Alignment = BoxContainer.AlignmentMode.Begin;
        HBoxContainer plate = Plates.Plate(_kill, lit: true, separation: 12);
        var sheet = plate.GetParent<PanelContainer>();
        sheet.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        StyleBoxFlat box = Look.Plate(true);
        (box.ContentMarginTop, box.ContentMarginBottom, box.ContentMarginLeft, box.ContentMarginRight) = (2, 2, 14, 16);
        sheet.AddThemeStyleboxOverride("panel", box);
        plate.AddChild(new MomentIcon(Sign.Cross, 24) { Color = Ui.Danger });
        _name = Ui.Write(plate, "", 32, Tone.Title);
        _streak = Ui.Title(plate, "", 32, Look.Phosphor);
        _burst = Ui.Title(_kill, "", 40, Look.Phosphor, HorizontalAlignment.Center).Outlined();
        foreach (Control part in new Control[] { _card, _kill })
        {
            part.SetAnchorsPreset(LayoutPreset.CenterTop);
            part.GrowHorizontal = GrowDirection.Both;
            part.Modulate = Colors.Transparent;
        }
    }

    /// <summary>Las que se acaban de ganar con una jugada. Salen las que más dicen; todas cuentan igual al final.</summary>
    public void Show(int[] medals)
    {
        foreach (int i in medals.Where(i => i >= 0 && i < Medal.All.Length).Order().Take(MostAtOnce)) _waiting.Enqueue((i, _now));
    }

    /// <summary>Ha eliminado a alguien.</summary>
    /// <param name="streak">Las que lleva sin morir.</param>
    /// <param name="burst">Cómo se llama la jugada, o vacío si es una suelta.</param>
    public void Kill(string name, int streak, string burst)
    {
        (_name.Text, _streak.Text, _burst.Text) = (name, $"×{streak}", burst);
        _streak.Visible = streak > 1;
        _burst.Visible = burst != "";
        (_killLeft, _killAge) = (burst == "" ? KillSeconds : BurstSeconds, 0);
        Place(_kill, PlaceFor(Size, Top(), Character()) + CardRoom);
    }

    /// <summary>Lo que ocupa todo junto, y lo que se deja libre alrededor del personaje: por arriba está su cuerpo.</summary>
    private static readonly Vector2 Room = new(720, 186);
    private const float Above = 102, Below = 60;

    /// <summary>A qué altura sale: justo bajo el reloj o, si ahí está el personaje, debajo de él.</summary>
    public static float PlaceFor(Vector2 screen, float top, Vector2? character)
    {
        float y = top + 14;
        if (character is not { } at || Mathf.Abs(at.X - screen.X / 2) > Room.X / 2 + 40) return y;
        return y + Room.Y > at.Y - Above && y < at.Y + Below ? at.Y + Below : y;
    }

    private static void Place(Control what, float y)
    {
        (what.OffsetTop, what.OffsetBottom, what.OffsetLeft, what.OffsetRight) = (y, y, 0, 0);
        what.ResetSize();
    }

    public void Clear()
    {
        _waiting.Clear();
        _left = _killLeft = 0;
    }

    public override void _Process(double delta)
    {
        _now += delta;
        _left -= delta;
        _age += delta;
        _killLeft -= delta;
        _killAge += delta;
        while (_waiting.Count > 0 && _now - _waiting.Peek().Since > StaleSeconds) _waiting.Dequeue();
        if (_left <= 0 && _waiting.Count > 0) Next();
        Step(_card, _left, _age, 0.3f, ref _cardClear, delta);
        Step(_kill, _killLeft, _killAge, 0.5f, ref _killClear, delta);
    }

    private void Step(Control what, double left, double age, float extra, ref float clear, double delta)
    {
        what.Visible = left > 0;
        if (left <= 0) return;
        what.PivotOffset = what.Size / 2;
        what.Scale = Vector2.One * Popping.Scale(age, extra);
        clear = Popping.Clear(what.GetGlobalRect().Grow(12), Busy(), clear, delta);
        what.Modulate = new Color(1, 1, 1, Popping.Fade(left) * clear);
    }

    private void Next()
    {
        int index = _waiting.Dequeue().Medal;
        // Con otra esperando no da tiempo a leer: ya se explicará la próxima vez.
        bool hurried = _waiting.Count > 0, isNew = !hurried && Explained.Add(index);
        _title.Text = Medal.All[index].Title;
        _why.Text = Medal.All[index].Description;
        _why.Visible = isNew;
        foreach (Node old in _square.GetChildren()) old.QueueFree();
        _square.AddChild(Picture(Medal.All[index].Id));
        (_left, _age) = (hurried ? HurriedSeconds : isNew ? ReadingSeconds : Seconds, 0);
        Place(_card, PlaceFor(Size, Top(), Character()) + (Taken() ? CardRoom + NameRoom : 0));
        Count++;
        Shown();
    }

    /// <summary>La foto de lo que se ha usado, o un dibujo.</summary>
    private static Control Picture(string medal)
    {
        Control picture = medal switch
        {
            "smoke" => Photos.Gadget(Gadget.Smoke), Medal.Lookout => Photos.Gadget(Gadget.Camera),
            Medal.Flag => new MomentIcon(Sign.Flag), "guard" => new MomentIcon(Sign.Zone), _ => new MomentIcon(Sign.Star),
        };
        picture.CustomMinimumSize = new Vector2(58, 58);
        return picture;
    }
}
