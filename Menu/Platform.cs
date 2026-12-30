// Everything the menu needs from the game, Unity's IL2CPP side or the phone. The UI code in Ui/ only talks to this
// class, so the same files also run in a plain Unity project for previews.

using System;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HydralumMobile;

// A new kind of menu needs a name here, a line in SettingsPages.MenuTypes, and its drawing in MenuWindow.
internal enum MenuType
{
    Normal, Pill, SideTabs,
    Pc = 3,                 // not drawn here: Hydra's and Malum's own windows, see OldMenus
    Neon = 4,
    Compact = 5,
    PillTabs = SideTabs,     // its first name, still in some settings files
}

internal static class Platform
{
    internal static ManualLogSource Log;

    private static ConfigEntry<float> size, textSize, floatX, floatY, pillX, pillY, stripX, stripY, neonX, neonY, normalX, normalY, compactX, compactY;
    private static ConfigEntry<string> theme;
    private static ConfigEntry<MenuType> menuType, touchType;
    private static ConfigEntry<string> fontName;
    private static ConfigEntry<bool> fontTrying;
    private static ConfigEntry<string> commands;
    private static ConfigEntry<bool> commandsOn, sendUnknown;
    private static ConfigEntry<string> hudLayouts;
    private static ConfigEntry<bool> hudOn, hudOnlyPlaying, hudHideText;
    private static ConfigEntry<float> hudSize, hudOpacity;
    private static ConfigEntry<bool> rainbow, transparent, oldClear, rounded, oldPill, dtlsDone, offDone, autoLoadDone, highRefresh, turnedOnFps, otherSize;
    private static ConfigEntry<int> resolution, limitBefore, gameHeight;
    private static ConfigEntry<string> nameBefore, buttonFont, backColor;
    private static ConfigEntry<float> backOpacity, floatSize, floatOpacity;
    private static ConfigEntry<bool> outline;
    private static ConfigEntry<bool> buttonFontTrying;
    private static ConfigEntry<string>[] buttonTexts;

    // Your own name, kept while an invisible one is on so it can be put back
    internal static string NameBefore { get => nameBefore.Value; set => nameBefore.Value = value; }

    // Your own words on the game's buttons, in the order of GameButtons.All
    internal static string ButtonText(int i) => buttonTexts[i].Value ?? "";
    internal static void SetButtonText(int i, string text) { buttonTexts[i].Value = text; AnyButtonText = HasButtonText(); }
    internal static bool AnyButtonText { get; private set; }
    private static bool HasButtonText() => buttonTexts.Any(t => !string.IsNullOrWhiteSpace(t.Value));

    internal static string ButtonFont { get => buttonFont.Value ?? ""; set => buttonFont.Value = value; }
    internal static bool ButtonFontTrying { get => buttonFontTrying.Value; set => buttonFontTrying.Value = value; }

    private static ConfigFile file;
    internal static void ReadAgain()
    {
        file.Reload();
        AnyButtonText = HasButtonText();
        HydralumMobile.Commands.ReadAgain();
        Hud.ReadAgain();
    }

    internal static void Bind(ConfigFile config)
    {
        file = config;
        nameBefore = config.Bind("Name", "Before", "", "Your name from before Invisible Name was used");
        buttonTexts = GameButtons.All.Select((b, i) => config.Bind("Game", GameButtons.Key(i) + "ButtonText", "", $"Your own word where a button of the game says {b.Name}, or empty for the game's")).ToArray();
        AnyButtonText = HasButtonText();
        buttonFont = config.Bind("Game", "ButtonFont", "", "The font on the game's buttons, named like the menu's (see Font), or empty for the game's own");
        buttonFontTrying = config.Bind("Game", "ButtonFontTrying", false, "On while that font is loaded, so one that stops the game isn't tried again (filled in by the menu)");
        size = config.Bind("Menu", "Size", 0.72f, new ConfigDescription("How big the menu is drawn", new AcceptableValueRange<float>(0.45f, 1.14f)));
        textSize = config.Bind("Menu", "TextSize", 1f, new ConfigDescription("How big the text is, on top of Size", new AcceptableValueRange<float>(0.7f, 1.6f)));
        fontName = config.Bind("Menu", "Font", "", "This menu's font: Minecraft or another one that comes with it, the name of a file in config/Hydralum/Fonts, or empty for the game's own");
        fontTrying = config.Bind("Menu", "FontTrying", false, "On while a font is loaded, so one that stops the game isn't tried again (filled in by the menu)");
        resolution = config.Bind("Screen", "ResolutionPercent", 0, new ConfigDescription("Percent of your screen's own resolution, 0 = the game's own", new AcceptableValueRange<int>(0, 150)));
        otherSize = config.Bind("Screen", "OtherSizeLeftOn", false, "The game was last drawn in another size than its own (filled in by the menu)");
        gameHeight = config.Bind("Screen", "GameHeight", 0, "How many pixels high the game draws by itself (filled in by the menu)");
        highRefresh = config.Bind("Screen", "HighRefreshRate", false, "Asks the phone for its fastest screen mode");
        turnedOnFps = config.Bind("Screen", "TurnedOnUnlockFps", false, "High Refresh Rate turned on Unlock FPS, so it turns it off again");
        limitBefore = config.Bind("Screen", "FpsLimitBefore", 0, "The FPS limit from before High Refresh Rate raised it (0 = it didn't)");
        commandsOn = config.Bind("Commands", "On", true, "Messages that start with / run your commands and aren't sent");
        sendUnknown = config.Bind("Commands", "SendUnknown", false, "Messages that start with / and aren't one of your commands are sent like any other");
        commands = config.Bind("Commands", "List", HydralumMobile.Commands.ReadyMade, "Your commands: name=what to type after it=where the option is in the menu, with \\n between them");
        hudOn = config.Bind("Hud", "On", true, "Shows your HUD buttons");
        hudLayouts = config.Bind("Hud", "Layouts", "", "Your HUD buttons, in layouts (filled in by the menu)");
        hudSize = config.Bind("Hud", "Size", 1f, new ConfigDescription("How big all HUD buttons are", new AcceptableValueRange<float>(0.6f, 2f)));
        hudOpacity = config.Bind("Hud", "Opacity", 0.75f, new ConfigDescription("How solid they are (1 = nothing shows through)", new AcceptableValueRange<float>(0.2f, 1f)));
        hudOnlyPlaying = config.Bind("Hud", "OnlyInLobbiesAndGames", true, "Not in the main menu");
        hudHideText = config.Bind("Hud", "HideInMeetingsAndChat", true, "Not over a meeting or the chat");
        theme = config.Bind("Menu", "Theme", NoTheme, "This menu's color: #RRGGBB, grad:#RRGGBB,#RRGGBB or empty for green");
        rainbow = config.Bind("Menu", "Rainbow", false, "This menu's color goes through the rainbow");
        menuType = config.Bind("Menu", "Type", MenuType.SideTabs, "Which menu opens");
        touchType = config.Bind("Menu", "TouchType", MenuType.SideTabs, "The menu to go back to from the PC Version (filled in by the menu)");
        rounded = config.Bind("Menu", "Rounded", true, "Round corners on every kind of menu");
        oldPill = config.Bind("Menu", "PillMenu", false, "Not used any more, see Type");
        if (oldPill.Value) { menuType.Value = MenuType.Pill; oldPill.Value = false; }
        oldClear = config.Bind("Menu", "TransparentSideTabs", true, "Not used any more, see Transparent");
        transparent = config.Bind("Menu", "Transparent", oldClear.Value, "The menu lets the game show through");
        backColor = config.Bind("Menu", "BackgroundColor", "", "The color behind the menu: #RRGGBB, theme for the same as the menu's color, or empty for the normal dark grey");
        backOpacity = config.Bind("Menu", "BackgroundOpacity", 0.7f, new ConfigDescription("How solid the menu is while Transparent is on (1 = nothing shows through)", new AcceptableValueRange<float>(0.2f, 1f)));
        outline = config.Bind("Menu", "Outline", false, "A line in the menu's color around it");
        floatSize = config.Bind("Menu", "ButtonSize", 1f, new ConfigDescription("How big the floating button is, on top of Size", new AcceptableValueRange<float>(0.6f, 1.6f)));
        floatOpacity = config.Bind("Menu", "ButtonOpacity", 0f, new ConfigDescription("How solid the floating button is (1 = nothing shows through, 0 = follows Transparent)", new AcceptableValueRange<float>(0f, 1f)));
        offDone = config.Bind("Start", "OffByDefaultDone", false, "Move In Vents and Replay's Record were switched off once, now that they're off by default (filled in by the menu)");
        autoLoadDone = config.Bind("Start", "AutoLoadTurnedOn", false, "Malum's Auto Load on Startup was switched on once, so what you saved is back after a restart (filled in by the menu)");
        dtlsDone = config.Bind("Start", "ForceDtlsTurnedOn", false, "Force DTLS was switched on once, now that it's on by default (filled in by the menu)");
        pillX = config.Bind("Menu", "PillX", 0.5f, "Where the Pill Menu sits (0 = left, 1 = right)");
        pillY = config.Bind("Menu", "PillY", 1f, "Where the Pill Menu sits (0 = bottom, 1 = top)");
        stripX = config.Bind("Menu", "TabsX", 1f, "Where Side Tabs sits (0 = left, 1 = right)");
        stripY = config.Bind("Menu", "TabsY", 0.5f, "Where Side Tabs sits (0 = bottom, 1 = top)");
        normalX = config.Bind("Menu", "NormalX", 1f, "Where the Normal Menu sits (0 = left, 1 = right)");
        normalY = config.Bind("Menu", "NormalY", 0.5f, "Where the Normal Menu sits (0 = bottom, 1 = top)");
        compactX = config.Bind("Menu", "CompactX", 0.85f, "Where the Compact menu sits (0 = left, 1 = right)");
        compactY = config.Bind("Menu", "CompactY", 0.5f, "Where the Compact menu sits (0 = bottom, 1 = top)");
        neonX = config.Bind("Menu", "NeonX", 0.7f, "Where the Neon Menu sits (0 = left, 1 = right)");
        neonY = config.Bind("Menu", "NeonY", 0.5f, "Where the Neon Menu sits (0 = bottom, 1 = top)");
        floatX = config.Bind("Menu", "ButtonX", 0.02f, "Where the floating button sits (0 = left, 1 = right)");
        floatY = config.Bind("Menu", "ButtonY", 0.72f, "Where the floating button sits (0 = bottom, 1 = top)");
    }

    internal static float SizeFactor { get => size.Value; set => size.Value = value; }
    internal static float TextFactor { get => textSize.Value; set => textSize.Value = value; }
    internal static string FontName { get => fontName.Value ?? ""; set => fontName.Value = value; }
    internal static bool FontTrying { get => fontTrying.Value; set => fontTrying.Value = value; }
    internal static int Resolution { get => resolution.Value; set => resolution.Value = value; }
    internal static int GameHeight { get => gameHeight.Value; set { if (gameHeight.Value != value) gameHeight.Value = value; } }
    internal static bool OtherSize { get => otherSize.Value; set { if (otherSize.Value != value) otherSize.Value = value; } }
    internal static bool CommandsOn { get => commandsOn.Value; set => commandsOn.Value = value; }
    internal static bool SendUnknown { get => sendUnknown.Value; set => sendUnknown.Value = value; }
    internal static string Commands { get => commands.Value; set => commands.Value = value; }

    internal static bool HudOn { get => hudOn.Value; set => hudOn.Value = value; }
    internal static string HudLayouts { get => hudLayouts.Value; set => hudLayouts.Value = value; }
    internal static float HudSize { get => hudSize.Value; set => hudSize.Value = value; }
    internal static float HudOpacity { get => hudOpacity.Value; set => hudOpacity.Value = value; }
    internal static bool HudOnlyPlaying { get => hudOnlyPlaying.Value; set => hudOnlyPlaying.Value = value; }
    internal static bool HudHideText { get => hudHideText.Value; set => hudHideText.Value = value; }

    // A message while the menu is closed. Drawn by Hydra, so Streamer Mode hides it like the rest.
    internal static void Notify(string message) => global::HydraMenu.Hydra.notifications.Send("Hydralum", message, 4);

    internal static bool HighRefresh { get => highRefresh.Value; set => highRefresh.Value = value; }
    internal static bool TurnedOnFps { get => turnedOnFps.Value; set => turnedOnFps.Value = value; }
    internal static int LimitBefore { get => limitBefore.Value; set => limitBefore.Value = value; }
    private const string NoTheme = "same as Hydra";
    internal static string Theme { get => theme.Value == NoTheme ? "" : theme.Value; set => theme.Value = value ?? ""; }
    internal static bool Rainbow { get => rainbow.Value; set => rainbow.Value = value; }

    // The first time, this menu takes over the theme that was already picked for Hydra.
    internal static void StartTheme()
    {
        if (theme.Value != NoTheme) return;
        rainbow.Value = global::HydraMenu.Hydra.mainUI.RgbMode;
        Theme = global::HydraMenu.Hydra.mainUI.ThemeColor;
    }

    // The picture on the button that opens the menu.
    internal static byte[] LogoFile()
    {
        using var file = typeof(Platform).Assembly.GetManifestResourceStream("logo.png");
        using var copy = new System.IO.MemoryStream();
        file.CopyTo(copy);
        return copy.ToArray();
    }

    internal static MenuType Type
    {
        get => menuType.Value;
        set
        {
            if (value == MenuType.Pc && !Pc) touchType.Value = menuType.Value;
            menuType.Value = value;
        }
    }
    internal static MenuType TouchType => touchType.Value == MenuType.Pc ? MenuType.SideTabs : touchType.Value;
    internal static bool Pc => Type == MenuType.Pc;
    internal static bool Pill => Type == MenuType.Pill;
    internal static bool SideTabs => Type == MenuType.SideTabs;
    internal static bool Neon => Type == MenuType.Neon;
    internal static bool Compact => Type == MenuType.Compact;
    internal static bool Transparent { get => transparent.Value; set => transparent.Value = value; }
    internal static string BackColor { get => backColor.Value ?? ""; set => backColor.Value = value; }
    internal static float BackOpacity { get => backOpacity.Value; set => backOpacity.Value = value; }
    internal static bool Outline { get => outline.Value; set => outline.Value = value; }
    internal static float ButtonSize { get => floatSize.Value; set => floatSize.Value = value; }
    internal static float ButtonOpacity { get => floatOpacity.Value; set => floatOpacity.Value = value; }
    internal static bool Rounded { get => rounded.Value; set => rounded.Value = value; }
    internal static bool OffDone { get => offDone.Value; set => offDone.Value = value; }
    internal static bool AutoLoadDone { get => autoLoadDone.Value; set => autoLoadDone.Value = value; }
    internal static bool DtlsDone { get => dtlsDone.Value; set => dtlsDone.Value = value; }

    internal static Vector2 FloatingPlace
    {
        get => new Vector2(Mathf.Clamp01(floatX.Value), Mathf.Clamp01(floatY.Value));
        set { floatX.Value = value.x; floatY.Value = value.y; }
    }

    internal static Vector2 StripPlace
    {
        get => new Vector2(Mathf.Clamp01(stripX.Value), Mathf.Clamp01(stripY.Value));
        set { stripX.Value = value.x; stripY.Value = value.y; }
    }

    internal static Vector2 NeonPlace
    {
        get => new Vector2(Mathf.Clamp01(neonX.Value), Mathf.Clamp01(neonY.Value));
        set { neonX.Value = value.x; neonY.Value = value.y; }
    }

    internal static Vector2 CompactPlace
    {
        get => new Vector2(Mathf.Clamp01(compactX.Value), Mathf.Clamp01(compactY.Value));
        set { compactX.Value = value.x; compactY.Value = value.y; }
    }

    internal static Vector2 NormalPlace
    {
        get => new Vector2(Mathf.Clamp01(normalX.Value), Mathf.Clamp01(normalY.Value));
        set { normalX.Value = value.x; normalY.Value = value.y; }
    }

    internal static Vector2 PillPlace
    {
        get => new Vector2(Mathf.Clamp01(pillX.Value), Mathf.Clamp01(pillY.Value));
        set { pillX.Value = value.x; pillY.Value = value.y; }
    }

    internal static bool InLobbyOrGame => PlayerControl.LocalPlayer != null;

    // The first main menu is there. Until then the menu's pages stay away from the game: asking for a manager that
    // doesn't exist yet makes the game create an empty one.
    internal static bool GameLoaded
    {
        get
        {
            if (gameLoaded || !(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu" || InLobbyOrGame)) return gameLoaded;
            Log.LogInfo("The main menu is open");      // the start log ends here (Patcher/StartLog.cs)
            return gameLoaded = true;
        }
    }
    private static bool gameLoaded;

    // A meeting or the chat is on the screen: both are full of text, which can't be told apart from a see-through menu's.
    internal static bool TextBehind => MeetingHud.Instance != null || (HudManager.InstanceExists && HudManager.Instance.Chat != null && HudManager.Instance.Chat.IsOpenOrOpening);

    internal static void LogError(string message) => Log.LogError(message);
    internal static void LogInfo(string message) => Log.LogInfo(message);

    // ---- screen and touch ------------------------------------------------------------------------------------

    internal static Vector2 ScreenSize => new Vector2(Screen.width, Screen.height);

    // Once the resolution was changed, the density follows it here, so the menu stays the same size on the glass.
    private static float startDpi, startHeight;
    internal static float Dpi
    {
        get
        {
            if (!ScreenTools.Changed) { startDpi = Screen.dpi; startHeight = Screen.height; }
            return ScreenTools.Changed && startHeight > 0f ? startDpi * Screen.height / startHeight : startDpi;
        }
    }

    // The phone's own pixels, whatever resolution the game draws in.
    internal static Vector2 DisplaySize => new Vector2(Display.main.systemWidth, Display.main.systemHeight);
    internal static int WidestPicture => SystemInfo.maxTextureSize;

    internal static void SetResolution(int width, int height)
    {
        Log.LogInfo($"Resolution: {Screen.width}x{Screen.height} -> {width}x{height}");
        Screen.SetResolution(width, height, true);
    }

    // Tells the game's own screens, and keeps the old menus' windows the same size.
    internal static void ScreenChanged(float factor)
    {
        OldMenus.Rescale(factor);
        ResolutionManager.ResolutionChanged?.Invoke((float)Screen.width / Screen.height, Screen.width, Screen.height, Screen.fullScreen);
    }

    // The part of the screen without the camera notch.
    internal static Rect SafeArea
    {
        get
        {
            Rect area = Screen.safeArea;
            if (ScreenTools.Changed && area.height > 1f)
            {
                // In case the phone still gives this in its own pixels
                float drawn = area.height / Screen.height, factor = Screen.height / ScreenTools.FullHeight;
                if (drawn > 1.01f || (factor > 1.1f && drawn < 0.9f)) area = new Rect(area.x * factor, area.y * factor, area.width * factor, area.height * factor);
            }
            return area.width > 1f && area.height > 1f ? area : new Rect(0, 0, Screen.width, Screen.height);
        }
    }

    private static readonly Fingers fingers = new();
    private static readonly System.Collections.Generic.List<Fingers.Touch> touches = new();
    private static int fingersFrame = -1;
    private static bool noTouches;

    internal static Fingers Fingers
    {
        get
        {
            if (fingersFrame == Time.frameCount) return fingers;
            fingersFrame = Time.frameCount;
            touches.Clear();
            if (!noTouches)
            {
                try { ReadTouches(); }
                catch (Exception ex)
                {
                    noTouches = true;
                    touches.Clear();
                    LogError($"Only one finger at a time: {ex.Message}");
                }
            }
            fingers.Look(touches, InputGuard.OnMenu);
            return fingers;
        }
    }

    internal static System.Collections.Generic.List<Fingers.Touch> Touches
    {
        get
        {
            _ = Fingers;
            return touches;
        }
    }

    private static void ReadTouches()
    {
        for (int i = 0, count = Input.touchCount; i < count; i++)
        {
            Touch touch = Input.GetTouch(i);
            touches.Add(new Fingers.Touch(touch.fingerId, touch.position, touch.phase is TouchPhase.Ended or TouchPhase.Canceled));
        }
    }

    internal static void Pointer(out Vector2 point, out bool down, out bool held)
    {
        Fingers now = Fingers;
        if (now.Any)
        {
            point = now.Point;
            down = now.Down;
            held = now.Held;
            return;
        }
        point = Input.mousePosition;
        down = Input.GetMouseButtonDown(0);
        held = Input.GetMouseButton(0);
    }

    // ---- Unity objects ---------------------------------------------------------------------------------------

    internal static void SetUpCanvas(Canvas canvas)
    {
        KeepAlive(canvas.gameObject);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    }

    internal static void KeepAlive(GameObject go)
    {
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags |= HideFlags.HideAndDontSave;
    }

    internal static void OnClick(Button button, Action click) => button.onClick.AddListener(click);

    internal static void AddInputModule(GameObject go) => go.AddComponent<StandaloneInputModule>();

    // The live EventSystem that isn't ours (the game's). Among Us keeps its own; two active ones make Unity log
    // "There can be only one active Event System" every frame and can double-handle a tap.
    internal static EventSystem OtherEventSystem(EventSystem mine)
    {
        foreach (EventSystem es in Resources.FindObjectsOfTypeAll<EventSystem>())
            if (es != null && es != mine && es.gameObject.scene.IsValid()) return es;
        return null;
    }

    // The game's plain menu font. Its fonts load with the first scene, so this returns null until then.
    private static readonly string[] FontOrder = { "Barlow-Medium", "Barlow-Regular", "Barlow-SemiBold", "Barlow", "LiberationSans" };

    internal static TMP_FontAsset FindFont()
    {
        if (Time.unscaledTime < nextFontLook) return null;
        nextFontLook = Time.unscaledTime + 1f;

        TMP_FontAsset[] fonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>().Where(f => f != null).ToArray();
        if (fonts.Length == 0) return null;
        foreach (string name in FontOrder)
        {
            // "Masked" copies of a font are set up for the game's own scrolling lists.
            TMP_FontAsset font = fonts.FirstOrDefault(f => f.name.StartsWith(name, StringComparison.OrdinalIgnoreCase) && f.name.IndexOf("mask", StringComparison.OrdinalIgnoreCase) < 0);
            if (font == null) continue;
            font.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            Log.LogInfo($"Menu font: {font.name}");
            return font;
        }

        // Give the first scene a little time before settling for whatever there is.
        if (Time.unscaledTime < 20f) return null;
        Log.LogInfo($"Menu font: {fonts[0].name} (none of the usual ones found among: {string.Join(", ", fonts.Select(f => f.name))})");
        return fonts[0];
    }

    private static float nextFontLook;

    internal static TMP_FontAsset PickFont(TMP_FontAsset game) => Fonts.Current(game);

    // A new font is drawn with TextMeshPro's own shader. The game may not have it under its usual name.
    internal static void ReadyForFonts(TMP_FontAsset game)
    {
        if (ShaderUtilities.ShaderRef_MobileSDF == null) ShaderUtilities.k_ShaderRef_MobileSDF = game.material.shader;
    }

    internal static void SetFace(TMP_FontAsset font, UnityEngine.TextCore.FaceInfo face) => font.faceInfo = face;

    internal static void AddFallback(TMP_FontAsset font, TMP_FontAsset other)
    {
        var others = new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
        others.Add(other);
        font.fallbackFontAssetTable = others;
    }

    // One of the app's pickers (App/.../setup). False with an app that doesn't have it.
    internal static bool OpenPicker(string activity)
    {
        try
        {
            var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            new AndroidJavaClass("dev.allofus.fusioncore.setup." + activity).CallStatic("open", player.GetStatic<AndroidJavaObject>("currentActivity"));
            return true;
        }
        catch (Exception ex)
        {
            LogError($"{activity}: {ex.Message}");
            return false;
        }
    }

    // ---- on-screen keyboard ----------------------------------------------------------------------------------

    private static TouchScreenKeyboard keyboard;
    private static string typed;
    private static int typedLimit;
    private static Typing typing;
    private static Action<string> onTyped;

    // Opens the phone's keyboard with this text in it; `changed` gets the text on every change.
    internal static void AskText(string current, int maxLength, string hint, Action<string> changed, Typing kind = Typing.Anything)
    {
        StopText();
        try
        {
            typed = current ?? "";
            typedLimit = maxLength;
            onTyped = changed;
            typing = kind;
            // The number pad has no minus or point on every phone; "numbers and punctuation" does.
            keyboard = TouchScreenKeyboard.Open(typed, kind == Typing.Digits ? TouchScreenKeyboardType.NumberPad : kind == Typing.Decimals ? TouchScreenKeyboardType.NumbersAndPunctuation : TouchScreenKeyboardType.Default, false, false, false, false, hint ?? "");
        }
        catch (Exception ex)
        {
            keyboard = null;
            Log.LogError($"On-screen keyboard: {ex.Message}");
        }
    }

    internal static void TickText()
    {
        if (keyboard == null) return;
        try
        {
            string text = new string((keyboard.text ?? "").Where(Allowed).ToArray());
            if (typedLimit > 0 && text.Length > typedLimit) text = text.Substring(0, typedLimit);
            if (text != typed)
            {
                typed = text;
                onTyped?.Invoke(text);
            }
            if (keyboard != null && keyboard.status != TouchScreenKeyboard.Status.Visible) keyboard = null;
        }
        catch (Exception ex)
        {
            keyboard = null;
            Log.LogError($"On-screen keyboard: {ex.Message}");
        }
    }

    private static bool Allowed(char c) => typing switch
    {
        Typing.Digits => c >= '0' && c <= '9',
        Typing.Decimals => c >= '0' && c <= '9' || c == '.' || c == '-',
        _ => !char.IsControl(c),
    };

    internal static void StopText()
    {
        if (keyboard == null) return;
        try { keyboard.active = false; } catch { }
        keyboard = null;
        onTyped = null;
    }
}
