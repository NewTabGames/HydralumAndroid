// Work that Malum does on every frame, also with the option off, but that nobody sees the difference of when it's done a
// few times a second. Used by lines in rewrite-rules.txt.

#if !HYDRA
using System;
using UnityEngine;

namespace HydralumAndroid.Malum;

internal static class Seldom
{
    private static float vents, map;

    // Hiding vent arrows that were left behind, while Vent ESP is off
    internal static bool Vents() => Due(ref vents, 0.25f);

    // Where everyone is, for the map during a meeting
    internal static bool Map() => Due(ref map, 0.1f);

    private static bool Due(ref float next, float every)
    {
        float now = Time.unscaledTime;
        if (now < next) return false;
        next = now + every;
        return true;
    }

    private static string keyName;
    private static KeyCode key;

    // Looks the menu key up once instead of three times a frame.
    internal static KeyCode Key(string name)
    {
        if (name == keyName) return key;
        KeyCode found = (KeyCode)Enum.Parse(typeof(KeyCode), name, true);
        keyName = name;
        return key = found;
    }
}
#endif
