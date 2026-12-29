// Malum's Game Button Text window (PC Version menu type) and the touch menu's page share one set of words and one font,
// and only the touch menu puts them on the buttons. The touch menu fills these in; rewrite-rules.txt makes Malum use them.
// Buttons go by name: the two lists don't have to be the same.

using System;

namespace HydralumAndroid.Malum;

internal static class GameButtonStore
{
    internal static Func<string, string> Word = _ => "";
    internal static Action<string, string> SetWord = (_, _) => { };
    internal static Func<string> Font = () => "";
    internal static Func<string, string> ChooseFont = _ => null;     // null when it worked, otherwise what went wrong
}
