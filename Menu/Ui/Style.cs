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
    private static readonly Color greyPage = Hex(0x17191C), greyRail = Hex(0x101214), greyControl = Hex(0x34393F), greyPressed = Hex(0x2A2E33);
    private static readonly Color neonPage = Hex(0x14121C), neonRail = Hex(0x1D1829), neonControl = Hex(0x3E3358), neonPressed = Hex(0x3D2E59), neonTab = Hex(0x29213B);
    internal static Color SolidPage => Neon ? neonPage : greyPage;
    internal static Color SolidRail => Neon ? neonRail : greyRail;
    internal static Color SolidControl => Neon ? neonControl : greyControl;
    internal static Color Pressed => Neon ? neonPressed : greyPressed;
    internal static Color Tab => SeeThrough ? lightTab : neonTab;          // its title and categories
    private static readonly Color lightTab = new Color(1f, 1f, 1f, 0.1f);

    private static readonly Color clearStrip = Hex(0x101214, 0.6f), clearBehind = Hex(0x101214, 0.7f), neonBehind = Hex(0x14121C, 0.72f);
    internal static Color Strip => SeeThrough ? clearStrip : SolidRail;
    internal static float LogoAlpha => SeeThrough ? 0.5f : 1f;
    internal static Color Behind => SeeThrough ? Neon ? neonBehind : clearBehind : SolidPage;
    private static readonly Color solidMuted = Hex(0x9AA0A6), lightMuted = Hex(0xC9CDD1), solidLine = Hex(0x26292D), neonLine = Hex(0x2C2540), lightLine = new Color(1f, 1f, 1f, 0.13f);
    private static readonly Color lightControl = new Color(1f, 1f, 1f, 0.2f);     // always lighter than what shows through

    // How much shows through while there's a meeting or the chat behind the menu
    internal const float OverText = 0.93f;

    // From this Menu size on, the window uses its full share of the screen. Smaller ones make the window smaller too.
    internal const float FullFrom = 0.72f;
    internal static float Share => Mathf.Min(1f, Platform.SizeFactor / FullFrom);

    internal static Color Page => SeeThrough ? Color.clear : SolidPage;
    internal static Color Rail => SeeThrough ? Color.clear : SolidRail;
    internal static Color Control => SeeThrough ? lightControl : SolidControl;
    internal static Color Line => SeeThrough ? lightLine : Neon ? neonLine : solidLine;
    internal static Color Muted => SeeThrough ? lightMuted : solidMuted;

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

    internal static readonly Color Host = Hex(0xE3A63C);   // the HOST mark

    // Text follows the Text size setting; everything else only follows Menu size.
    internal static float TextSize => 16f * Platform.TextFactor;
    internal static float NoteSize => 12.5f * Platform.TextFactor;
    internal static float SmallSize => 14f * Platform.TextFactor;
    internal static float MarkSize => 11f * Platform.TextFactor;                       // HOST
    internal static float OneLine => 20f * Mathf.Max(1f, Platform.TextFactor);         // room for one line of text

    internal const float Bar = 44f;       // top bar
    internal const float RailWidth = 122f;
    internal const float Row = 50f;       // smallest row
    internal const float Pad = 16f;       // left and right edge of a row
    internal const float ButtonHeight = 38f;

    private static Color Hex(int rgb, float alpha = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);
}
