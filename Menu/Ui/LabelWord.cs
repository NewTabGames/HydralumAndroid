// Your own word on one of the game's labels. Everything else about the label stays the game's, which also shrinks a long
// word to fit.

using System;
using TMPro;

namespace HydralumMobile;

internal sealed class LabelWord
{
    private TMP_Text label;
    private string games, mine;     // null while the game's own word is there

    // `wordFor` gets the game's word. When it gives an empty one, the game's comes back. True when the label changed.
    internal bool Update(TMP_Text now, Func<string, string> wordFor)
    {
        if (now != label)       // every game makes new buttons
        {
            label = now;
            games = mine = null;
        }
        if (now == null) return false;
        string there = now.text ?? "", before = there;
        if (there != mine) games = there;       // the game wrote its own again, maybe another one
        string word = wordFor(games);
        if (word.Length == 0)
        {
            if (mine != null && there == mine) now.text = there = games;
            games = mine = null;
        }
        else
        {
            if (there != word) now.text = there = word;
            mine = word;
        }
        return there != before;
    }
}
