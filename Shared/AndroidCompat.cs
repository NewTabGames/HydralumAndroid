// Hydralum Android port: compile-time stand-ins for game members that exist in the PC (Steam) build
// but not in the Android build of Among Us. They live in the global namespace so the PC source files
// see them without any `using`. A real member of the same name always wins over these, so if a future
// Android build gains the member back, the shim is simply ignored.
//
// (Things these can't cover, like nameof(IntroCutscene.OnDestroy), are handled by rewrite-rules.txt.)

using System;
using Il2CppInterop.Runtime;
using UnityEngine;

internal static class HydralumAndroidCompat
{
    extension(TextBoxTMP box)
    {
        // TextBoxTMP.caretPos isn't exposed by the Android interop. Read the native field by name if the
        // Android build still has it, otherwise assume the caret is at the end of the text.
        public int caretPos => HydralumAndroidFields.ReadInt(box, "caretPos", box.text?.Length ?? 0);
    }
}

internal static class HydralumAndroidFields
{
    // Reads an int field of a native IL2CPP object by name. Cached per class+field; returns fallback if
    // the field doesn't exist or anything goes wrong.
    private static readonly System.Collections.Generic.Dictionary<(IntPtr, string), int> offsets = new();

    public static unsafe int ReadInt(Il2CppSystem.Object obj, string field, int fallback)
    {
        try
        {
            if (obj == null || obj.Pointer == IntPtr.Zero) return fallback;
            IntPtr klass = IL2CPP.il2cpp_object_get_class(obj.Pointer);
            if (!offsets.TryGetValue((klass, field), out int offset))
            {
                IntPtr f = IL2CPP.GetIl2CppField(klass, field);
                offset = f == IntPtr.Zero ? -1 : (int)IL2CPP.il2cpp_field_get_offset(f);
                offsets[(klass, field)] = offset;
            }
            if (offset <= 0) return fallback;
            return *(int*)((byte*)obj.Pointer + offset);
        }
        catch { return fallback; }
    }
}

// Drawing helpers for GUI calls the Android game build has stripped. GUI.DrawTexture throws "Method
// unstripping failed"; GUI.Box(Rect, GUIContent, GUIStyle) exists natively, so a borderless white box does the
// same job. It is tinted by GUI.color exactly like the texture was.
internal static class HydralumAndroidGui
{
    private static GUIStyle fillStyle;
    private static GUIContent empty;

    internal static void FillScreen()
    {
        fillStyle ??= new GUIStyle();
        fillStyle.normal.background = Texture2D.whiteTexture;
        empty ??= new GUIContent("");
        GUI.Box(new Rect(0, 0, Screen.width, Screen.height), empty, fillStyle);
    }

    // GUIStyleState.background can be set on Android but probably not read. The menus read it only to notice that a
    // scene change destroyed their textures; those textures are HideAndDontSave, so "still there" is the right
    // answer when it can't be read. Asked once, so a missing getter doesn't throw every frame.
    private static bool cannotReadBackground;

    internal static bool HasBackground(GUIStyle style)
    {
        if (cannotReadBackground) return true;
        try { return style.normal.background != null; }
        catch { cannotReadBackground = true; return true; }
    }
}
