using Godot;
using System;

/// <summary>Entrar con una cuenta o crearla. Sin ella solo se puede jugar sin conexión.</summary>
public partial class LoginPage : Control
{
    public Action<string> Say { get; set; }
    public Action Offline { get; set; }

    private LineEdit _name, _email, _password;
    private Button _go, _enter, _create, _google;
    private Label _hint;
    private bool _creating, _busy;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        VBoxContainer page = Ui.Screen(this, 36);
        page.AddChild(new UpdateNotice());
        Ui.Spring(page);
        page.AddChild(new Logo(13));
        VBoxContainer column = Ui.Card(page, "", 680);
        ((Control)column.GetParent()).SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        ((Control)column.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        column.AddThemeConstantOverride("separation", 18);

        HBoxContainer tabs = Ui.Row(column);
        _enter = Ui.Tile(tabs, new Vector2(0, 58), true, () => Show(false));
        _create = Ui.Tile(tabs, new Vector2(0, 58), false, () => Show(true));
        (_enter.Text, _create.Text) = ("ENTRAR", "CREAR CUENTA");
        _enter.SizeFlagsHorizontal = _create.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _hint = Ui.Label(column, "", 20, Ui.Muted);
        _name = Ui.Field(column, "Nombre de jugador", PlayerSettings.Name.Replace(" ", ""), "de 3 a 16 letras o números", 16);
        _email = Ui.Field(column, "Correo", "", "tu@correo.com", 254);
        _password = Ui.Field(column, "Contraseña", "", "8 caracteres o más", 128);
        _password.Secret = true;
        foreach (LineEdit f in new[] { _name, _email, _password }) f.TextSubmitted += _ => Go();
        _go = Ui.Button(column, "", Go, primary: true);
        _go.CustomMinimumSize = new Vector2(0, 68);
        Ui.Label(column, "o", 20, Ui.Muted, HorizontalAlignment.Center);
        _google = Ui.Button(column, "Entrar con Google", Google);
        _google.CustomMinimumSize = new Vector2(0, 62);
        Ui.Spring(page);
        HBoxContainer bottom = Ui.Row(page, 16);
        Ui.Small(bottom, "Jugar sin conexión", () => Offline());
        Ui.Small(bottom, "Salir", () => GetTree().Quit());
        Ui.Spring(bottom);
        Show(creating: false);
    }

    private void Show(bool creating)
    {
        _creating = creating;
        ((Control)_name.GetParent()).Visible = creating;
        _hint.Text = creating ? "Con tu cuenta tendrás amigos, estadísticas y logros." : "Qué bien verte otra vez.";
        _go.Text = creating ? "CREAR CUENTA" : "ENTRAR";
        Ui.Choose(_enter, !creating);
        Ui.Choose(_create, creating);
    }

    /// <summary>Con el navegador abierto se puede volver a pulsar, por si se ha cerrado sin querer.</summary>
    private async void Google()
    {
        _google.Text = "Sigue en el navegador…  (pulsa para abrirlo otra vez)";
        Say("");
        int mine = ++_asked;
        try { await Online.LoginWithGoogle(); }
        catch (Exception e) { if (IsInstanceValid(this) && mine == _asked) Say(Online.Explain(e)); }
        if (IsInstanceValid(this) && IsInstanceValid(_google) && mine == _asked) _google.Text = "Entrar con Google";
    }

    private int _asked;

    public override void _ExitTree() => Online.StopWaiting();

    private async void Go()
    {
        if (_busy) return;
        _busy = _go.Disabled = true;
        Say("");
        try { await (_creating ? Online.Register(_name.Text, _email.Text, _password.Text) : Online.Login(_email.Text, _password.Text)); }
        catch (Exception e) { if (IsInstanceValid(this)) Say(Online.Explain(e)); }
        if (IsInstanceValid(this) && IsInstanceValid(_go)) _busy = _go.Disabled = false;
    }
}
