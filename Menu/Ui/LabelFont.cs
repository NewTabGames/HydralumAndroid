// Another font on one of the game's labels, with the outline the game gives its letters.

using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace HydralumMobile;

internal sealed class LabelFont
{
    private TMP_Text label;
    private TMP_FontAsset games, mine;      // null while the game's own font is there
    private Material look, myLook;          // the game's outline and colours, and those on the other font
    private readonly List<(Material Look, Material Mine)> made = new();        // the game switches between a few on one label

    // The font the game gave this label
    internal TMP_FontAsset Games(TMP_Text now) => now == null ? null : now == label && games != null ? games : now.font;

    // No font puts the game's back. True when the label changed.
    internal bool Update(TMP_Text now, TMP_FontAsset font)
    {
        if (now != label)       // every game makes new buttons
        {
            if (label != null) Update(label, null);
            label = now;
            Forget();
        }
        if (now == null || (font == null && games == null)) return false;
        if (font == null)
        {
            Material last = now.fontSharedMaterial;
            if (last != myLook) look = last;
            now.font = games;
            now.fontSharedMaterial = look;
            Forget();
            return true;
        }

        Material there = now.fontSharedMaterial;
        if (games == null) { games = now.font; look = there; }
        else if (there != myLook) look = there;     // the game picked one for its own font again
        bool other = mine != font;
        if (other)
        {
            now.font = font;
            Clear();
            mine = font;
            there = null;
        }
        myLook = On(font);
        if (there != myLook) now.fontSharedMaterial = myLook;
        return other;
    }

    private Material On(TMP_FontAsset font)
    {
        foreach (var (from, there) in made)
            if (from == look) return there;
        var it = new Material(look);
        it.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        Material plain = font.material;
        it.SetTexture("_MainTex", plain.GetTexture("_MainTex"));
        foreach (string value in new[] { "_GradientScale", "_TextureWidth", "_TextureHeight", "_WeightNormal", "_WeightBold" })
            if (it.HasProperty(value) && plain.HasProperty(value)) it.SetFloat(value, plain.GetFloat(value));

        // Outlines are measured in the font's own picture, so they're changed to look as thick as on the game's font
        float same = Reach(games, look) / Reach(font, plain);
        if (same > 0f && same < 10f)
        {
            Thicker(it, "_FaceDilate", same);
            Thicker(it, "_OutlineWidth", same);
            Thicker(it, "_UnderlayDilate", same * Left(look) / Left(it));       // the outermost one
        }
        made.Add((look, it));
        return it;
    }

    private static void Thicker(Material it, string value, float times)
    {
        if (it.HasProperty(value)) it.SetFloat(value, Mathf.Clamp(it.GetFloat(value) * times, -1f, 1f));
    }

    // How far around a letter the font's picture goes, for letters of the same size
    private static float Reach(TMP_FontAsset font, Material its) => (its.GetFloat("_GradientScale") - 1f) * font.faceInfo.scale / font.faceInfo.pointSize;

    // How much of that TextMeshPro leaves for the outermost outline
    private static float Left(Material its) => Mathf.Max(0.05f, 1f - Mathf.Max(its.GetFloat("_WeightNormal"), its.GetFloat("_WeightBold")) / 4f - its.GetFloat("_FaceDilate"));

    private void Clear()
    {
        foreach (var (_, it) in made) Object.Destroy(it);
        made.Clear();
        myLook = null;
    }

    private void Forget()
    {
        Clear();
        games = mine = null;
        look = null;
    }
}
