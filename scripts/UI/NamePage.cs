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
        VBoxContainer page = Ui.Screen(this, 36);
        Ui.Spring(page);
        page.AddChild(new Logo(13));
        VBoxContainer column = Ui.Card(page, "¿Cómo te llamas?", 680);
        var card = (Control)column.GetParent();
        (card.SizeFlagsHorizontal, card.SizeFlagsVertical) = (SizeFlags.ShrinkBegin, SizeFlags.ShrinkBegin);
        LineEdit name = Ui.Field(column, "Así te verán los demás. No se puede cambiar.", "", "de 3 a 16 letras o números", 16);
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
        go = Ui.Button(column, "EMPEZAR", Go, primary: true);
        Ui.Spring(page);
        HBoxContainer bottom = Ui.Row(page, 16);
        Ui.Small(bottom, "Usar otra cuenta", Online.Logout);
        Ui.Spring(bottom);
    }
}
