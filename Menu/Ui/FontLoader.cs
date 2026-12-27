// Makes a font file, or another font of the game's, into one the menu can write with. Fonts differ a lot in how big and wide they draw at the same size,
// so each is brought to the size of the game's own font: the menu's rows are made for that one.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace HydralumMobile;

internal static class FontLoader
{
    private const string Usual = "etaoin shrdlu cmETAOI NSHR 0123";

    // Throws, with words for the player, when it can't be used.
    // `around` is the room for an outline. `wider` is how much wider than the game's font it may get.
    internal static TMP_FontAsset Load(string file, TMP_FontAsset game, int around = 6, float wider = 1.12f)
    {
        Platform.ReadyForFonts(game);
        var source = new Font(System.IO.Path.GetFullPath(file));     // only a name would mean one of the phone's own fonts
        source.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 64, around, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (font == null) throw new InvalidOperationException("That font file can't be read.");
        font.name = "Hydralum " + System.IO.Path.GetFileNameWithoutExtension(file);
        font.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        font.material.hideFlags |= HideFlags.DontUnloadUnusedAsset;

        // All the usual letters now, so none has to be drawn while the menu is used
        var letters = new System.Text.StringBuilder();
        for (char c = ' '; c <= '~'; c++) letters.Append(c);
        font.TryAddCharacters(letters.ToString());
        foreach (char c in "AZaz09")
            if (!font.HasCharacter(c)) throw new InvalidOperationException("That font doesn't have normal letters and numbers.");

        Platform.SetFace(font, Sized(font, game, 1f, wider));
        Platform.AddFallback(font, game);       // what it doesn't have (arrows, other languages) comes from the game's font
        return font;
    }

    // Another of the game's fonts. The game writes with it too, so the menu gets its own copy.
    // `bolder`, `taller` and `apart` (space between letters) are for thin and narrow ones.
    internal static TMP_FontAsset Copy(TMP_FontAsset its, TMP_FontAsset game, float bolder, float taller, float apart)
    {
        TMP_FontAsset font = UnityEngine.Object.Instantiate(its);
        font.name = "Hydralum " + its.name;
        font.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        font.atlasPopulationMode = AtlasPopulationMode.Static;      // no new letters in the game's picture

        // Plain letters, whatever outline the game gives them
        var plain = new Material(game.material);
        plain.SetTexture("_MainTex", its.material.GetTexture("_MainTex"));
        foreach (string value in new[] { "_GradientScale", "_TextureWidth", "_TextureHeight", "_WeightNormal", "_WeightBold" })
            if (plain.HasProperty(value) && its.material.HasProperty(value)) plain.SetFloat(value, its.material.GetFloat(value));
        plain.SetFloat("_FaceDilate", bolder);
        plain.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        font.material = plain;
        font.normalSpacingOffset = apart;

        Platform.SetFace(font, Sized(font, game, taller));
        Platform.AddFallback(font, game);
        return font;
    }

    private static UnityEngine.TextCore.FaceInfo Sized(TMP_FontAsset font, TMP_FontAsset game, float taller = 1f, float wider = 1.12f)
    {
        UnityEngine.TextCore.FaceInfo face = font.faceInfo, usual = game.faceInfo;
        float now = 1f / face.pointSize, wanted = usual.scale / usual.pointSize;
        float tall = Height(game) * wanted / (Height(font) * now), wide = Width(game) * wanted / (Width(font) * now);
        // As tall as the game's, but not much wider, or everything in the menu would have to wrap
        float scale = Mathf.Min(tall * taller, wide * wider);
        if (!(scale > 0.05f && scale < 20f)) scale = 1f;

        float same = wanted / (scale * now);        // the lines sit where the game's do
        face.scale = scale;
        face.lineHeight = usual.lineHeight * same;
        face.ascentLine = usual.ascentLine * same;
        face.capLine = usual.capLine * same;
        face.meanLine = usual.meanLine * same;
        face.baseline = usual.baseline * same;
        face.descentLine = usual.descentLine * same;
        face.underlineOffset = usual.underlineOffset * same;
        face.strikethroughOffset = usual.strikethroughOffset * same;
        return face;
    }

    private static float Height(TMP_FontAsset font) => font.characterLookupTable.TryGetValue('H', out TMP_Character c) ? c.glyph.metrics.horizontalBearingY : 0f;

    private static float Width(TMP_FontAsset font)
    {
        float all = 0f;
        foreach (char letter in Usual)
            if (font.characterLookupTable.TryGetValue(letter, out TMP_Character c)) all += c.glyph.metrics.horizontalAdvance;
        return all;
    }
}
