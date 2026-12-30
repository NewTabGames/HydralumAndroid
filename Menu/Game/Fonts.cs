// The menu's own font (Settings > Menu > Font): the game's, the one on the game's KILL button, one that comes with the
// menu (tools/make-fonts.py), or a file from the Fonts folder. The same ones can go on the game's buttons (GameButtons.cs);
// the rest of the game's text stays the same.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using TMPro;
using UnityEngine;

namespace HydralumMobile;

internal static class Fonts
{
    internal const string AmongUs = "Among Us";

    // These come with the menu. A file's name always has its .ttf or .otf, so they can't be mixed up.
    internal static readonly string[] Ours = { AmongUs, "Minecraft", "Bubble", "Rounded", "Sci-Fi", "Doodle" };

    private static readonly Dictionary<string, TMP_FontAsset> loaded = new();
    private static TMP_FontAsset game;
    private static string[] files = Array.Empty<string>();
    private static float nextLook;

    private static string Folder => Path.Combine(Paths.ConfigPath, "Hydralum", "Fonts");

    // The font files there are now. Looked up again once a second while the page is open.
    internal static string[] Files
    {
        get
        {
            if (Time.unscaledTime < nextLook) return files;
            nextLook = Time.unscaledTime + 1f;
            try
            {
                files = Directory.Exists(Folder)
                    ? Directory.GetFiles(Folder).Select(Path.GetFileName).Where(f => f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray()
                    : Array.Empty<string>();
            }
            catch (Exception ex) { Platform.LogError($"Fonts: {ex.Message}"); }
            return files;
        }
    }

    internal static string Name(string font) => font.Length == 0 ? "Normal" : Ours.Contains(font) ? font : Path.GetFileNameWithoutExtension(font);

    // null when it worked, otherwise what went wrong.
    internal static string Choose(string font)
    {
        try
        {
            Load(font);
            Platform.FontName = font;
            return null;
        }
        catch (Exception ex)
        {
            Platform.LogError($"Font {font}: {ex}");
            return ex is InvalidOperationException ? ex.Message : "That font couldn't be loaded.";
        }
    }

    // For drawing the menu: the chosen font, or the game's when that doesn't work (any more).
    internal static TMP_FontAsset Current(TMP_FontAsset gameFont)
    {
        game = gameFont;
        string font = Platform.FontName;
        if (font.Length == 0) return game;
        if (Platform.FontTrying && !loaded.ContainsKey(font))
        {
            Platform.LogError($"Font {font}: the game stopped while loading it, so the menu went back to the normal one");
            Platform.FontTrying = false;
            Platform.FontName = "";
            return game;
        }
        string wrong = Choose(font);
        if (wrong == null) return loaded[font];
        Platform.FontName = "";
        return game;
    }

    private static void Load(string font)
    {
        if (font.Length == 0 || (loaded.TryGetValue(font, out TMP_FontAsset there) && there != null)) return;
        if (font == AmongUs)
        {
            loaded[font] = FontLoader.Copy(Brook(), game, 0.06f, 1.2f, 4f);
            return;
        }
        string file = FileOf(font);
        // A broken file could take the whole game down. This is still on then, so the next start doesn't try it again.
        Platform.FontTrying = true;
        try { loaded[font] = FontLoader.Load(file, game); }
        finally { Platform.FontTrying = false; }
    }

    private static TMP_FontAsset Brook()
    {
        TMP_FontAsset its = Resources.Load<TMP_FontAsset>("Fonts & Materials/Brook SDF");
        return its != null ? its : throw new InvalidOperationException("This version of Among Us doesn't have that font.");
    }

    private static string FileOf(string font)
    {
        string file = Ours.Contains(font) ? OurFile(font) : Path.Combine(Folder, font);
        return File.Exists(file) ? file : throw new InvalidOperationException("That font file isn't there any more.");
    }

    // ---- on the game's buttons: made again for those, as big as the font they have ------------------------------------

    private static TMP_FontAsset onButtons;
    private static string onButtonsName;

    // null when it worked, otherwise what went wrong.
    internal static string ChooseForButtons(string font)
    {
        try
        {
            if (font.Length > 0 && (font != onButtonsName || onButtons == null))
            {
                string file = FileOf(font);
                TMP_FontAsset its = Brook();
                if (game != null) Platform.ReadyForFonts(game);     // the menu's fonts keep their own shader
                Platform.ButtonFontTrying = true;       // as in Load
                try { onButtons = FontLoader.Load(file, its, 16, 3f); }
                finally { Platform.ButtonFontTrying = false; }
                onButtonsName = font;
            }
            Platform.ButtonFont = font;
            return null;
        }
        catch (Exception ex)
        {
            Platform.LogError($"Button font {font}: {ex}");
            return ex is InvalidOperationException ? ex.Message : "That font couldn't be loaded.";
        }
    }

    // The chosen one, or null for the game's own.
    internal static TMP_FontAsset ForButtons()
    {
        string font = Platform.ButtonFont;
        if (font.Length == 0) return null;
        if (font == onButtonsName && onButtons != null) return onButtons;
        bool stopped = Platform.ButtonFontTrying;
        if (stopped) Platform.LogError($"Button font {font}: the game stopped while loading it, so the buttons went back to the normal one");
        if (!stopped && ChooseForButtons(font) == null) return onButtons;
        Platform.ButtonFontTrying = false;
        Platform.ButtonFont = "";
        return null;
    }

    // The game writes its chat in another font than its round buttons, so the chosen one is made again as big as that one.
    private static TMP_FontAsset onChat;
    private static string onChatName;

    internal static TMP_FontAsset ForChat(TMP_FontAsset its)
    {
        string font = Platform.ButtonFont;
        if (font.Length == 0 || its == null) return null;
        if (font == onChatName) return onChat;      // null when it didn't work
        onChatName = font;
        onChat = null;
        try
        {
            string file = FileOf(font);
            if (game != null) Platform.ReadyForFonts(game);
            Platform.ButtonFontTrying = true;       // as in Load
            try { onChat = FontLoader.Load(file, its, 16, 3f); }
            finally { Platform.ButtonFontTrying = false; }
        }
        catch (Exception ex) { Platform.LogError($"Button font {font} in the chat: {ex}"); }
        return onChat;
    }

    // The game's main menu has more than one font, so the chosen one is made as big as `its`. Malum remembers if the game stopped here.
    internal static TMP_FontAsset ForMainMenu(string font, TMP_FontAsset its)
    {
        string file = FileOf(font);
        if (game != null) Platform.ReadyForFonts(game);
        return FontLoader.Load(file, its, 16, 3f);
    }

    // Unity only reads fonts from a file
    private static string OurFile(string font)
    {
        string file = Path.Combine(Paths.CachePath, $"Hydralum{font}.ttf");
        using Stream from = typeof(Fonts).Assembly.GetManifestResourceStream($"{font}.ttf");
        if (File.Exists(file) && new FileInfo(file).Length == from.Length) return file;
        Directory.CreateDirectory(Paths.CachePath);
        using FileStream to = File.Create(file);
        from.CopyTo(to);
        return file;
    }

    internal static void Delete(string font)
    {
        if (Platform.FontName == font) Platform.FontName = "";
        if (Platform.ButtonFont == font) Platform.ButtonFont = "";
        if (global::MalumMenu.MainMenuLook.ButtonFont == font) global::MalumMenu.MainMenuLook.ButtonFont = "";
        if (onButtonsName == font) onButtonsName = null;
        if (onChatName == font) onChatName = null;
        loaded.Remove(font);
        try { File.Delete(Path.Combine(Folder, font)); }
        catch (Exception ex) { Platform.LogError($"Deleting {font}: {ex.Message}"); }
        nextLook = 0f;
    }

    // The phone's file picker (App/.../setup/AddFontActivity.java). It copies the file to the Fonts folder, and tells what happened.
    internal static bool Add() => Platform.OpenPicker("AddFontActivity");
}
