// Visuals > Screen > Game Button Text: a word for each of the game's buttons, and their font.

using System.Linq;

namespace HydralumMobile;

internal static class ButtonPages
{
    private static readonly Page FontPage = new("Button Font", p =>
    {
        p.Option("Normal", () => Platform.ButtonFont == "", () => UseFont(""));
        // The game's buttons have the Among Us font by themselves
        foreach (string font in Fonts.Ours.Where(f => f != Fonts.AmongUs).Concat(Fonts.Files))
        {
            string it = font;
            p.Option(Fonts.Name(it), () => Platform.ButtonFont == it, () => UseFont(it));
        }
    }, () => string.Join("/", Fonts.Files));

    internal static readonly Page Texts = new("Game Button Text", p =>
    {
        p.Link("Button Font", FontPage, () => Fonts.Name(Platform.ButtonFont));
        string group = null;
        for (int i = 0; i < GameButtons.All.Length; i++)
        {
            int it = i;
            if (GameButtons.All[i].Group != group) p.Heading(group = GameButtons.All[i].Group);
            p.Text(GameButtons.All[i].Name, () => Platform.ButtonText(it), v => Platform.SetButtonText(it, v), 16, null, GameButtons.Usual(i));
        }
    }) { Searchable = true };

    private static void UseFont(string font)
    {
        string wrong = Fonts.ChooseForButtons(font);
        if (wrong != null) MenuPlugin.Window.Say(wrong);
    }
}
