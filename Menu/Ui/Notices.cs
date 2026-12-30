// The notifications, in the corner at the bottom right. Hydra keeps the list and says how long each one stays; this
// draws them in the menu's font and colours. Hydra draws them itself while the touch menu can't.

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HydraMenu.ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HydralumMobile;

internal sealed class Notices
{
    private const float Width = 270f, Inside = 12f, Gap = 6f, Line = 3f, Most = 0.55f;     // Most: of the screen's height

    private readonly RectTransform root;
    private readonly float room;
    private readonly List<(Notification Of, RectTransform Box, RectTransform Left, float Height)> shown = new();
    private float nextMove;

    internal Notices(RectTransform canvas, float scale, Vector2 screen, Rect safe)
    {
        root = Kit.Rect("Notices", canvas);
        root.gameObject.AddComponent<Canvas>();        // its lines move all the time, and that shouldn't redraw the menu
        float unit = 0.9f / Platform.SizeFactor;       // the same size at every Menu size
        root.localScale = new Vector3(unit, unit, 1f);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1, 0);
        root.anchoredPosition = new Vector2(-(screen.x - safe.xMax) / scale - Gap, safe.y / scale + Gap);
        root.sizeDelta = new Vector2(Width, 0);
        room = safe.height / scale / unit * Most;
        root.gameObject.SetActive(false);
    }

    internal bool Active => root.gameObject.activeSelf;

    // `hide`: something else has the screen.
    internal void Tick(bool hide)
    {
        HydralumAndroid.Hydra.AndroidShared.DrawsNotices = !hide;
        NotificationManager all = HydraMenu.Hydra.notifications;
        bool show = !hide && all != null && !all.disableNotifications && all.notifications.Count > 0;
        if (show != Active)
        {
            root.gameObject.SetActive(show);
            Theme.Changed();
        }
        if (!show)
        {
            if (shown.Count > 0) Clear();
            HydralumAndroid.Hydra.AndroidShared.NoticesShown = 0;
            return;
        }

        if (!Same(all.notifications)) Change(all.notifications);
        HydralumAndroid.Hydra.AndroidShared.NoticesShown = shown.Count;
        if (Time.unscaledTime < nextMove) return;
        nextMove = Time.unscaledTime + 0.05f;
        foreach (var (of, _, left, _) in shown) left.anchorMax = new Vector2(Mathf.Clamp01(1f - of.lifetime / Mathf.Max(0.01f, of.ttl)), 0);
    }

    // Older ones are at the bottom, so new ones only come on top. What doesn't fit waits until there's room.
    private bool Same(List<Notification> all)
    {
        for (int i = 0; i < shown.Count; i++)
            if (i >= all.Count || !ReferenceEquals(all[i], shown[i].Of)) return false;
        return shown.Count == all.Count || full == all.Count;
    }

    private int full = -1;      // how many there were when they didn't all fit
    private Notification waits;     // the first that didn't, and how tall it is
    private float waitsHeight;

    private void Clear()
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            GameObject child = root.GetChild(i).gameObject;
            child.SetActive(false);
            UnityEngine.Object.Destroy(child);
        }
        shown.Clear();
        full = -1;
        waits = null;
    }

    private static void Destroy(RectTransform box)
    {
        box.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(box.gameObject);
    }

    // The ones that are over go, the others move down, and new ones come on top.
    private void Change(List<Notification> all)
    {
        nextMove = 0;
        full = -1;
        int there = 0;
        float up = 0;
        for (int i = 0; i < shown.Count; i++)
        {
            var one = shown[i];
            if (there >= all.Count || !ReferenceEquals(all[there], one.Of)) { Destroy(one.Box); continue; }
            one.Box.anchoredPosition = new Vector2(0, up);
            up += one.Height + Gap;
            shown[there++] = one;
        }
        shown.RemoveRange(there, shown.Count - there);

        for (int i = there; i < all.Count; i++)
        {
            Notification one = all[i];
            if (ReferenceEquals(one, waits) && up > 0 && up + waitsHeight > room) { full = all.Count; break; }
            Image back = Kit.Box("Notice", root, new Color(Style.SolidRail.r, Style.SolidRail.g, Style.SolidRail.b, 0.94f));
            Kit.Round(back, Style.ButtonRadius);
            float inner = Width - Inside * 2, y = 8f;
            y += Write("Title", back.transform, one.title, Style.SmallSize, Style.Accent, y, inner) + 2f;
            y += Write("Text", back.transform, one.message, Style.NoteSize, Style.Text, y, inner) + 8f + Line;
            if (up > 0 && up + y > room)
            {
                Destroy(back.rectTransform);
                full = all.Count;
                waits = one;
                waitsHeight = y;
                break;
            }
            RectTransform box = back.rectTransform;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(1, 0);
            box.anchoredPosition = new Vector2(0, up);
            box.sizeDelta = new Vector2(Width, y);
            up += y + Gap;

            // How long it still stays, clear of the round corners
            RectTransform lane = Kit.Rect("Lane", box);
            lane.anchorMin = Vector2.zero;
            lane.anchorMax = new Vector2(1, 0);
            lane.offsetMin = new Vector2(Inside, 3f);
            lane.offsetMax = new Vector2(-Inside, 3f + Line);
            RectTransform left = Kit.Box("Left", lane, Style.Accent).rectTransform;
            left.anchorMin = Vector2.zero;
            left.anchorMax = new Vector2(1, 0);
            left.offsetMin = Vector2.zero;
            left.offsetMax = new Vector2(0, Line);
            shown.Add((one, box, left, y));
        }
        Theme.Changed();
    }

    private static float Write(string name, Transform parent, string text, float size, Color color, float y, float width)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        TextMeshProUGUI label = Kit.Label(name, parent, Safe(text), size, color, TextAlignmentOptions.TopLeft, wrap: true, rich: true);
        float height = Kit.TextHeight(label, width);
        Kit.TopLeft(label.rectTransform, Inside, y, width, height);
        return height;
    }

    // Players' names are in these: colours stay, anything else could make the text huge or move it.
    internal static string Safe(string text)
        => Regex.Replace(Regex.Replace(text, "</?size[^<>]*>", "", RegexOptions.IgnoreCase), @"<(?!/?(color|b|i)\b[^<>]*>)", "<\u200B", RegexOptions.IgnoreCase);
}
