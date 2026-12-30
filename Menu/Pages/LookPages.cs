// Settings > Menu > Customize: more ways to make the touch menu your own.

using System.Linq;

namespace HydralumMobile;

internal static class LookPages
{
    private static readonly (string name, string color)[] Colors =
    {
        ("Normal", ""), ("Same as the Theme", Style.LikeTheme), ("Black", "#000000"), ("Navy", "#0B1F4B"), ("Teal", "#004D50"), ("Forest", "#12381F"),
        ("Purple", "#2E1650"), ("Wine", "#4A1022"), ("Brown", "#3B2414"), ("Slate", "#2B3645"),
    };

    private static string typed = "";

    private static readonly Page ColorPage = new("Background Color", p =>
    {
        foreach (var (name, color) in Colors) p.Option(name, () => Platform.BackColor == color, () => Platform.BackColor = color);
        p.Heading("Your own");
        p.Text("Custom Color", () => typed, s => typed = s, 7, "Type a hex color, like #004D50. Light ones are made darker.");
        p.Action("Use That Color", "Apply", () =>
        {
            if (Theme.ReadHex(typed, out string hex, out _)) Platform.BackColor = hex;
            else MenuPlugin.Window.Say("That's not a valid hex color.");
        });
    });

    private static string ColorName => Colors.FirstOrDefault(c => c.color == Platform.BackColor).name ?? Platform.BackColor;

    internal static readonly Page Customize = new("Customize", p =>
    {
        p.Heading("Background");
        p.Link("Background Color", ColorPage, () => ColorName);
        if (Platform.Transparent) p.Slider("Background Opacity", () => Platform.BackOpacity, v => Platform.BackOpacity = v, 0.2f, 1f, 0.05f, Percent);
        if (!Platform.Neon && !Platform.Compact) p.Switch("Outline", () => Platform.Outline, v => Platform.Outline = v, "A line around the menu in your theme's color.");

        p.Heading("Hydralum button");
        p.Slider("Logo Size", () => Platform.ButtonSize, v => Platform.ButtonSize = v, 0.6f, 1.6f, 0.05f, Percent);
        p.Slider("Logo Opacity", () => Style.LogoAlpha, v => Platform.ButtonOpacity = v, 0.1f, 1f, 0.05f, Percent);
    }, () => $"{Platform.Transparent} {Platform.Neon} {Platform.Compact}") { Searchable = true };

    private static string Percent(float v) => $"{v * 100f:F0}%";
}
