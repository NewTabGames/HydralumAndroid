// Your own word on one of the game's labels. Everything else about the label stays the game's, which also shrinks a long
// word to fit.

using TMPro;

namespace HydralumMobile;

internal sealed class LabelWord
{
    private TMP_Text label;
    private string games, mine;     // null while the game's own word is there

    // An empty word puts the game's back.
    internal void Update(TMP_Text now, string word)
    {
        if (now != label)       // every game makes a new button
        {
            label = now;
            games = mine = null;
        }
        if (now == null || (word.Length == 0 && mine == null)) return;
        string there = now.text;
        if (there != mine) games = there;       // the game wrote its own again, maybe in another language
        if (word.Length == 0)
        {
            if (there == mine) now.text = games;
            games = mine = null;
        }
        else if (there != word || mine != word)
        {
            now.text = word;
            mine = word;
        }
    }
}
