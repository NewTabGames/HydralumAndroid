// Visuals > Screen > Game Button Text: your own words, and another font, on the game's buttons. Only you see them.
// One button can say several things (Use turns into Admin or Security, a role's into what it does), so the words belong
// to what the game wrote there and not to the button.

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace HydralumMobile;

internal static class GameButtons
{
    // Name: in the menu and in the settings file. Texts: what the game may call it.
    internal static readonly (string Name, string Group, StringNames[] Texts)[] All =
    {
        ("Kill", "Buttons", new[] { StringNames.KillLabel }),
        ("Use", "Buttons", new[] { StringNames.UseLabel }),
        ("Report", "Buttons", new[] { StringNames.ReportLabel }),
        ("Sabotage", "Buttons", new[] { StringNames.SabotageLabel }),
        ("Vent", "Buttons", new[] { StringNames.VentLabel, StringNames.VentAbility }),
        ("Pet", "Buttons", new[] { StringNames.PlayerPet }),
        ("Customize", "Buttons", new[] { StringNames.OptionsLabel }),
        ("Admin", "Buttons", new[] { StringNames.Admin }),
        ("Security", "Buttons", new[] { StringNames.Security }),
        ("Door Log", "Buttons", new[] { StringNames.DoorlogLabel }),
        ("Vitals", "Buttons", new[] { StringNames.VitalsLabel, StringNames.VitalsAbility }),
        ("Wardrobe", "Buttons", new[] { StringNames.Wardrobe }),
        ("Chat Send", "Buttons", new[] { StringNames.Send }),
        ("Shift", "Roles", new[] { StringNames.ShapeshiftAbility }),
        ("Unshift", "Roles", new[] { StringNames.ShapeshiftAbilityUndo }),
        ("Vanish", "Roles", new[] { StringNames.PhantomAbility }),
        ("Appear", "Roles", new[] { StringNames.PhantomAbilityUndo }),
        ("Acid", "Roles", new[] { StringNames.ViperAbility }),
        ("Track", "Roles", new[] { StringNames.TrackerAbility }),
        ("Untrack", "Roles", new[] { StringNames.TrackerAbilityUndo }),
        ("Interrogate", "Roles", new[] { StringNames.DetectiveAbility }),
        ("Notes", "Roles", new[] { StringNames.DetectiveAbilityNotes }),
        ("Protect", "Roles", new[] { StringNames.ProtectAbility }),
        ("Haunt", "Roles", new[] { StringNames.HauntAbilityName }),
        ("Influencer Message", "Roles", new[] { StringNames.SpiritGuideAbility }),
        ("Influencer Send", "Roles", new[] { StringNames.SpiritGuideAbilitySend }),
        ("Influencer Refresh", "Roles", new[] { StringNames.SpiritGuideAbilityRefresh }),
        ("Influencer Cancel", "Roles", new[] { StringNames.SpiritGuideAbilityCancel }),
    };

    // Buttons that only ever say one thing, for when the game calls it something else than expected
    private const int Kill = 0, Report = 2, Sabotage = 3, Vent = 4, Pet = 5, Admin = 7, ChatSend = 12, Any = -1;

    // In the settings file. The Influencer's were saved without the role's name first, and words from then are kept.
    internal static string Key(int i) => All[i].Name.Replace("Influencer ", "").Replace(" ", "");

    // For Malum's window, which has a list of its own
    internal static string Word(string name) => Array.FindIndex(All, b => b.Name == name) is >= 0 and var i ? Platform.ButtonText(i) : "";
    internal static void SetWord(string name, string word)
    {
        if (Array.FindIndex(All, b => b.Name == name) is >= 0 and var i) Platform.SetButtonText(i, word);
    }

    private sealed class Label
    {
        internal TMP_Text Text;
        internal int Usual;
        internal readonly LabelWord Word = new();
        internal readonly LabelFont Font = new();
        internal readonly Func<string, string> Mine;
        internal Label() => Mine = game => GameButtons.Mine(game, Usual);
    }

    private sealed class ChatLabel
    {
        private readonly LabelWord word = new();
        private readonly LabelFont font = new();
        private ChatInputFieldButton button;
        private bool changed;

        internal void Find(ChatInputFieldButton now)
        {
            if (now != button) changed = false;
            button = now;
        }

        internal void Update(bool wanted, bool withFont)
        {
            // Left alone while the chat is closed, unless the game's own has to come back
            if (button == null || (wanted ? !button.isActiveAndEnabled : !changed)) return;
            bool other = font.Update(button.text, withFont ? Fonts.ForChat(font.Games(button.text)) : null);
            other |= word.Update(button.text, wanted ? onChat : nothing);
            changed = wanted;
            if (other) button.UpdateSize();      // it's as wide as its word, and the text box gets the rest
        }
    }

    private static readonly Func<string, string> nothing = _ => "";
    // The chat says Send like the Influencer's button does, so its word goes by the button and not by what's on it
    private static readonly Func<string, string> onChat = _ => Platform.ButtonText(ChatSend).Trim();
    private static readonly ChatLabel[] chatLabels = { new(), new() };       // typing and quick chat

    private static readonly Label[] labels = Enumerable.Range(0, 9).Select(_ => new Label()).ToArray();
    private static IntPtr hud;
    private static float nextLook;
    private static bool touched, gone;

    // Runs after the game is done with its buttons for this frame: it writes some of them again and again.
    internal static void Tick()
    {
        if (gone) return;
        string font = Platform.ButtonFont;
        bool wanted = font.Length > 0 || Platform.AnyButtonText;
        if (!wanted && !touched) return;
        if (!HudManager.InstanceExists) return;
        FindLabels();
        if (wanted) ReadWords();
        TMP_FontAsset letters = font.Length > 0 ? Fonts.ForButtons() : null;
        foreach (Label label in labels)
        {
            label.Font.Update(label.Text, letters);
            label.Word.Update(label.Text, wanted ? label.Mine : nothing);
        }
        foreach (ChatLabel label in chatLabels) label.Update(wanted, letters != null);
        touched = wanted;
    }

    internal static void Restore()
    {
        gone = true;
        if (!touched) return;
        foreach (Label label in labels)
        {
            label.Font.Update(label.Text, null);
            label.Word.Update(label.Text, nothing);
        }
        foreach (ChatLabel label in chatLabels) label.Update(false, false);
    }

    private static void FindLabels()
    {
        HudManager now = HudManager.Instance;
        if (now.Pointer == hud && Time.unscaledTime < nextLook) return;
        hud = now.Pointer;
        nextLook = Time.unscaledTime + 1f;
        Set(0, now.KillButton, Kill);
        Set(1, now.UseButton, Any);
        Set(2, now.ReportButton, Report);
        Set(3, now.SabotageButton, Sabotage);
        Set(4, now.ImpostorVentButton, Vent);
        Set(5, now.PetButton, Pet);
        Set(6, now.AdminButton, Admin);
        Set(7, now.AbilityButton, Any);
        Set(8, now.SecondaryAbilityButton, Any);
        ChatController chat = now.Chat;
        chatLabels[0].Find(chat != null && chat.freeChatField != null ? chat.freeChatField.submitButton : null);
        chatLabels[1].Find(chat != null && chat.quickChatField != null ? chat.quickChatField.submitButton : null);
    }

    private static void Set(int i, ActionButton button, int usual)
    {
        labels[i].Text = button != null ? button.buttonLabelText : null;
        labels[i].Usual = usual;
    }

    // Your word for what the game wrote, or nothing.
    private static string Mine(string game, int usual)
    {
        bool known = words.TryGetValue(game, out List<int> which);
        if (known)
            foreach (int i in which)        // some languages use one word for two of them
                if (Platform.ButtonText(i).Trim() is { Length: > 0 } mine) return mine;
        return known || usual == Any ? "" : Platform.ButtonText(usual).Trim();
    }

    // ---- what the game calls them, in its language ---------------------------------------------------------------

    private static readonly Dictionary<string, List<int>> words = new(StringComparer.OrdinalIgnoreCase);
    private static IntPtr language;

    private static void ReadWords()
    {
        if (!TranslationController.InstanceExists) return;
        TranslationController all = TranslationController.Instance;
        if (all.currentLanguage == null || all.currentLanguage.Pointer == language) return;
        language = all.currentLanguage.Pointer;
        words.Clear();
        for (int i = 0; i < All.Length; i++)
            foreach (StringNames text in i == ChatSend ? Array.Empty<StringNames>() : All[i].Texts)
            {
                string word = all.GetString(text);
                if (string.IsNullOrEmpty(word)) continue;
                if (!words.TryGetValue(word, out List<int> which)) words[word] = which = new List<int>();
                if (!which.Contains(i)) which.Add(i);
            }
    }

    // For the menu: what the button says without your word.
    internal static string Usual(int i)
    {
        string word = TranslationController.InstanceExists ? TranslationController.Instance.GetString(All[i].Texts[0]) : null;
        return string.IsNullOrEmpty(word) ? All[i].Name : word;
    }
}
