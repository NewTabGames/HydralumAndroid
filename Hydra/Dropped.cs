// Writes down the game messages Hydra's protection throws away (rewrite-rules.txt adds the calls). Now and then one
// of those was needed, and a player who misses it has no other way to tell.

namespace HydralumAndroid.Hydra;

internal static class Dropped
{
    internal static int Count { get; private set; }

    internal static bool Large(int length) => Add($"{length} bytes, more than Block Large Game Messages allows");
    internal static bool Unknown(int kind) => Add($"kind {kind} doesn't exist, stopped by Block Invalid Game Data");

    // An attack sends thousands of them.
    private static bool Add(string why)
    {
        Count++;
        if (Count <= 20 || Count % 500 == 0) AndroidBoot.Log.LogWarning($"Threw away game message {Count}: {why}");
        return true;
    }
}
