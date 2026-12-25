// High Refresh Rate: many phones keep a game at 60 Hz until it asks for more. The game ships a small Java helper that
// asks on the phone's own UI thread; this borrows it. Plain JNI calls, because most of Unity's friendlier ones aren't
// in the game.

using System;
using UnityEngine;

namespace HydralumMobile;

internal static unsafe class RefreshRate
{
    private const string Helper = "com.google.androidgamesdk.SwappyDisplayManager";

    private static float now, best, nextLook;
    private static int bestMode;
    private static bool failed;

    internal static int Best => Mathf.RoundToInt(best);
    internal static float Now
    {
        get
        {
            if (!failed && Time.unscaledTime >= nextLook) Look();
            return now;
        }
    }

    internal static bool AtBest => best > 0f && now >= best - 1f;

    internal static string Text
    {
        get
        {
            if (!failed && Time.unscaledTime >= nextLook) Look();
            if (best <= 0f) return "Your screen's refresh rate is unknown.";
            if (AtBest && !Platform.HighRefresh) return $"Your screen already runs at its fastest, {best:0} Hz.";
            return $"Your screen: {now:0} Hz now, up to {best:0} Hz";
        }
    }

    // False when the phone or this version of the game can't do it.
    internal static bool Ask(bool fastest)
    {
        try
        {
            Look();
            if (fastest && bestMode == 0) return false;
            Frame(activity => SetMode(activity, fastest ? bestMode : 0));     // 0 = let the phone pick again
            nextLook = Time.unscaledTime + 1f;
            Platform.Log.LogInfo($"Refresh rate: asked for {(fastest ? $"{best:0} Hz (mode {bestMode})" : "the phone's own choice")}");
            return true;
        }
        catch (Exception ex)
        {
            Platform.LogError($"Refresh rate: {ex.Message}");
            return false;
        }
    }

    private static void Look()
    {
        nextLook = Time.unscaledTime + 1f;
        try { Frame(ReadModes); }
        catch (Exception ex) { failed = true; Platform.LogError($"Reading the refresh rate: {ex.Message}"); }
    }

    private static void ReadModes(IntPtr activity)
    {
        IntPtr display = Get(Get(activity, "getWindowManager", "()Landroid/view/WindowManager;"), "getDefaultDisplay", "()Landroid/view/Display;");
        IntPtr current = Get(display, "getMode", "()Landroid/view/Display$Mode;");
        int width = Int(current, "getPhysicalWidth"), height = Int(current, "getPhysicalHeight");
        now = Rate(current);

        float fastest = 0f;
        int mode = 0;
        IntPtr modes = Get(display, "getSupportedModes", "()[Landroid/view/Display$Mode;");
        int count = AndroidJNI.GetArrayLength(modes);
        for (int i = 0; i < count; i++)
        {
            IntPtr one = AndroidJNI.GetObjectArrayElement(modes, i);
            Check();
            if (Int(one, "getPhysicalWidth") != width || Int(one, "getPhysicalHeight") != height) continue;    // would change the phone's resolution too
            float rate = Rate(one);
            if (rate <= fastest) continue;
            fastest = rate;
            mode = Int(one, "getModeId");
        }
        best = fastest;
        bestMode = mode;
    }

    // Its constructor starts a listener that belongs to the engine, so the object is made without running it.
    private static void SetMode(IntPtr activity, int mode)
    {
        var helper = new AndroidJavaClass(Helper);
        IntPtr type = helper.GetRawClass();
        IntPtr holder = AndroidJNI.GetFieldID(type, "mActivity", "Landroid/app/Activity;");
        Check();
        IntPtr set = AndroidJNI.GetMethodID(type, "setPreferredDisplayModeId", "(I)V");
        Check();
        IntPtr made = AndroidJNI.AllocObject(type);
        Check();
        AndroidJNI.SetObjectField(made, holder, activity);
        long value = mode;
        AndroidJNI.CallVoidMethodUnsafe(made, set, (jvalue*)&value);
        Check();
        GC.KeepAlive(helper);
    }

    // ---- JNI -------------------------------------------------------------------------------------------------

    private static void Frame(Action<IntPtr> work)
    {
        if (AndroidJNI.PushLocalFrame(256) != 0) { AndroidJNI.ExceptionClear(); throw new InvalidOperationException("no room for Java objects"); }
        try
        {
            var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            IntPtr type = player.GetRawClass();
            IntPtr field = AndroidJNI.GetStaticFieldID(type, "currentActivity", "Landroid/app/Activity;");
            Check();
            IntPtr activity = AndroidJNI.GetStaticObjectField(type, field);
            Check();
            if (activity == IntPtr.Zero) throw new InvalidOperationException("the game has no activity");
            work(activity);
            GC.KeepAlive(player);
        }
        finally { AndroidJNI.PopLocalFrame(IntPtr.Zero); }
    }

    private static IntPtr Method(IntPtr on, string name, string signature)
    {
        IntPtr type = AndroidJNI.GetObjectClass(on);
        IntPtr id = AndroidJNI.GetMethodID(type, name, signature);
        AndroidJNI.DeleteLocalRef(type);
        Check(name);
        return id;
    }

    private static IntPtr Get(IntPtr on, string name, string signature)
    {
        IntPtr result = AndroidJNI.CallObjectMethodUnsafe(on, Method(on, name, signature), null);
        Check(name);
        return result != IntPtr.Zero ? result : throw new InvalidOperationException($"{name} gave nothing");
    }

    private static int Int(IntPtr on, string name)
    {
        int result = AndroidJNI.CallIntMethodUnsafe(on, Method(on, name, "()I"), null);
        Check(name);
        return result;
    }

    private static float Rate(IntPtr mode)
    {
        float result = AndroidJNI.CallFloatMethodUnsafe(mode, Method(mode, "getRefreshRate", "()F"), null);
        Check("getRefreshRate");
        return result;
    }

    // A Java error left waiting would crash the game at its next Java call.
    private static void Check(string doing = "Java")
    {
        IntPtr error = AndroidJNI.ExceptionOccurred();
        if (error == IntPtr.Zero) return;
        AndroidJNI.ExceptionClear();
        AndroidJNI.DeleteLocalRef(error);
        throw new InvalidOperationException($"{doing} failed");
    }
}
