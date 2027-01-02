using Godot;
using System;

/// <summary>La primera vez que se entra con Google: elegir cómo te verán los demás.</summary>
public partial class NamePage : Control
{
    public Action<string> Say { get; set; }
    private Online Online => GetNode<Online>("/root/Online");

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Ui.Page(this);
        HomePage.MainMonitor(this, 48, 36, 1150, 860).Subject.Text = "FALTA EL NOMBRE\nEL OTRO TENÍA UNO";
        Ui.Put(this, Ui.Button(null, "Usar otra cuenta", Online.Logout), 48, 940, 300, 76);

        VBoxContainer form = Ui.Folder(this, "Ficha de ingreso", 1238, 30, 634, 520, 16);
        Ui.Write(form, "¿Cómo te llamas?", 44, Tone.Title);
        LineEdit name = Ui.Field(form, "Así te verán los demás. No se puede cambiar.", "", "de 3 a 16 letras o números", 16);
        Button go = null;
        async void Go()
        {
            if (go.Disabled) return;
            go.Disabled = true;
            Say("");
            try { await Online.ChooseName(name.Text); }
            catch (Exception e) { if (IsInstanceValid(this)) Say(Online.Explain(e)); }
            if (IsInstanceValid(go)) go.Disabled = false;
        }
        name.TextSubmitted += _ => Go();
        Ui.Spring(form);
        go = Ui.Button(form, "Empezar", Go, primary: true);
        go.CustomMinimumSize = new Vector2(0, 90);
    }
}
