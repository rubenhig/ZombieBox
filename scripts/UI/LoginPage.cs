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
        Ui.Page(this);
        HomePage.MainMonitor(this, 48, 36, 1150, 860).Subject.Text = "SIN IDENTIFICAR\nEL OTRO, TAMPOCO";
        Ui.Put(this, Ui.BigKey(null, "Jugar sin conexión", "Zombies y partidas con bots, sin cuenta", () => Offline()).Key, 48, 926, 560, 110);
        Ui.Put(this, Ui.Button(null, "Salir", () => GetTree().Quit()), 998, 945, 200, 72);

        VBoxContainer form = Ui.Folder(this, "Ficha de ingreso", 1238, 30, 634, 1014, 16);
        HBoxContainer tabs = Ui.Row(form);
        _enter = Ui.Tile(tabs, new Vector2(0, 62), true, () => Show(false));
        _create = Ui.Tile(tabs, new Vector2(0, 62), false, () => Show(true));
        (_enter.Text, _create.Text) = ("Entrar", "Crear cuenta");
        _enter.SizeFlagsHorizontal = _create.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _hint = Ui.Write(form, "", 25);
        _name = Ui.Field(form, "Nombre de jugador", PlayerSettings.Name.Replace(" ", ""), "de 3 a 16 letras o números", 16);
        _email = Ui.Field(form, "Correo", "", "tu@correo.com", 254);
        _password = Ui.Field(form, "Contraseña", "", "8 caracteres o más", 128);
        _password.Secret = true;
        foreach (LineEdit f in new[] { _name, _email, _password }) f.TextSubmitted += _ => Go();
        Ui.Spring(form);
        form.AddChild(new Stamp("Voluntario", 30, -4) { SizeFlagsHorizontal = SizeFlags.ShrinkEnd });
        Ui.Spring(form);
        _go = Ui.Button(form, "", Go, primary: true);
        _go.CustomMinimumSize = new Vector2(0, 90);
        _google = Ui.Button(form, "Entrar con Google", Google);
        _google.CustomMinimumSize = new Vector2(0, 68);
        AddChild(new UpdateNotice());
        Show(creating: false);
    }

    private void Show(bool creating)
    {
        _creating = creating;
        ((Control)_name.GetParent()).Visible = creating;
        _hint.Text = creating ? "Con tu cuenta tendrás amigos, estadísticas y logros." : "Qué bien verte otra vez.";
        _go.Text = creating ? "Crear cuenta" : "Entrar";
        Ui.Choose(_enter, !creating);
        Ui.Choose(_create, creating);
    }

    /// <summary>Con el navegador abierto se puede volver a pulsar, por si se ha cerrado sin querer.</summary>
    private async void Google()
    {
        _google.Text = "Sigue en el navegador… (pulsa para abrirlo otra vez)";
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
