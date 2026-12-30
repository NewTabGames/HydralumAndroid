// Hydralum Android port: runtime layer shared by the Hydra and Malum Android builds.
//
// Each plugin assembly compiles its own copy of this file (namespace differs per plugin). Features that
// must exist only once per game (the floating menu button, the on-screen keyboard bridge, toasts, the
// Process.Start guard) are run by whichever plugin loads first: the "owner".
//
//   * Tolerant patching: a Harmony patch whose target method doesn't exist in the Android game build is
//     skipped (logged) instead of aborting the plugin's whole PatchAll().
//   * Intro end: patches on IntroCutscene.OnDestroy (missing on Android) get their Postfix called when
//     the intro cutscene object goes away.
//   * Process.Start guard: "open folder/file" buttons copy the path to the clipboard instead; URLs open
//     in the browser.
//   * Touch: a floating button opens/closes the menus, a keyboard button bridges the Android on-screen
//     keyboard into the menus' own key handling (as real IMGUI KeyDown events), menus start scaled up.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

#if HYDRA
namespace HydralumAndroid.Hydra;
#else
namespace HydralumAndroid.Malum;
#endif

internal static class AndroidBoot
{
    internal static readonly string PluginName = typeof(AndroidBoot).Assembly.GetName().Name;
    internal static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("HydralumAndroid/" + PluginName);
    internal static readonly Harmony Harmony = new Harmony("hydralum.android." + PluginName);

    // Runs when BepInEx loads the plugin assembly, before the plugin's Load() and its PatchAll().
    [ModuleInitializer]
    internal static void Init()
    {
        // Backup for HydralumAndroidFixes (BepInEx/patchers): MonoMod needs a writable
        // <LocalApplicationData>/.cache, which on Android comes from HOME ("/data", not writable).
        Try("writable HOME", EnsureWritableHome);

        // One finalizer for all Hydralum Android plugins: with two identical finalizers on the same method,
        // Harmony keeps the last one's result, and each would pass the other plugin's exception through.
        // The first plugin to load installs it; it hands each failure to the owning plugin's handler.
        if (AndroidShared.ClaimOnce("HydralumAndroid.TolerantPatching"))
        {
            Try("tolerant patching", () =>
            {
                MethodInfo patch = AccessTools.Method(typeof(PatchClassProcessor), nameof(PatchClassProcessor.Patch));
                Harmony.Patch(patch,
                    prefix: new HarmonyMethod(typeof(AndroidPatching), nameof(AndroidPatching.SharedPrefix)),
                    finalizer: new HarmonyMethod(typeof(AndroidPatching), nameof(AndroidPatching.SharedFinalizer)));
            });
        }

        AndroidShared.ClaimOwnership();

        if (AndroidShared.IsOwner && AndroidShared.ClaimOnce("HydralumAndroid.ProcessGuard"))
            Try("Process.Start guard", ProcessGuard.Install);

        if (AndroidShared.IsOwner && AndroidShared.ClaimOnce("HydralumAndroid.AccountLogin"))
            Try("Innersloth sign-in", AccountLogin.Install);

        Try("menu registration", PluginGlue.Register);
        Log.LogInfo($"Android layer ready (owner of shared touch UI: {AndroidShared.IsOwner})");
    }

    private static void EnsureWritableHome()
    {
        string probe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ".cache");
        try { Directory.CreateDirectory(probe); return; } catch { }

        string home = Path.Combine(Path.GetTempPath().TrimEnd('/'), "hydralum-home");
        Directory.CreateDirectory(home);
        Environment.SetEnvironmentVariable("HOME", home);
        // .NET caches special folders after the first lookup; clear it so the new HOME is used.
        var cacheField = typeof(Environment).GetField("s_specialFolders", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (cacheField?.GetValue(null) is System.Collections.IDictionary cache)
            lock (cache) cache.Clear();
        Log.LogInfo($"HOME was not writable ({probe}); set HOME={home} so Harmony can patch");
    }

    internal static void Try(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { Log.LogError($"{what} failed: {ex}"); }
    }
}

// ---------------------------------------------------------------------------------------------------
// Tolerant patching + IntroCutscene.OnDestroy emulation
// ---------------------------------------------------------------------------------------------------
internal static class AndroidPatching
{
    internal static readonly List<MethodInfo> IntroEndPostfixes = new();
    internal static readonly List<string> SkippedPatches = new();

    // Patch classes that must not be applied on Android, by full name, with the reason.
    private static readonly Dictionary<string, string> Blocked = new()
    {
        // The game calls the hooked EOSManager.IsAllowedOnline with a `this` that isn't an EOSManager (memory
        // with no class header); Il2CppInterop's trampoline then crashes the game inside
        // il2cpp_object_get_class. Seen on MuMu (ARM translator) 2026-12-10, ~8 s after the main menu.
        ["MalumMenu.EOSManager_IsAllowedOnline"] = "crashes the game on Android (bad `this` reaching the hook)",
        // The same: neither function uses its `this`, so the Android game doesn't pass one.
        ["MalumMenu.LogicRoleSelectionNormal_AssignRolesFromList_RoleAssign"] = "plain crewmates got no role and the round stayed black (Malum/RolePicks.cs does its work)",
        ["HydraMenu.modules.EventCoordinator+ZiplineUsed"] = "junk can reach the hook (Hydra/Ziplines.cs does its work)",
    };

    // Prefix on PatchClassProcessor.Patch: skips blocked patch classes from any Hydralum plugin.
    internal static bool SharedPrefix(PatchClassProcessor __instance, ref List<MethodInfo> __result)
    {
        Type container = null;
        try { container = Traverse.Create(__instance).Field("containerType").GetValue<Type>(); } catch { }
        if (container?.FullName == null || !Blocked.TryGetValue(container.FullName, out string reason)) return true;

        AndroidBoot.Log.LogWarning($"Not applying {container.FullName} on Android: {reason}");
        __result = new List<MethodInfo>();
        return false;
    }

    // Finalizer on HarmonyX's PatchClassProcessor.Patch (one patch class), installed by whichever Hydralum
    // Android plugin loads first. Sends the failure to the AndroidPatching of the plugin that owns the patch
    // class; patch classes from any other mod keep normal Harmony behaviour.
    internal static Exception SharedFinalizer(Exception __exception, PatchClassProcessor __instance)
    {
        if (__exception == null) return null;

        Type container = null;
        try { container = Traverse.Create(__instance).Field("containerType").GetValue<Type>(); } catch { }
        if (container == null) return __exception;
        if (container.Assembly == typeof(AndroidPatching).Assembly) return PatchFinalizer(__exception, container);

        try
        {
            Type other = container.Assembly.GetTypes().FirstOrDefault(t =>
                t.Name == nameof(AndroidPatching) && t.Namespace != null && t.Namespace.StartsWith("HydralumAndroid"));
            MethodInfo handler = other?.GetMethod(nameof(PatchFinalizer), BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null, new[] { typeof(Exception), typeof(Type) }, null);
            if (handler != null) return (Exception)handler.Invoke(null, new object[] { __exception, container });
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogError($"Could not forward patch failure of {container.FullName}: {ex}");
        }
        return __exception;
    }

    internal static Exception PatchFinalizer(Exception __exception, Type container)
    {

        string target = DescribeTarget(container);
        SkippedPatches.Add($"{container.FullName} -> {target}");

        if (TargetsIntroOnDestroy(container))
        {
            MethodInfo postfix = AccessTools.Method(container, "Postfix");
            if (postfix != null && postfix.IsStatic && postfix.GetParameters().Length == 0)
            {
                IntroEndPostfixes.Add(postfix);
                AndroidBoot.Log.LogInfo($"{container.Name}: IntroCutscene.OnDestroy isn't in the Android build; its Postfix will run when the intro ends.");
                return null;
            }
        }

        AndroidBoot.Log.LogWarning($"Skipped patch {container.FullName} ({target}) - not applicable to the Android game build: {Root(__exception).Message}");
        return null;
    }

    private static bool TargetsIntroOnDestroy(Type container)
    {
        try
        {
            return HarmonyMethodExtensions.GetFromType(container)
                .Any(m => m.methodName == "OnDestroy" && m.declaringType == typeof(IntroCutscene));
        }
        catch { return false; }
    }

    private static string DescribeTarget(Type container)
    {
        try
        {
            var m = HarmonyMethodExtensions.GetFromType(container).FirstOrDefault(x => x.declaringType != null || x.methodName != null);
            return m == null ? "?" : $"{m.declaringType?.Name}.{m.methodName}";
        }
        catch { return "?"; }
    }

    private static Exception Root(Exception e)
    {
        while (e.InnerException != null) e = e.InnerException;
        return e;
    }

    // Called every frame (from the plugin's own Update). Runs the recorded Postfixes once the intro
    // cutscene that was alive last frame is gone.
    private static bool introAlive;

    internal static void Tick()
    {
        if (IntroEndPostfixes.Count == 0) return;

        bool alive = false;
        try { alive = IntroCutscene.Instance != null; } catch { }

        if (alive) { introAlive = true; return; }
        if (!introAlive) return;

        introAlive = false;
        foreach (MethodInfo postfix in IntroEndPostfixes)
        {
            try { postfix.Invoke(null, null); }
            catch (Exception ex) { AndroidBoot.Log.LogError($"Intro-end postfix {postfix.DeclaringType?.Name} failed: {ex.InnerException ?? ex}"); }
        }
    }
}

// ---------------------------------------------------------------------------------------------------
// Cross-plugin state (AppDomain data holds only BCL types, so both plugin copies can share it)
// ---------------------------------------------------------------------------------------------------
internal static class AndroidShared
{
    private const string OwnerKey = "HydralumAndroid.Owner";
    private const string MenusKey = "HydralumAndroid.Menus";
    private const string ToastsKey = "HydralumAndroid.Toasts";

    internal static bool IsOwner { get; private set; }

    internal static void ClaimOwnership()
    {
        lock (typeof(AppDomain))
        {
            if (AppDomain.CurrentDomain.GetData(OwnerKey) is not string)
                AppDomain.CurrentDomain.SetData(OwnerKey, AndroidBoot.PluginName);
            IsOwner = (string)AppDomain.CurrentDomain.GetData(OwnerKey) == AndroidBoot.PluginName;
        }
    }

    internal static bool ClaimOnce(string key)
    {
        lock (typeof(AppDomain))
        {
            if (AppDomain.CurrentDomain.GetData(key) != null) return false;
            AppDomain.CurrentDomain.SetData(key, AndroidBoot.PluginName);
            return true;
        }
    }

    // name -> [Func<bool> isOpen, Action<bool> setOpen]
    internal static ConcurrentDictionary<string, object[]> Menus
    {
        get
        {
            lock (typeof(AppDomain))
            {
                if (AppDomain.CurrentDomain.GetData(MenusKey) is not ConcurrentDictionary<string, object[]> d)
                {
                    d = new ConcurrentDictionary<string, object[]>();
                    AppDomain.CurrentDomain.SetData(MenusKey, d);
                }
                return d;
            }
        }
    }

    internal static void RegisterMenu(string name, Func<bool> isOpen, Action<bool> setOpen) => Menus[name] = new object[] { isOpen, setOpen };

    internal static bool IsOpen(string name)
    {
        try { return Menus.TryGetValue(name, out var m) && ((Func<bool>)m[0])(); } catch { return false; }
    }

    internal static void SetOpen(string name, bool open)
    {
        try { if (Menus.TryGetValue(name, out var m)) ((Action<bool>)m[1])(open); }
        catch (Exception ex) { AndroidBoot.Log.LogError($"Could not {(open ? "open" : "close")} {name}: {ex.Message}"); }
    }

    internal static bool AnyMenuOpen => Menus.Keys.Any(IsOpen);

    // Set by the combined touch menu (Menu/, HydralumMenu.dll) when it's installed. It has its own floating button,
    // so the buttons here only show while one of the old menus is open.
    internal static bool HasNewMenu;

    // Goes from the old menus to the touch menu's Menu Type page. Set by the touch menu.
    internal static Action PickMenuType;

    // The combined touch menu is showing its Chat page (Hydra's copy only), so new messages don't need a pop-up.
    internal static bool ChatPageOpen;

    // The touch menu draws the notifications in its own font (Hydra's copy only), so Hydra doesn't.
    internal static bool DrawsNotices;

    // How many of them are on the screen: only those get older, so the ones that wait for room aren't over before they're seen.
    internal static int NoticesShown;

    // A message of the touch menu is where the Ping / FPS line goes (Malum's copy only), so that line waits: it would be on top.
    internal static bool MessageOnPing;

    internal static ConcurrentQueue<string> Toasts
    {
        get
        {
            lock (typeof(AppDomain))
            {
                if (AppDomain.CurrentDomain.GetData(ToastsKey) is not ConcurrentQueue<string> q)
                {
                    q = new ConcurrentQueue<string>();
                    AppDomain.CurrentDomain.SetData(ToastsKey, q);
                }
                return q;
            }
        }
    }

    internal static void Toast(string message)
    {
        AndroidBoot.Log.LogInfo(message);
        Toasts.Enqueue(message);
    }
}

// ---------------------------------------------------------------------------------------------------
// Process.Start guard: there's no Explorer/Notepad on Android.
// ---------------------------------------------------------------------------------------------------
internal static class ProcessGuard
{
    internal static void Install()
    {
        var prefix = new HarmonyMethod(typeof(ProcessGuard), nameof(Prefix));
        foreach (Type[] sig in new[] { new[] { typeof(string) }, new[] { typeof(string), typeof(string) }, new[] { typeof(ProcessStartInfo) } })
        {
            MethodInfo m = typeof(Process).GetMethod(nameof(Process.Start), BindingFlags.Public | BindingFlags.Static, null, sig, null);
            if (m != null) AndroidBoot.Harmony.Patch(m, prefix: prefix);
        }
    }

    private static bool Prefix(object[] __args, ref Process __result)
    {
        __result = null;
        string file, arguments;
        if (__args.Length == 1 && __args[0] is ProcessStartInfo psi) { file = psi.FileName; arguments = psi.Arguments; }
        else { file = __args.ElementAtOrDefault(0) as string; arguments = __args.ElementAtOrDefault(1) as string; }

        try { Handle(file, arguments); }
        catch (Exception ex) { AndroidBoot.Log.LogWarning($"Process.Start({file} {arguments}) not available on Android: {ex.Message}"); }
        return false;
    }

    private static void Handle(string file, string arguments)
    {
        file = (file ?? "").Trim().Trim('"');
        if (file.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || file.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            Application.OpenURL(file);
            return;
        }

        // explorer.exe / notepad.exe / any other program: the interesting part is the path argument.
        string path = file;
        string name = Path.GetFileName(file).ToLowerInvariant();
        if (name.EndsWith(".exe") || string.IsNullOrEmpty(file))
        {
            path = (arguments ?? "").Replace("/select,", "").Trim().Trim('"');
        }

        if (string.IsNullOrEmpty(path))
        {
            AndroidShared.Toast("That button opens a Windows program, which doesn't exist on Android.");
            return;
        }

        AndroidFolders.Open(path);
    }
}

// Opens the menu's own files in Hydralum's editor (App/.../setup/FilesDialog.java), over the game. Anything else, or
// without that app, opens a folder in the phone's own Files app. Not every phone allows that, so the place is always named in words
// too, the way file managers show it, and the full path is copied.
internal static class AndroidFolders
{
    private static readonly string[] StorageRoots = { "/storage/emulated/0/", "/sdcard/", "/storage/self/primary/" };
    private const int NewTask = 0x10000000;   // Files gets its own window, so closing the game doesn't close it

    internal static void Open(string path)
    {
        path = path.Replace('\\', '/').TrimEnd('/');
        if (Edit(path)) return;
        GUIUtility.systemCopyBuffer = path;

        string file = File.Exists(path) ? Path.GetFileName(path) : null;
        string folder = file == null ? path : path.Substring(0, path.Length - file.Length - 1);
        string root = StorageRoots.FirstOrDefault(r => folder.StartsWith(r, StringComparison.OrdinalIgnoreCase));
        string inside = root == null ? null : folder.Substring(root.Length);
        string place = inside == null ? folder : "Internal storage > " + inside.Replace("/", " > ");
        if (file != null) place += " > " + file;

        bool opened = false;
        if (inside != null)
        {
            try { ShowInFiles(inside); opened = true; }
            catch (Exception ex) { AndroidBoot.Log.LogWarning($"The Files app couldn't open the folder: {ex.Message}"); }
        }
        AndroidShared.Toast(opened ? $"Opening in Files:\n{place}" : $"Find it in your Files app (path copied):\n{place}");
    }

    private static bool Edit(string path)
    {
        if (path.IndexOf("/BepInEx/config", StringComparison.Ordinal) < 0) return false;
        try
        {
            var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var editor = new AndroidJavaClass("dev.allofus.fusioncore.setup.FilesDialog");
            editor.CallStatic("open", player.GetStatic<AndroidJavaObject>("currentActivity"), Text(path));
            return true;
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Hydralum's file editor isn't here: {ex.Message}");
            return false;
        }
    }

    private static void ShowInFiles(string inside)
    {
        int flags = NewTask;
        string address = "content://com.android.externalstorage.documents/document/" + Uri.EscapeDataString("primary:" + inside);
        var uris = new AndroidJavaClass("android.net.Uri");
        var uri = uris.CallStatic<AndroidJavaObject>("parse", Text(address));
        var intent = new AndroidJavaObject("android.content.Intent", Text("android.intent.action.VIEW"));
        intent.Call<AndroidJavaObject>("setDataAndType", uri, Text("vnd.android.document/directory"));
        intent.Call<AndroidJavaObject>("addFlags", System.Runtime.CompilerServices.Unsafe.As<int, Il2CppSystem.Int32>(ref flags).BoxIl2CppObject());
        var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        activity.Call("startActivity", intent);
    }

    internal static Il2CppSystem.Object Text(string text) => (Il2CppSystem.String)text;
}

// ---------------------------------------------------------------------------------------------------
// Touch UI: floating menu button, keyboard bridge, toasts. Only the owner plugin draws it.
// ---------------------------------------------------------------------------------------------------
internal static class TouchOverlay
{
    // Preferred menu to open when nothing is open (Malum drives both menus on PC unless Dual Menu is on).
    private static readonly string[] OpenOrder = { "Malum", "Hydra" };

    private static Rect buttonRect;
    private static bool buttonPlaced;
    private static bool dragging;
    private static Vector2 dragStart;
    private static Vector2 dragOffset;
    private static bool dragMoved;

    private static string currentToast;
    private static float toastUntil;

    private static float Unit => Mathf.Max(48f, Screen.height / 12f);

    // The buttons are a column down the left side, clear of the camera notch.
    private static float Left => Mathf.Clamp(Screen.safeArea.x, 0f, Screen.width * 0.1f) + Unit * 0.15f;
    private static float ColumnHeight => Unit * (AndroidShared.PickMenuType != null ? 4.2f : 3.1f);
    private static bool Showing => !AndroidShared.HasNewMenu || AndroidShared.AnyMenuOpen;

    // How far from the left a menu window can sit without covering the buttons.
    internal static float LeftRoom => Left + Unit * 1.75f;

    // `point` counts down from the top of the screen.
    internal static bool Covers(Vector2 point)
        => AndroidShared.IsOwner && Showing && buttonPlaced
           && (dragging || new Rect(buttonRect.x, buttonRect.y, buttonRect.width, AndroidShared.AnyMenuOpen ? ColumnHeight : buttonRect.height).Contains(point));

    // Called from the plugin's own OnGUI (postfix), every IMGUI event.
    internal static void OnGUI()
    {
        if (!AndroidShared.IsOwner) return;
        try
        {
            if (Showing)
            {
                DrawMenuButton();
                KeyboardBridge.DrawButton(Unit, buttonRect);
                DrawAccountButton();
                DrawTypeButton();
            }
            AccountPanel.Draw(Unit);
            DrawToast();
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogError($"Touch overlay: {ex.Message}");
        }
    }

    internal static void Tick()
    {
        if (!AndroidShared.IsOwner) return;
        KeyboardBridge.Tick();
    }

    private static void DrawMenuButton()
    {
        float u = Unit;
        if (!buttonPlaced || buttonRect.width != u * 1.6f)
        {
            buttonRect = new Rect(Left, Screen.height * 0.30f, u * 1.6f, u * 0.9f);
            buttonPlaced = true;
        }

        // Drag to move (press and slide), tap to toggle.
        Event e = Event.current;
        if (e != null)
        {
            if (e.type == EventType.MouseDown && buttonRect.Contains(e.mousePosition))
            {
                dragging = true; dragMoved = false; dragStart = e.mousePosition; dragOffset = e.mousePosition - buttonRect.position;
            }
            else if (e.type == EventType.MouseDrag && dragging)
            {
                if ((e.mousePosition - dragStart).sqrMagnitude > u * u * 0.04f) dragMoved = true;
                if (dragMoved)
                {
                    buttonRect.position = e.mousePosition - dragOffset;
                    buttonRect.x = Mathf.Clamp(buttonRect.x, 0, Screen.width - buttonRect.width);
                    buttonRect.y = Mathf.Clamp(buttonRect.y, 0, Screen.height - (AndroidShared.AnyMenuOpen ? ColumnHeight : buttonRect.height));
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseUp && dragging)
            {
                dragging = false;
                if (dragMoved) { e.Use(); return; }
            }
        }

        int prevFont = GUI.skin.button.fontSize;
        GUI.skin.button.fontSize = (int)(u * 0.32f);
        bool open = AndroidShared.AnyMenuOpen;
        if (GUI.Button(buttonRect, open ? "Close" : "Hydralum") && !dragMoved)
        {
            if (open)
            {
                foreach (string name in AndroidShared.Menus.Keys) AndroidShared.SetOpen(name, false);
                KeyboardBridge.Close();
            }
            else
            {
                string first = OpenOrder.FirstOrDefault(n => AndroidShared.Menus.ContainsKey(n)) ?? AndroidShared.Menus.Keys.FirstOrDefault();
                if (first != null) AndroidShared.SetOpen(first, true);
                AccountPanel.Visible = false;
            }
        }
        GUI.skin.button.fontSize = prevFont;
    }

    // Under the Keyboard button while a menu is open: opens the Innersloth sign-in panel.
    private static void DrawAccountButton()
    {
        if (!AndroidShared.AnyMenuOpen && !AccountPanel.Visible) return;
        float u = Unit;
        var rect = new Rect(buttonRect.x, buttonRect.yMax + u * 1.3f, buttonRect.width, u * 0.9f);
        int prevFont = GUI.skin.button.fontSize;
        GUI.skin.button.fontSize = (int)(u * 0.3f);
        if (GUI.Button(rect, AccountPanel.Visible ? "Hide" : "Account"))
        {
            AccountPanel.Visible = !AccountPanel.Visible;
            if (AccountPanel.Visible)
            {
                // Menu windows always draw above plain IMGUI, so close them while the panel is up.
                foreach (string name in AndroidShared.Menus.Keys) AndroidShared.SetOpen(name, false);
                KeyboardBridge.Close();
            }
        }
        GUI.skin.button.fontSize = prevFont;
    }

    // The last one: back to the touch menu.
    private static void DrawTypeButton()
    {
        if (AndroidShared.PickMenuType == null || !AndroidShared.AnyMenuOpen) return;
        float u = Unit;
        int prevFont = GUI.skin.button.fontSize;
        GUI.skin.button.fontSize = (int)(u * 0.26f);
        if (GUI.Button(new Rect(buttonRect.x, buttonRect.yMax + u * 2.4f, buttonRect.width, u * 0.9f), "Menu Type"))
        {
            KeyboardBridge.Close();
            AndroidShared.PickMenuType();
        }
        GUI.skin.button.fontSize = prevFont;
    }

    private static void DrawToast()
    {
        if (Time.realtimeSinceStartup > toastUntil)
        {
            currentToast = AndroidShared.Toasts.TryDequeue(out string next) ? next : null;
            if (currentToast != null) toastUntil = Time.realtimeSinceStartup + 4f;
        }
        if (currentToast == null) return;

        float u = Unit;
        int prevFont = GUI.skin.box.fontSize;
        bool prevWrap = GUI.skin.box.wordWrap;
        GUI.skin.box.fontSize = (int)(u * 0.28f);
        GUI.skin.box.wordWrap = true;
        float width = Screen.width * 0.6f, height = GUI.skin.box.CalcHeight(new GUIContent(currentToast), width) + u * 0.2f;   // as tall as its text
        GUI.Box(new Rect(Screen.width * 0.2f, Screen.height - u * 0.6f - height, width, height), currentToast);
        GUI.skin.box.fontSize = prevFont;
        GUI.skin.box.wordWrap = prevWrap;
    }
}

// Bridges the Android on-screen keyboard into the menus. Both menus read typed text from raw IMGUI
// KeyDown events (their text boxes are "click to type"), so the bridge turns what you type on the
// on-screen keyboard into queued KeyDown events: characters, Backspace, and Return when you press Done.
internal static class KeyboardBridge
{
    private static TouchScreenKeyboard keyboard;
    private static string lastText = "";

    internal static void DrawButton(float u, Rect menuButton)
    {
        if (!AndroidShared.AnyMenuOpen && keyboard == null) return;

        var rect = new Rect(menuButton.x, menuButton.yMax + u * 0.2f, menuButton.width, u * 0.9f);
        int prevFont = GUI.skin.button.fontSize;
        GUI.skin.button.fontSize = (int)(u * 0.3f);
        if (GUI.Button(rect, keyboard == null ? "Keyboard" : "Done")) Toggle();
        GUI.skin.button.fontSize = prevFont;
    }

    private static void Toggle()
    {
        if (keyboard != null) { Finish(true); return; }
        try
        {
            lastText = "";
            keyboard = TouchScreenKeyboard.Open("", TouchScreenKeyboardType.Default, false, false, false, false, "Tap a menu text box first, then type");
        }
        catch (Exception ex)
        {
            keyboard = null;
            AndroidShared.Toast($"On-screen keyboard unavailable: {ex.Message}");
        }
    }

    internal static void Close()
    {
        if (keyboard != null) Finish(false);
    }

    internal static void Tick()
    {
        if (keyboard == null) return;
        try
        {
            string text = keyboard.text ?? "";
            if (text != lastText)
            {
                int common = 0;
                while (common < text.Length && common < lastText.Length && text[common] == lastText[common]) common++;
                for (int i = common; i < lastText.Length; i++) QueueKey(KeyCode.Backspace, '\0');
                for (int i = common; i < text.Length; i++) QueueKey(KeyCode.None, text[i]);
                lastText = text;
            }

            var status = keyboard.status;
            if (status == TouchScreenKeyboard.Status.Done) Finish(true);
            else if (status == TouchScreenKeyboard.Status.Canceled || status == TouchScreenKeyboard.Status.LostFocus) Finish(false);
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Keyboard bridge: {ex.Message}");
            keyboard = null;
        }
    }

    private static void Finish(bool pressReturn)
    {
        if (pressReturn) QueueKey(KeyCode.Return, '\0');
        try { if (keyboard != null) keyboard.active = false; } catch { }
        keyboard = null;
        lastText = "";
    }

    private static void QueueKey(KeyCode code, char ch)
    {
        try
        {
            var ev = new Event();
            ev.type = EventType.KeyDown;
            ev.keyCode = code;
            ev.character = ch;
            Event.QueueEvent(ev);
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Could not queue key {code}/{(int)ch}: {ex.Message}");
        }
    }
}
