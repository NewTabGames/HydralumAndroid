// Every colour and size of the Android menu, in one place. Sizes are in dp (1 dp = 1/160 inch), so they are the
// same physical size on every phone; MenuWindow turns dp into pixels.

using UnityEngine;

namespace HydralumMobile;

internal static class Style
{
    // Transparent lets the game show through: one see-through box lies behind everything, and what's on it has no
    // background of its own. Grey text, buttons and lines get lighter there, to stay clear on any map.
    internal static bool SeeThrough;

    // Neon Menu has a dark purple of its own instead of the grey.
    internal static bool Neon;

    // The compact one is a flat dark grey, with everything smaller and closer together.
    internal static bool Compact;
    private static readonly Color compactPage = Hex(0x262626), compactControl = Hex(0x3F3F3F), compactPressed = Hex(0x4C4C4C);
    private static readonly Color greyPage = Hex(0x17191C), greyRail = Hex(0x101214), greyControl = Hex(0x34393F), greyPressed = Hex(0x2A2E33);
    private static readonly Color neonPage = Hex(0x14121C), neonRail = Hex(0x1D1829), neonControl = Hex(0x3E3358), neonPressed = Hex(0x3D2E59), neonTab = Hex(0x29213B);
    internal static Color SolidPage => own ? ownPage : Neon ? neonPage : Compact ? compactPage : greyPage;
    internal static Color SolidRail => own ? Color.Lerp(ownPage, Color.black, 0.3f) : Neon ? neonRail : Compact ? compactPage : greyRail;
    internal static Color SolidControl => own ? Color.Lerp(ownPage, Color.white, 0.2f) : Neon ? neonControl : Compact ? compactControl : greyControl;
    internal static Color Pressed => own ? Color.Lerp(ownPage, Color.white, 0.12f) : Neon ? neonPressed : Compact ? compactPressed : greyPressed;
    internal static Color Tab => SeeThrough ? lightTab : own ? Color.Lerp(ownPage, Color.white, 0.08f) : neonTab;          // its title and categories
    private static readonly Color lightTab = new Color(1f, 1f, 1f, 0.1f);

    private static readonly Color clearBehind = Hex(0x101214), neonBehind = Hex(0x14121C);
    internal static Color Strip => SeeThrough ? Faded(own ? SolidRail : clearBehind, Platform.BackOpacity - 0.1f) : SolidRail;
    internal static float LogoAlpha => Platform.ButtonOpacity > 0f ? Platform.ButtonOpacity : SeeThrough ? 0.5f : 1f;
    internal static Color Behind => SeeThrough ? Faded(own ? ownPage : Neon ? neonBehind : Compact ? compactPage : clearBehind, Platform.BackOpacity) : SolidPage;
    private static Color Faded(Color c, float alpha) => new(c.r, c.g, c.b, Mathf.Clamp01(alpha));
    private static readonly Color solidMuted = Hex(0x9AA0A6), lightMuted = Hex(0xC9CDD1), solidLine = Hex(0x26292D), neonLine = Hex(0x2C2540), lightLine = new Color(1f, 1f, 1f, 0.13f);
    private static readonly Color lightControl = new Color(1f, 1f, 1f, 0.2f);     // always lighter than what shows through

    // How much shows through while there's a meeting or the chat behind the menu
    internal const float OverText = 0.93f;

    // From this Menu size on, the window uses its full share of the screen. Smaller ones make the window smaller too.
    internal const float FullFrom = 0.72f;
    internal static float Share => ShareAt(Platform.SizeFactor);
    internal static float ShareAt(float size) => Mathf.Min(1f, size / FullFrom);

    internal static Color Page => SeeThrough ? Color.clear : SolidPage;
    internal static Color Rail => SeeThrough ? Color.clear : SolidRail;
    internal static Color Control => SeeThrough ? lightControl : SolidControl;
    internal static Color Line => SeeThrough || own ? lightLine : Neon ? neonLine : solidLine;
    internal static Color Muted => SeeThrough || own || Compact ? lightMuted : solidMuted;

    // Background Color: one that was picked, or the theme's. Darkened, so the text on it can always be read.
    internal const string LikeTheme = "theme";
    private const float Lightest = 0.13f, Strongest = 0.4f;      // a pure blue is dark, but still glaring
    private static bool own;
    private static Color ownPage;

    internal static void TakeColor()
    {
        string picked = Platform.BackColor;
        own = picked != "";
        if (!own) return;
        Color c = Theme.First;
        if (picked != LikeTheme && !Theme.ReadHex(picked, out _, out c)) { own = false; return; }
        float less = Mathf.Min(1f, Mathf.Min(Lightest / Mathf.Max(Theme.Light(c), 0.001f), Strongest / Mathf.Max(c.maxColorComponent, 0.001f)));
        ownPage = new Color(c.r * less, c.g * less, c.b * less);
    }

    // Round corners on everything. Boxes that only repeat the colour behind them are left out then, because their
    // square corners would cover the round ones underneath.
    internal static bool Rounded;
    internal const float PanelRadius = 16f, ButtonRadius = 12f;
    internal static Color Over(Color sameAsBehind) => Rounded ? Color.clear : sameAsBehind;

    internal static readonly Color Text = Hex(0xECEDEE);
    internal static readonly Color DarkText = Hex(0x101214);      // on a light accent colour
    internal static readonly Color Knob = Hex(0xF4F5F6);

    // The one accent colour: switches that are on, the current tab, headings and buttons. This is only a marker, not a
    // colour that can be seen: Kit.Paint hands what gets it to Theme, which gives it the theme's colour.
    internal static readonly Color Accent = new Color(-1f, -1f, -1f, 1f);
    internal static readonly Color DarkAccent = new Color(-2f, -2f, -2f, 1f);
    internal static Color OnAccent => Theme.DarkText ? DarkText : Text;

    internal static readonly Color Red = Hex(0xFF4040);
    internal static readonly Color Host = Hex(0xE3A63C);   // the HOST mark

    // Text follows the Text size setting; everything else only follows Menu size.
    internal static float TextSize => (Compact ? 14.5f : 16f) * Platform.TextFactor;
    internal static float NoteSize => (Compact ? 11.5f : 12.5f) * Platform.TextFactor;
    internal static float SmallSize => (Compact ? 13f : 14f) * Platform.TextFactor;
    internal static float MarkSize => 11f * Platform.TextFactor;                       // HOST
    internal static float OneLine => 20f * Mathf.Max(1f, Platform.TextFactor);         // room for one line of text

    internal const float Bar = 44f;       // top bar
    internal const float RailWidth = 122f;
    internal static float Row => Compact ? 34f : 50f;       // smallest row
    internal static float Pad => Compact ? 10f : 16f;       // left and right edge of a row
    internal static float ButtonHeight => Compact ? 30f : 38f;

    private static Color Hex(int rgb, float alpha = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
}
