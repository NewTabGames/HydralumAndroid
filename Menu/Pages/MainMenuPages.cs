// Visuals > Screen > Main Menu: how the game's main menu looks. Malum does the work (its MainMenuLook).

using System.IO;
using System.Linq;
using Look = MalumMenu.MainMenuLook;
using Images = MalumMenu.Pictures;

namespace HydralumMobile;

internal static class MainMenuPages
{
    private static readonly (string name, string hex)[] Colors =
    {
        ("Normal", ""), ("Red", "#F0323C"), ("Orange", "#FF8A1E"), ("Yellow", "#FFD633"), ("Green", "#3CDC50"),
        ("Blue", "#328CFF"), ("Purple", "#9650FF"), ("Pink", "#FF6EC8"), ("White", "#F0F0F0"), ("Black", "#262626"),
    };

    private static string typed = "";

    private static readonly Page ColorPage = new("Button Color", p =>
    {
        foreach (var (name, hex) in Colors) p.Option(name, () => Look.ButtonColor == hex, () => Look.ButtonColor = hex);
        p.Heading("Your own");
        p.Text("Custom Color", () => typed, s => typed = s, 7, "Type a hex color, like #FF8800.");
        p.Action("Use That Color", "Apply", () =>
        {
            if (Theme.ReadHex(typed, out string hex, out _)) Look.ButtonColor = hex;
            else Say("That's not a valid hex color.");
        });
    });

    private static readonly Page FontPage = new("Button Font", p =>
    {
        p.Option("Normal", () => Look.ButtonFont == "", () => UseFont(""));
        foreach (string font in Fonts.Ours.Where(f => f != Fonts.AmongUs).Concat(Fonts.Files))
        {
            string it = font;
            p.Option(Fonts.Name(it), () => Look.ButtonFont == it, () => UseFont(it));
        }
    }, () => string.Join("/", Fonts.Files));

    private static readonly Page TextPage = new("Button Text", p =>
    {
        for (int i = 0; i < Look.Buttons.Length; i++)
        {
            int it = i;
            p.Text(Look.Buttons[i], () => Look.Word(it), v => Look.SetWord(it, v), 16, null, Look.Buttons[i]);
        }
        p.Action("Clear All", "Clear", Look.ClearWords).Sure();
    });

    private static readonly Page BackgroundPage = new("Background Picture", p => Pictures(p, false), () => Now(Look.Background));
    private static readonly Page ProfilePage = new("Profile Picture", p => Pictures(p, true), () => Now(Look.ProfilePicture));

    internal static readonly Page Main = new("Main Menu", p =>
    {
        p.Switch("Clean Look", () => Look.CleanLook, v => Look.CleanLook = v, "Hides the ship around the buttons.");

        p.Heading("Buttons");
        p.Link("Button Color", ColorPage, () => Colors.FirstOrDefault(c => c.hex == Look.ButtonColor).name ?? Look.ButtonColor);
        p.Link("Button Font", FontPage, () => Fonts.Name(Look.ButtonFont));
        p.Link("Button Text", TextPage);

        p.Heading("Behind the buttons");
        p.Switch("Floating Crewmates", () => Look.Crewmates, v => Look.Crewmates = v);
        Slide(p, "Crewmate Amount", Look.CrewAmount, 1f, "0");
        Slide(p, "Crewmate Size", Look.CrewSize, 0.05f, "0.00x");
        Slide(p, "Crewmate Speed", Look.CrewSpeed, 0.1f, "0.0x");
        p.Switch("Stars", () => Look.Stars, v => Look.Stars = v);
        Slide(p, "Star Amount", Look.StarAmount, 50f, "0");

        p.Heading("Pictures");
        p.Link("Background Picture", BackgroundPage, () => PictureName(Look.Background));
        p.Link("Profile Picture", ProfilePage, () => PictureName(Look.ProfilePicture), "On the round light in the top corner until you move it.");

        p.Heading("Reset");
        p.Action("Reset Main Menu", "Reset", Look.ResetAll).Sure();
    }) { Searchable = true };

    private static void Slide(PageBuilder p, string name, Look.Amount amount, float step, string format) =>
        p.Slider(name, () => amount.Value, v => amount.Value = v + 0f, amount.Min, amount.Max, step, v => v.ToString(format, System.Globalization.CultureInfo.InvariantCulture));      // + 0: no "-0%"

    // ---- pictures ----------------------------------------------------------------------------------------------------

    private static string Now(string chosen) => string.Join("/", Images.RefreshFiles()) + "/" + chosen;

    private static string PictureName(string file) => file.Length == 0 ? "None" : Path.GetFileNameWithoutExtension(file);

    private static void Pictures(PageBuilder p, bool profile)
    {
        p.Action("Your own picture", "Add", () => { if (!Platform.OpenPicker("AddPictureActivity")) Say("Install the newest Hydralum app to add pictures."); });
        p.Heading("Pictures");
        p.Option("None", () => Chosen(profile) == "", () => Use(profile, ""));
        string[] files = Images.RefreshFiles();
        foreach (string file in files)
        {
            string it = file;
            p.Option(PictureName(it), () => Chosen(profile) == it, () => Use(profile, it));
        }
        if (files.Contains(Chosen(profile))) p.Action("Delete This Picture", "Delete", () => Delete(Chosen(profile))).Sure();

        p.Heading("Placement");
        Look.Placing place = profile ? Look.ProfilePlace : Look.BackgroundPlace;
        Slide(p, "Size", place.Size, 0.05f, "0.00x");
        Slide(p, "Left/Right", place.Across, 0.01f, "0%");
        Slide(p, "Up/Down", place.Up, 0.01f, "0%");
        Slide(p, "Rotate", place.Turn, 1f, "0");
        Slide(p, "Opacity", place.Solid, 0.05f, "0%");
        p.Action("Reset Placement", "Reset", place.Reset);
    }

    private static string Chosen(bool profile) => profile ? Look.ProfilePicture : Look.Background;

    private static void Use(bool profile, string file)
    {
        if (profile) Look.ProfilePicture = file;
        else Look.Background = file;
        said = null;
    }

    private static void Delete(string file)
    {
        if (Look.Background == file) Look.Background = "";
        if (Look.ProfilePicture == file) Look.ProfilePicture = "";
        try { File.Delete(Path.Combine(Images.Dir, Path.GetFileName(file))); }
        catch (System.Exception ex) { Platform.LogError($"Deleting a picture: {ex.Message}"); }
    }

    // ---- what went wrong ---------------------------------------------------------------------------------------------

    private static string said;

    private static void UseFont(string font)
    {
        Look.ButtonFont = font;
        said = null;
    }

    // Fonts and pictures are only loaded once the main menu is there, so that's when it's known.
    internal static void Tick()
    {
        string wrong = Look.FontProblem ?? Look.BackgroundProblem ?? Look.ProfileProblem;
        if (wrong == said) return;
        said = wrong;
        if (wrong != null) Say(wrong);
    }

    private static void Say(string message) => MenuPlugin.Window.Say(message);
}
