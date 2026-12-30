using Godot;
using System;
using System.Threading.Tasks;

/// <summary>Entrar con una cuenta o crearla. Sin ella solo se puede jugar sin conexión.</summary>
public partial class LoginPage : Control
{
    public Action<string> Say { get; set; }
    public Action Offline { get; set; }

    private LineEdit _name, _email, _password, _backend;
    private Button _go, _switch;
    private bool _creating, _busy;
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var center = Ui.Full(this, new CenterContainer { MouseFilter = MouseFilterEnum.Ignore });
        VBoxContainer column = Ui.Card(center, "", 560);
        column.AddThemeConstantOverride("separation", 16);
        Ui.Label(column, "ZombieBox", 72, Ui.Accent, HorizontalAlignment.Center);
        _name = Ui.Field(column, "Nombre (el que verán los demás)", PlayerSettings.Name.Replace(" ", ""), "de 3 a 16 letras o números", 16);
        _email = Ui.Field(column, "Correo", "", "", 254);
        _password = Ui.Field(column, "Contraseña", "", "8 caracteres o más", 128);
        _password.Secret = true;
        foreach (LineEdit f in new[] { _name, _email, _password }) f.TextSubmitted += _ => Go();
        _go = Ui.Button(column, "", Go, primary: true);
        _switch = Ui.Button(column, "", () =>
        {
            Show(!_creating);
            Say("");
        });
        Ui.Button(column, "Jugar sin conexión", () => Offline());
        _backend = Ui.Field(column, "Servidor", PlayerSettings.Backend, "http://…", 253);
        Show(creating: false);
    }

    private void Show(bool creating)
    {
        _creating = creating;
        ((Control)_name.GetParent()).Visible = creating;
        _go.Text = creating ? "Crear cuenta" : "Entrar";
        _switch.Text = creating ? "Ya tengo cuenta" : "Crear una cuenta";
    }

    private async void Go()
    {
        if (_busy) return;
        PlayerSettings.Backend = _backend.Text.Trim().TrimEnd('/');
        PlayerSettings.Save();
        _busy = _go.Disabled = true;
        Say("");
        try { await (_creating ? Online.Register(_name.Text, _email.Text, _password.Text) : Online.Login(_email.Text, _password.Text)); }
        catch (Exception e) { if (IsInstanceValid(this)) Say(Online.Explain(e)); }
        if (IsInstanceValid(this) && IsInstanceValid(_go)) _busy = _go.Disabled = false;
    }
}
