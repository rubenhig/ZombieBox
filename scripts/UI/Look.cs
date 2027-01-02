using Godot;
using System.Collections.Generic;

/// <summary>Sobre qué se escribe. Cada uno tiene su letra y sus colores (ver Look).</summary>
public enum Surface { Desk, Paper, Screen, Manual }

/// <summary>Cómo se escribe: los mismos nombres valen sobre cualquier superficie.</summary>
public static class Tone
{
    public const string Normal = "Label", Title = "TitleLabel", Strong = "StrongLabel", Quiet = "QuietLabel", Typed = "TypedLabel", Loud = "LoudLabel", Alert = "AlertLabel", Good = "GoodLabel";
}

/// <summary>
/// El aspecto de toda la interfaz: colores, letras y formas. Las pantallas no eligen colores: piden una pieza
/// (Ui) y un tono (Tone). Cambiar de estilo es cambiar este archivo. Reglas: docs/art-direction.md.
/// </summary>
public static class Look
{
    // --- Sala de control ---
    public static readonly Color Table = new("4b3a2b"), TableDark = new("31241a"), Well = new("2a1f16"), Deep = new("1a110b"),
        Case = new("cbb898"), CaseLow = new("a08a69"), CaseEdge = new("7d694c"), Glass = new("1d0e05"), Rim = new("2a2018"),
        Phosphor = new("ffb648"), PhosphorDim = new("d3953c"), Cream = new("ffe9c2"), Sand = new("cdb58f"),
        Manila = new("dcbd82"), Paper = new("f0e7d2"), Ink = new("2b2320"), InkQuiet = new("5f4d3e"), Seal = new("bf2f1d"), Leaf = new("3f6b1d"),
        Blue = new("1f55ad"), Red = new("a92a1b"), Photo = new("a9b4b5"), Green = new("9bd45c"), Board = new("7d5533");
    private static readonly Color Key = new("e9dcc0"), KeyLow = new("c9b690"), KeyEdge = new("7b684b"), Hot = new("ffd67c"), HotLow = new("ffae34"), HotEdge = new("9c5b10");

    // --- Manual del sujeto ---
    public static readonly Color Sheet = new("f3f4ee"), Print = new("14203a"), PrintQuiet = new("4c566c"), PrintBlue = new("2a6fdb"), PrintRed = new("cf3517"), Warn = new("ffc61a");

    // --- Letras ---
    private static readonly Dictionary<string, Font> Fonts = new();
    private static Font Load(string name) => Fonts.TryGetValue(name, out Font font) ? font
        : Fonts[name] = new FontVariation { BaseFont = GD.Load<Font>($"res://assets/fonts/{name}.ttf"), Fallbacks = new() { Symbols } };
    /// <summary>La de Godot: tiene los signos que les faltan a las demás.</summary>
    private static readonly Font Symbols = ThemeDB.FallbackFont;

    public static Font Body => Load("BarlowCondensed-SemiBold");
    public static Font Bold => Load("BarlowCondensed-Bold");
    public static Font Light => Load("BarlowCondensed-Medium");
    public static Font Typed => Load("B612Mono-Regular");
    /// <summary>La de las pantallas. Desde 28: más pequeña no se lee.</summary>
    public static Font Terminal => Load("VT323-Regular");
    public static Font Manual(int weight) => Fonts.TryGetValue($"Overpass{weight}", out Font font) ? font : Fonts[$"Overpass{weight}"] = new FontVariation
    {
        BaseFont = GD.Load<Font>("res://assets/fonts/Overpass.ttf"), Fallbacks = new() { Symbols }, SpacingTop = 4, SpacingBottom = -4, // se dibuja algo alta
        VariationOpentype = new() { [TextServerManager.GetPrimaryInterface().NameToTag("wght")] = weight },
    };

    /// <summary>Que también lo que se escribe a mano sobre la partida lleve esta letra.</summary>
    public static void UseEverywhere() => ThemeDB.FallbackFont = Body;

    // --- Temas ---
    private static readonly Dictionary<Surface, Theme> Themes = new();
    public static Theme For(Surface surface) => Themes.TryGetValue(surface, out Theme theme) ? theme : Themes[surface] = Build(surface);

    private static Theme Build(Surface surface)
    {
        var theme = new Theme { DefaultFontSize = 24 };
        void Write(string tone, Font font, Color color)
        {
            if (tone != Tone.Normal) theme.SetTypeVariation(tone, "Label");
            theme.SetFont("font", tone, font);
            theme.SetColor("font_color", tone, color);
        }
        void Tones(Font body, Font title, Font quiet, Font typed, Color text, Color soft, Color loud, Color alert, Color good)
        {
            theme.DefaultFont = body;
            Write(Tone.Normal, body, text);
            Write(Tone.Title, title, text);
            Write(Tone.Strong, title, text);
            Write(Tone.Quiet, quiet, soft);
            Write(Tone.Typed, typed, text);
            Write(Tone.Loud, title, loud);
            Write(Tone.Alert, title, alert);
            Write(Tone.Good, title, good);
        }

        switch (surface)
        {
            case Surface.Paper: Tones(Body, Bold, Light, Typed, Ink, InkQuiet, Seal, Seal, Leaf); break;
            case Surface.Screen:
                Tones(Terminal, Terminal, Terminal, Terminal, Phosphor, PhosphorDim, Cream, new Color("ff7a4a"), new Color("d8ff6a"));
                theme.DefaultFontSize = 30;
                theme.SetConstant("line_spacing", "Label", -8); // la de repuesto es más alta y separa de más
                // El resplandor del tubo.
                theme.SetColor("font_shadow_color", "Label", new Color("ff8a1a", 0.28f));
                theme.SetConstant("shadow_outline_size", "Label", 12);
                theme.SetConstant("shadow_offset_x", "Label", 0);
                theme.SetConstant("shadow_offset_y", "Label", 0);
                break;
            case Surface.Manual: Tones(Manual(600), Manual(900), Manual(600), Manual(700), Print, PrintQuiet, PrintBlue, PrintRed, new Color("1d7a3a")); break;
            default: Tones(Body, Bold, Light, Typed, Cream, Sand, Phosphor, new Color("ff7a62"), Green); break;
        }

        // Teclas: se pulsa lo que tiene relieve. En el manual, lo que tiene borde de tinta.
        bool manual = surface == Surface.Manual;
        Color keyInk = manual ? Print : Ink;
        void Buttons(string type, System.Func<string, StyleBox> box, Font font, Color color, int size)
        {
            if (type != "Button") theme.SetTypeVariation(type, "Button");
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) theme.SetStylebox(state, type, box(state));
            theme.SetStylebox("focus", type, new Ring());
            theme.SetFont("font", type, font);
            theme.SetFontSize("font_size", type, size);
            foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" }) theme.SetColor(state, type, color);
            theme.SetColor("font_disabled_color", type, new Color(color, 0.5f));
        }
        Font strong = manual ? Manual(900) : Bold;
        Buttons("Button", s => manual ? Plate(s, Sheet.Lightened(0.6f), 4, 14) : KeyCap(s, false, 6, 16), strong, keyInk, 27);
        Buttons(SmallKey, s => manual ? Plate(s, Sheet.Lightened(0.6f), 3, 8) : KeyCap(s, false, 4, 7), strong, keyInk, 23);
        Buttons(MainKey, s => manual ? Plate(s, Warn, 4, 14, 7) : KeyCap(s, true, 8, 16), strong, manual ? Print : Ink, 34);
        // Lo que se elige: plano, sobre el papel. Lo elegido lleva el marco rojo y, aparte, su aspa (Ui.Choose).
        Color edge = surface == Surface.Paper ? Ink : manual ? Print : Sand;
        Buttons(Choice, s => Frame(s, edge, false), Body, surface == Surface.Paper ? Ink : manual ? Print : Cream, 24);
        Buttons(Chosen, s => Frame(s, surface == Surface.Paper || manual ? Seal : Phosphor, true), Bold, surface == Surface.Paper ? Ink : manual ? Print : Cream, 24);
        // Una línea de una lista: se enciende entera al señalarla.
        Color light = surface == Surface.Screen ? Phosphor : surface == Surface.Desk ? new Color(Cream, 0.16f) : new Color(keyInk, 0.14f);
        Buttons(Line, s => Row(s is "normal" or "disabled" ? Colors.Transparent : light), surface == Surface.Screen ? Terminal : Body, surface == Surface.Screen ? Phosphor : surface == Surface.Desk ? Cream : keyInk, surface == Surface.Screen ? 31 : 24);
        Buttons(LineChosen, s => Row(surface == Surface.Screen ? Phosphor : keyInk), surface == Surface.Screen ? Terminal : Bold, surface == Surface.Screen ? Glass : surface == Surface.Desk ? Cream : surface == Surface.Paper ? Paper : Sheet, surface == Surface.Screen ? 31 : 24);
        if (surface == Surface.Screen)
            foreach (string state in new[] { "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) theme.SetColor(state, Line, Glass);

        // Casillas de escribir.
        bool bright = surface is Surface.Paper or Surface.Manual;
        StyleBoxFlat field = Flat(bright ? new Color(Colors.White, 0.5f) : Deep, 3, 12);
        field.SetBorderWidthAll(manual ? 3 : 2);
        field.BorderColor = manual ? Print : bright ? new Color(Ink, 0.55f) : new Color(Sand, 0.45f);
        theme.SetStylebox("normal", "LineEdit", field);
        theme.SetStylebox("focus", "LineEdit", new Ring());
        theme.SetFont("font", "LineEdit", surface == Surface.Paper ? Typed : manual ? Manual(700) : Body);
        theme.SetFontSize("font_size", "LineEdit", 23);
        theme.SetColor("font_color", "LineEdit", bright ? keyInk : Cream);
        theme.SetColor("caret_color", "LineEdit", bright ? keyInk : Phosphor);
        theme.SetColor("selection_color", "LineEdit", new Color(Phosphor, 0.5f));
        theme.SetColor("font_placeholder_color", "LineEdit", new Color(bright ? keyInk : Sand, 0.66f));

        // Barras y deslizadores.
        Color track = bright ? new Color(keyInk, 0.16f) : new Color(Deep, 0.9f);
        theme.SetStylebox("background", "ProgressBar", Flat(track, 3, 0));
        theme.SetStylebox("fill", "ProgressBar", Flat(bright ? keyInk : Green, 3, 0));
        theme.SetStylebox("slider", "HSlider", Flat(track, 4, 5));
        theme.SetStylebox("grabber_area", "HSlider", Flat(bright ? keyInk : Sand, 4, 5));
        theme.SetStylebox("grabber_area_highlight", "HSlider", Flat(bright ? Seal : Phosphor, 4, 5));
        foreach (string part in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) theme.SetStylebox(part, "VScrollBar", Flat(new Color(bright ? keyInk : Sand, part == "grabber" ? 0.4f : 0.7f), 4, 4));
        theme.SetStylebox("scroll", "VScrollBar", Flat(Colors.Transparent, 4, 4));

        StyleBoxFlat tip = Flat(Deep, 4, 10);
        tip.SetBorderWidthAll(2);
        tip.BorderColor = Sand;
        theme.SetStylebox("panel", "TooltipPanel", tip);
        theme.SetColor("font_color", "TooltipLabel", Cream);
        theme.SetStylebox("panel", "PanelContainer", surface switch { Surface.Paper => PaperSheet(), Surface.Manual => ManualSheet(), _ => DialogPlate() });
        return theme;
    }

    /// <summary>Clases de botón, además del normal: pequeño, el principal de la pantalla, algo que se elige y una línea de una lista.</summary>
    public const string SmallKey = "SmallKey", MainKey = "MainKey", Choice = "Choice", Chosen = "Chosen", Line = "LineKey", LineChosen = "LineKeyChosen";

    // --- Formas ---

    public static StyleBoxFlat Flat(Color color, int radius, int padding)
    {
        var box = new StyleBoxFlat { BgColor = color, DrawCenter = color.A > 0 };
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(padding);
        return box;
    }

    private static StyleBoxFlat Row(Color color)
    {
        StyleBoxFlat box = Flat(color, 3, 3);
        (box.ContentMarginLeft, box.ContentMarginRight) = (10, 10);
        return box;
    }

    /// <summary>Una tecla de consola: degradado, canto y sombra. La principal, encendida.</summary>
    private static Relief KeyCap(string state, bool hot, float depth, int padding)
    {
        bool down = state is "pressed" or "hover_pressed", off = state == "disabled";
        (Color top, Color low, Color side) = hot ? (Hot, HotLow, HotEdge) : (Key, KeyLow, KeyEdge);
        if (state == "hover") (top, low) = (top.Lightened(0.35f), low.Lightened(0.3f));
        if (off) (top, low, side) = (new Color("8f8068"), new Color("7d6f59"), new Color("55483a"));
        var box = new Relief
        {
            Top = top, Low = low, Side = side, Depth = depth, Sunk = down ? depth - 2 : 0, Radius = depth > 5 ? 10 : 7, Shine = new Color(1, 1, 1, off ? 0.1f : 0.55f),
            Shade = hot && !off ? new Color("ffad34", 0.4f) : new Color(0, 0, 0, 0.45f), ShadeSize = hot && !off ? 20 : depth + 3, ShadeDrop = hot && !off ? 0 : depth * 0.8f,
        };
        box.Pad(padding + 4, padding - 2, padding + 4, padding - 2 + depth);
        return box;
    }

    /// <summary>Plancha impresa del manual: borde de tinta y, la principal, una sombra dura.</summary>
    private static StyleBoxFlat Plate(string state, Color color, int border, int padding, int drop = 0)
    {
        StyleBoxFlat box = Flat(state is "hover" ? drop > 0 ? color.Lightened(0.35f) : new Color("ffe79a") : state is "pressed" or "hover_pressed" ? color.Darkened(0.12f) : color, 0, padding);
        box.SetBorderWidthAll(border);
        box.BorderColor = state == "disabled" ? new Color(Print, 0.4f) : Print;
        box.ContentMarginLeft = box.ContentMarginRight = padding + 8;
        if (drop > 0 && state is "normal" or "hover") (box.ShadowSize, box.ShadowOffset, box.ShadowColor) = (1, Vector2.One * drop, Print);
        return box;
    }

    /// <summary>Solo un marco, sin fondo.</summary>
    public static StyleBoxFlat Frame(Color color, int width, int radius = 9)
    {
        StyleBoxFlat box = Flat(Colors.Transparent, radius, 0);
        box.SetBorderWidthAll(width);
        box.BorderColor = color;
        return box;
    }

    private static StyleBoxFlat Frame(string state, Color edge, bool on)
    {
        StyleBoxFlat box = Flat(new Color(Colors.White, state is "hover" ? 0.34f : on ? 0.22f : 0.1f), 2, 10);
        box.SetBorderWidthAll(on ? 5 : 2);
        box.BorderColor = new Color(edge, on ? 1 : state == "hover" ? 1 : 0.5f);
        return box;
    }

    private static T Shaded<T>(T box, int size, float drop, float strength) where T : StyleBoxFlat
    {
        (box.ShadowSize, box.ShadowOffset, box.ShadowColor) = (size, new Vector2(0, drop), new Color(0, 0, 0, strength));
        return box;
    }

    /// <summary>Una hoja de papel sobre la mesa.</summary>
    public static StyleBoxFlat PaperSheet() => Shaded(Flat(Paper, 2, 24), 9, 5, 0.3f);

    /// <summary>Una hoja de instrucciones: blanca y con borde de tinta.</summary>
    public static StyleBoxFlat ManualSheet()
    {
        StyleBoxFlat box = Shaded(Flat(Sheet, 0, 26), 11, 6, 0.34f);
        box.SetBorderWidthAll(4);
        box.BorderColor = Print;
        return box;
    }

    public static StyleBoxFlat Folder(bool tab)
    {
        StyleBoxFlat box = tab ? Flat(Manila, 0, 8) : Shaded(Flat(Manila, 8, 20), 14, 9, 0.36f);
        if (!tab) { box.CornerRadiusTopLeft = 0; return box; }
        box.CornerRadiusTopLeft = box.CornerRadiusTopRight = 12;
        (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginBottom) = (20, 40, 2);
        return box;
    }

    public static Relief Clipboard()
    {
        var box = new Relief { Top = Board.Lightened(0.06f), Low = Board.Darkened(0.08f), Side = Board.Darkened(0.35f), Depth = 4, Radius = 14, Shine = new Color("b07f52"), Shade = new Color(0, 0, 0, 0.45f), ShadeSize = 16, ShadeDrop = 10 };
        box.Pad(20, 40, 20, 24);
        return box;
    }

    /// <summary>La carcasa de un monitor.</summary>
    public static Relief Bezel(bool small)
    {
        var box = new Relief
        {
            Top = Case, Low = CaseLow, Side = CaseEdge, Depth = small ? 3 : 5, Radius = small ? 14 : 26, Shine = new Color("efe0c4"),
            Shade = new Color(0, 0, 0, 0.42f), ShadeSize = small ? 8 : 16, ShadeDrop = small ? 6 : 10,
        };
        if (small) box.Pad(10, 10, 10, 7);
        else box.Pad(22, 22, 22, 15);
        return box;
    }

    /// <summary>Hundido en la mesa: lo que no es ni papel ni pantalla.</summary>
    public static StyleBoxFlat Hollow()
    {
        StyleBoxFlat box = Flat(Well, 12, 18);
        box.BorderWidthTop = 3;
        box.BorderWidthBottom = 1;
        box.BorderColor = Deep;
        return box;
    }

    /// <summary>En partida: una placa opaca, sin material ni sombras (ver Plates).</summary>
    public static StyleBoxFlat Plate(bool lit = false)
    {
        StyleBoxFlat box = Flat(new Color(Deep, 0.94f), 8, 14);
        (box.ContentMarginLeft, box.ContentMarginRight) = (20, 20);
        box.SetBorderWidthAll(3);
        box.BorderColor = lit ? Phosphor : new Color("a8967a");
        return box;
    }

    private static StyleBoxFlat DialogPlate()
    {
        StyleBoxFlat box = Plate();
        box.SetContentMarginAll(24);
        return box;
    }

    /// <summary>Cinta rotulada: equipos y títulos.</summary>
    public static StyleBoxFlat Tape(Color color)
    {
        StyleBoxFlat box = Shaded(Flat(color, 2, 6), 3, 2, 0.4f);
        (box.ContentMarginLeft, box.ContentMarginRight) = (16, 16);
        box.BorderWidthTop = 1;
        box.BorderColor = new Color(Colors.White, 0.25f);
        return box;
    }
}
