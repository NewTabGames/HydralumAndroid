// The menu window: categories down the left, tabs and search along the top, one scrolling page of rows, and the
// floating button that opens it. The window sits on the right so the game's joystick stays usable.

using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HydralumMobile;

internal sealed class MenuWindow
{
    private const int MaxResults = 40;
    private const float RefreshEvery = 0.2f;

    private readonly List<Category> categories;
    private readonly Dictionary<Category, int> tabOf = new();
    private readonly Dictionary<Page, float> scrollOf = new();
    private readonly Stack<Page> opened = new();     // pages opened from a row; Back goes through them
    private List<RowView> rows = new();
    private readonly Page searchPage;
    private Category category;
    private string query;                            // null: not searching

    private Canvas canvas;
    private RectTransform root, panel, rail, bar, content, viewport, scrollLane, scrollMark, floating;
    private ControlStick controlStick;
    private HudView hud;
    private Notices notices;
    private ScrollRect scroll;
    private Image messageBox;
    private TextMeshProUGUI messageText;
    private float messageUntil;
    private EventSystem events;
    private EventSystem gameEvents;   // the game's own, suspended while we're open

    private Vector2 screen;                          // pixels this layout was made for
    private float scale;                             // pixels per dp
    private Rect safe;
    private bool pill, transparent;
    private float gap;                               // Rounded: the normal menu is a card, this far from the edges
    private RectTransform body;                      // Pill Menu: the results under the search bar
    private float pillTop, bodyHeight, wanted;       // wanted: how tall the results would like to be
    private bool upward;                             // the results open above the bar, when there's more room there
    private bool holdingPill, movedPill;
    private bool side, browsing;                     // Side Tabs; browsing: one of its categories is open
    private RectTransform strip, pageTabs;           // the categories, and the open one's tabs above its page
    private float stripHeight, tabsHeight;
    private Rect bodyAt;                             // the results or page, in dp from the top-left of the screen
    private Vector2 pillGrab;
    private bool neon, darkText;                     // Neon Menu: tabs along the top instead of beside the page
    private bool compact;                            // a small window: a list beside the page, and several options on a line
    private Vector2 window;                          // the ones that are a window, in dp
    private float headHeight;                        // its title and categories, above the bar with the tabs
    private float textFactor;
    private float pageWidth, barHeight = Style.Bar;
    private string barTabs;
    private Page shown;
    private string shownState;
    private float nextRefresh;
    private bool rebuild, layOutAgain;

    private bool pressing, dragged;
    private Vector2 pressAt, grabOffset;

    internal bool IsOpen { get; private set; }

    // While one of the old menus is open its own Close button is on screen instead.
    internal Func<bool> HideFloating;

    // PC Version: the Hydralum button opens those instead of this window.
    internal Action OpenPc;

    // Switches everything off until the game restarts.
    internal Action Disable;

    // The version this one has to be updated to, or null. While it's set, only the update screen shows.
    internal string UpdateTo;
    internal Action Download = () => Application.OpenURL(HydralumAndroidBrand.ReleasesUrl);
    internal Action Exit = Application.Quit;
    internal bool ShowsUpdate => canvas != null && updateScreen != null;
    private RectTransform updateScreen;

    internal MenuWindow(List<Category> categories)
    {
        this.categories = categories;
        category = categories[0];
        searchPage = new Page("Search", BuildSearch);
        Commands.Categories = categories;
    }

    // ---- called by the plugin --------------------------------------------------------------------------------

    internal void Open()
    {
        if (IsOpen || UpdateTo != null) return;
        if (Platform.Pc) { OpenPc?.Invoke(); return; }
        IsOpen = true;
        rebuild = true;
        nextEventsLook = 0;
        if (Platform.Pill && string.IsNullOrEmpty(query)) AskSearch();
    }

    // Opens on a page of Settings > Menu, or on another tab (and a page on top of that).
    internal void OpenAt(Page page, string categoryName = "Settings", string tabName = "Menu")
    {
        if (Kit.Font == null || UpdateTo != null) return;
        if (canvas == null || LayoutChanged()) BuildAll();      // now, because changing to another type forgets the open page
        IsOpen = true;
        panel.gameObject.SetActive(true);       // first, because text that isn't on the screen can't be measured to fit
        Go(categoryName, tabName);
        if (page != null) Push(page);
    }

    internal void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Platform.StopText();
        RememberScroll();
        if (panel != null) panel.gameObject.SetActive(false);
        Theme.Changed();
        if (events != null) events.gameObject.SetActive(false);
        if (gameEvents != null) { try { if (gameEvents) gameEvents.enabled = true; } catch { } }
    }

    internal void Tick()
    {
        if (Kit.Font == null && !FindFont()) return;
        if (canvas == null || LayoutChanged()) BuildAll();
        if (UpdateTo != null) { TickUpdate(); return; }
        if (IsOpen && Platform.Pc) { Close(); OpenPc?.Invoke(); }       // it was just picked

        bool covered = HideFloating != null && HideFloating();
        if (!covered && !pressing) KeepFloatingClear();
        bool showButton = !covered && !(IsOpen && noRoom);
        if (floating.gameObject.activeSelf != showButton) floating.gameObject.SetActive(showButton);
        if (showButton) TickFloating(); else pressing = false;

        TickResize();
        if (IsOpen && !resizing) TickPill(); else holdingPill = false;

        // The dummy-control joystick shows while the menu is closed and Control is active, so you can watch the dummy.
        bool stick = false;
        try { stick = (!IsOpen || (Small && !BodyShown)) && DummyTools.ControlActive; } catch { }
        controlStick.SetActive(stick);
        if (stick && !holdingPill) controlStick.Tick();

        if (IsOpen) Hud.Arrange(false);
        hud.Tick(covered, notHuds ??= point => OverHud(point) || (floating.gameObject.activeSelf && FloatingPixels().Contains(point)), underMenu ??= UnderMenu);

        notices.Tick(covered);

        if (!IsOpen)
        {
            if (hud.Active || notices.Active) Theme.Tick(root);
            return;
        }
        if (!panel.gameObject.activeSelf) panel.gameObject.SetActive(true);
        KeepInputOurs();
        if (resizing) return;

        TickSliders();
        foreach (RowView row in rows)
            if (row.IsSlider) row.PollSlider();

        if (layOutAgain)
        {
            Platform.Pointer(out _, out _, out bool touching);
            if (!touching) rebuild = true;
        }

        if (Time.unscaledTime >= nextRefresh || rebuild)
        {
            nextRefresh = Time.unscaledTime + RefreshEvery;
            TickBacks();
            try { Current.Tick?.Invoke(); }
            catch (Exception ex) { Platform.LogError($"Page {Current.Title}: {ex}"); Current.Tick = null; }
            if (ShownTabs() != barTabs) BuildBar();
            if (rebuild || shown != Current || State(Current) != shownState) ShowPage();
            else RefreshRows();
        }
        if (waiting != null)
        {
            BuildRows(fillTo, 16f, 4f);
            if (Small) SizeBody(Wants);
        }

        Theme.Tick(root);
        TickScrollBar();
        if (messageBox.gameObject.activeSelf && Time.unscaledTime > messageUntil) messageBox.gameObject.SetActive(false);
    }

    // True when this point (pixels, from the bottom left) belongs to the menu, so the game must ignore the touch.
    // `exact`: only by where it is, also while something is being dragged.
    internal bool Covers(Vector2 point, bool exact = false)
    {
        if (canvas == null) return false;
        if (ShowsUpdate) return true;
        if (!exact && (pressing || holdingPill)) return true;
        return OverHud(point) || (hud != null && hud.Covers(point));
    }

    private Func<Vector2, bool> notHuds;
    private Func<Rect, bool> underMenu;

    // Whether the open menu is over this place (dp, from the bottom left).
    private bool UnderMenu(Rect at)
    {
        if (!IsOpen || panel == null) return false;
        if (Small)
        {
            var top = new Rect(at.x, screen.y / scale - at.yMax, at.width, at.height);
            return HoldAt.Overlaps(top) || (BodyShown && bodyAt.Overlaps(top));
        }
        return PanelPixels().Overlaps(new Rect(at.position * scale, at.size * scale));
    }

    // What's drawn over the HUD buttons.
    private bool OverHud(Vector2 point)
    {
        if (controlStick != null && controlStick.Covers(point)) return true;
        if (IsOpen && panel != null)
        {
            Vector2 at = FromTop(point);
            if (Small ? HoldAt.Contains(at) || (BodyShown && bodyAt.Contains(at)) : PanelPixels().Contains(point)) return true;
        }
        return floating != null && floating.gameObject.activeSelf && FloatingPixels().Contains(point);
    }

    // ---- called by rows --------------------------------------------------------------------------------------

    internal void Push(Page page)
    {
        RememberScroll();
        Platform.StopText();
        opened.Push(page);
        scrollOf.Remove(page);
        rebuild = true;
        BuildBar();
    }

    internal void Back()
    {
        if (opened.Count > 0) opened.Pop();
        rebuild = true;
        BuildBar();
    }

    internal void RefreshSoon() => nextRefresh = 0;

    // A row's text changed and needs more or less room. Waits for the finger to lift, so a slider isn't lost mid-drag.
    private void TickUpdate()
    {
        if (updateScreen == null)
        {
            Close();
            pressing = holdingPill = false;
            floating.gameObject.SetActive(false);
            controlStick.SetActive(false);
            hud.Tick(true, null, null);
            notices.Tick(true);
            updateScreen = UpdateScreen.Build(root, screen.x / scale, screen.y / scale, UpdateTo, () => Download(), () => Exit());
        }
        KeepInputOurs();
    }

    internal void LayOutAgain() => layOutAgain = true;

    internal bool Showing(Page page) => IsOpen && shown == page;

    // Takes everything off the screen for good (after ejecting).
    internal void Remove()
    {
        Close();
        notices?.Tick(true);
        if (canvas != null) UnityEngine.Object.Destroy(canvas.gameObject);
        if (events != null) UnityEngine.Object.Destroy(events.gameObject);
        canvas = null;
        events = null;
    }

    // While a chat command runs: where messages go when the menu is closed, and that there was one.
    internal Action<string> Elsewhere;
    internal Action Heard;

    internal void Say(string message)
    {
        Heard?.Invoke();
        if (!IsOpen && Elsewhere != null) { Elsewhere(message); return; }
        if (messageBox == null) return;
        messageText.text = message ?? "";
        float height = Kit.TextHeight(messageText, pageWidth - Style.Pad * 2 - (Small ? 0 : gap * 2)) + 20f;   // as tall as the message needs
        if (Small) PlaceSmallMessage(Mathf.Max(40f, height));
        else messageBox.rectTransform.offsetMax = new Vector2(-gap, gap + Mathf.Max(40f, height));
        messageBox.gameObject.SetActive(true);
        messageUntil = Time.unscaledTime + 3.5f + Mathf.Max(0, messageText.text.Length - 50) * 0.04f;
    }

    // Whether a message is on this part of the screen (pixels, from the bottom left).
    internal bool MessageOn(Rect place)
    {
        if (!IsOpen || messageBox == null || !messageBox.gameObject.activeInHierarchy) return false;
        return PixelsOf(messageBox.rectTransform).Overlaps(place);
    }

    // Where something is drawn (pixels, from the bottom left).
    private Rect PixelsOf(RectTransform box)
    {
        Vector2 low = root.InverseTransformPoint(box.TransformPoint(box.rect.min)), high = root.InverseTransformPoint(box.TransformPoint(box.rect.max));
        return Rect.MinMaxRect(low.x * scale + screen.x / 2f, low.y * scale + screen.y / 2f, high.x * scale + screen.x / 2f, high.y * scale + screen.y / 2f);
    }

    // ---- a finger that lands on a slider: sideways or just a tap is for the slider, up or down scrolls the page ---------

    private RowView touched;         // the slider under the finger
    private bool slides, swipes;     // what it turned out to be
    private Vector2 landed;
    private float lastY, swipeSpeed;

    private void TickSliders()
    {
        Platform.Pointer(out Vector2 point, out bool down, out bool held);
        if (down)
        {
            LetGo();
            if (!PixelsOf(scroll.viewport).Contains(point)) return;
            touched = rows.Find(r => r.IsSlider && r.IsOn && r.Bar != null && PixelsOf(r.Bar).Contains(point));
            if (touched == null) return;
            touched.Wait();
            scroll.velocity = Vector2.zero;
            landed = point;
            return;
        }
        if (touched == null) return;
        if (!held)
        {
            if (swipes) scroll.velocity = new Vector2(0, swipeSpeed);
            LetGo();
            return;
        }

        Vector2 moved = point - landed;
        if (!slides && !swipes && moved.magnitude > 6f * scale)
        {
            slides = Mathf.Abs(moved.x) >= Mathf.Abs(moved.y);
            swipes = !slides;
            if (slides) touched.Free(); else touched.StayPut();
            lastY = landed.y;
        }
        if (!swipes) return;
        float up = (point.y - lastY) / scale;
        lastY = point.y;
        content.anchoredPosition = new Vector2(0, Mathf.Clamp(content.anchoredPosition.y + up, 0, Mathf.Max(0, content.sizeDelta.y - PageHeight)));
        swipeSpeed = Mathf.Lerp(swipeSpeed, up / Mathf.Max(0.001f, Time.unscaledDeltaTime), Time.unscaledDeltaTime * 10f);
    }

    private void LetGo()
    {
        touched?.Free();
        touched = null;
        slides = swipes = false;
        swipeSpeed = 0;
    }

    // Opens a category's tab directly (used by the preview, and handy for shortcuts later).
    internal void Go(string categoryName, string tabName = null)
    {
        Category to = categories.FirstOrDefault(c => c.Name == categoryName);
        if (to == null) return;
        int tab = tabName == null ? 0 : Math.Max(0, to.Tabs.FindIndex(t => t.Title == tabName));
        Choose(to, tab);
    }

    internal void Search(string text)
    {
        query = text ?? "";
        browsing = false;
        opened.Clear();
        scrollOf.Remove(searchPage);
        rebuild = true;
        BuildBar();
    }

    // ---- what to show ----------------------------------------------------------------------------------------

    private Page Current
    {
        get
        {
            if (opened.Count > 0) return opened.Peek();
            if (query != null || (Small && !browsing)) return searchPage;
            return category.Tabs[TabIndex(category)];
        }
    }

    private int TabIndex(Category c)
    {
        int index = tabOf.TryGetValue(c, out int saved) ? saved : 0;
        return index < c.Tabs.Count && c.Tabs[index].Shown ? index : 0;
    }

    private void Choose(Category to, int tab)
    {
        RememberScroll();
        Platform.StopText();
        query = null;
        foreach (Page page in scrollOf.Keys.Where(p => !categories.Any(c => c.Tabs.Contains(p))).ToList()) scrollOf.Remove(page);
        opened.Clear();
        category = to;
        browsing = side;
        tabOf[to] = tab;
        rebuild = true;
        BuildRail();
        BuildBar();
    }

    private static string State(Page page)
    {
        try { return page.Changes?.Invoke() ?? ""; }
        catch { return ""; }
    }

    internal static List<Row> RowsOf(Page page)
    {
        var builder = new PageBuilder();
        try { page.Build(builder); }
        catch (Exception ex)
        {
            Platform.LogError($"Page {page.Title}: {ex}");
            builder.Info("Part of this page couldn't be loaded. The log has the details.");
        }
        return builder.Rows;
    }

    // Every word has to appear in the row's name, note or heading. The results are the real rows, ready to use.
    private void BuildSearch(PageBuilder page)
    {
        string[] words = (query ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            if (!side) page.Info("Type the name of an option.");      // Side Tabs says it where the text goes
            return;
        }

        int found = 0;
        foreach (Category c in categories)
        foreach (Page tab in c.Tabs.Where(t => t.Shown))
        foreach (var (row, inside) in RowsWithin(tab))
        {
            if (row.Kind is RowKind.Heading or RowKind.Option or RowKind.Check || (row.Kind == RowKind.Info && !row.InSearch)) continue;
            string text = $"{row.Label} {row.Note} {row.Section} {tab.Title} {inside}{(row.NeedsHost ? " host" : "")}";
            if (!words.All(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
            if (++found > MaxResults) continue;
            string where = tab.Title == c.Name ? c.Name : $"{c.Name} > {tab.Title}";
            if (inside != null) where += $" > {inside}";
            if (row.Section.Length > 0 && row.Section != tab.Title) where += $" > {row.Section}";
            row.Note = string.IsNullOrEmpty(row.Note) ? where : $"{where}\n{row.Note}";
            page.Rows.Add(row);
        }

        if (found == 0) page.Info($"Nothing found for \"{query.Trim()}\".");
        if (found > MaxResults) page.Info($"{found - MaxResults} more. Keep typing to narrow it down.");
    }

    // A tab's rows, plus those of the pages it opens that are marked as searchable.
    private static IEnumerable<(Row row, string inside)> RowsWithin(Page tab)
    {
        foreach (Row row in RowsOf(tab))
        {
            yield return (row, null);
            if (row.Kind != RowKind.Link || !row.Target.Searchable) continue;
            foreach (Row deeper in RowsOf(row.Target)) yield return (deeper, row.Target.Title);
        }
    }

    // ---- layout ----------------------------------------------------------------------------------------------

    private bool LayoutChanged() => Platform.ScreenSize != screen || Platform.SafeArea != safe || Platform.Pill != pill || Platform.SideTabs != side || Platform.Neon != neon || Platform.Compact != compact || ((neon || compact) && Theme.DarkText != darkText) || Platform.Transparent != transparent || Platform.Rounded != Style.Rounded || Platform.TextFactor != textFactor || Platform.FontName != fontName || PickScale() != scale || (Look != look && !Touching);

    // Pixels per dp, from the screen's own density. Kept within a range where the menu still fits, because some
    // devices and emulators report a wrong density.
    private static float PickScale() => PickScale(Platform.SizeFactor);
    private static float PickScale(float size)
    {
        float height = Mathf.Min(Platform.ScreenSize.x, Platform.ScreenSize.y);
        float dpi = Platform.Dpi > 60f ? Platform.Dpi : 160f * height / 411f;
        return Mathf.Clamp(dpi / 160f, height / 700f, height / 360f) * size;
    }

    // The colours and the Hydralum button's looks. A slider changes them, so they wait until the finger is lifted.
    private (string back, string theme, bool rainbow, bool outline, float button, float buttonOpacity) look;
    private static (string, string, bool, bool, float, float) Look => (Platform.BackColor, Platform.BackColor == Style.LikeTheme ? Platform.Theme : "", Platform.BackColor == Style.LikeTheme && Platform.Rainbow, Platform.Outline, Platform.ButtonSize, Platform.ButtonOpacity);
    private static bool Touching
    {
        get
        {
            Platform.Pointer(out _, out _, out bool touching);
            return touching;
        }
    }

    // What lets the game show through. During a meeting or with the chat open that's text, so nearly nothing does then.
    private readonly List<Image> backs = new();
    private bool overText;
    private float solid;

    private void TickBacks()
    {
        if (!transparent || (Platform.TextBehind == overText && Platform.BackOpacity == solid)) return;
        overText = Platform.TextBehind;
        solid = Platform.BackOpacity;
        foreach (Image back in backs)
        {
            Color now = back.rectTransform == strip || back.rectTransform == bar ? Style.Strip : Style.Behind;
            if (overText) now.a = Mathf.Max(now.a, Style.OverText);
            back.color = now;
        }
    }

    private bool FindFont()
    {
        gameFont = Platform.FindFont();
        if (gameFont == null) return false;
        UseFont();
        return true;
    }

    private TMP_FontAsset gameFont;
    private string fontName = "";

    private void UseFont()
    {
        Kit.Font = Platform.PickFont(gameFont);
        Kit.ForgetSizes();
        fontName = Platform.FontName;       // after, because one that doesn't work goes back to the normal one
    }

    private void BuildAll()
    {
        string said = canvas != null && messageBox != null && messageBox.gameObject.activeSelf ? messageText.text : null;
        float saidUntil = messageUntil;
        RememberScroll();
        if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
        kept.Clear();
        ahead = null;
        making = null;
        makingRows = null;
        open = null;
        rows = new List<RowView>();
        spare.Clear();
        lines.Clear();
        tabs.Clear();
        tabsKey = null;
        waiting = null;
        shown = null;
        backs.Clear();
        overText = false;
        solid = Platform.BackOpacity;
        look = Look;
        screen = Platform.ScreenSize;
        safe = Platform.SafeArea;
        if (Platform.Pill && !pill) { opened.Clear(); query ??= ""; }
        if (Platform.SideTabs && !side) { opened.Clear(); query = null; }
        pill = Platform.Pill;
        side = Platform.SideTabs;
        neon = Platform.Neon;
        Style.Neon = neon;
        compact = Platform.Compact;
        Style.Compact = compact;
        Theme.Prepare();
        darkText = Theme.DarkText;
        headHeight = 0;
        heads.Clear();
        transparent = Platform.Transparent;
        Style.SeeThrough = transparent;
        Style.TakeColor();
        Style.Rounded = Platform.Rounded;
        gap = Style.Rounded ? 8f : 0f;
        if (!side) browsing = false;
        textFactor = Platform.TextFactor;
        if (Platform.FontName != fontName) UseFont();
        scale = PickScale();

        root = Kit.Rect("HydralumMenu", null);
        canvas = root.gameObject.AddComponent<Canvas>();
        Platform.SetUpCanvas(canvas);
        canvas.scaleFactor = scale;
        canvas.sortingOrder = 30000;
        root.gameObject.AddComponent<GraphicRaycaster>();

        hud = new HudView(root, scale, screen, safe);      // first, so everything else is over it
        controlStick = new ControlStick(root, scale);   // sizes are in dp like everything else; scale only reads the finger
        controlStick.SetActive(false);
        if (Small) BuildSmall(); else if (neon) BuildNeon(); else if (compact) BuildCompact(); else BuildPanel();
        BuildFloating();
        notices = new Notices(root, scale, screen, safe);      // last, so nothing covers them; they don't take taps
        panel.gameObject.SetActive(IsOpen);
        if (said != null) { Say(said); messageUntil = saidUntil; }
        rebuild = true;
    }

    private void BuildPanel()
    {
        window = WindowSize(scale, Platform.SizeFactor);
        body = strip = pageTabs = null;

        Image back = Kit.Box("Panel", root, Style.Behind, true);
        Kit.Round(back, Style.PanelRadius);
        panel = back.rectTransform;
        backs.Add(back);
        PlaceSaved();

        RectTransform inside = Kit.Rect("Inside", panel);
        inside.anchorMin = Vector2.zero;
        inside.anchorMax = new Vector2(0, 1);
        inside.pivot = new Vector2(0, 0.5f);
        inside.anchoredPosition = Vector2.zero;
        inside.sizeDelta = new Vector2(window.x, 0);
        pageWidth = window.x - Style.RailWidth;

        Image railBack = Kit.Box("Rail", inside, Style.Rail, true);
        Kit.Round(railBack, Style.PanelRadius, Corners.Left);
        rail = railBack.rectTransform;
        rail.anchorMin = Vector2.zero;
        rail.anchorMax = new Vector2(0, 1);
        rail.pivot = new Vector2(0, 0.5f);
        rail.anchoredPosition = Vector2.zero;
        rail.sizeDelta = new Vector2(Style.RailWidth, 0);

        Image barBack = Kit.Box("Bar", inside, Style.Rail, true);
        Kit.Round(barBack, Style.PanelRadius, Corners.TopRight);
        bar = barBack.rectTransform;
        Kit.Across(bar, 0, Style.Bar, Style.RailWidth, 0);

        BuildInside(inside);
        if (Platform.Outline) Kit.Outline(panel, NeonBorder, Style.PanelRadius);
        BuildRail();
        BuildBar();
    }

    private float PageLeft => neon ? 0 : compact ? ListWidth : Style.RailWidth;

    // The page, its scroll strip and the messages: the same in the normal menu and Neon Menu.
    private void BuildInside(RectTransform inside)
    {
        viewport = Kit.Box("Page", inside, Style.Over(Style.Page), true).rectTransform;
        Kit.Fill(viewport, PageLeft, headHeight + Style.Bar, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        content = Kit.Rect("Rows", viewport);
        Kit.Across(content, 0, 10f);
        scroll = MakeScroll(viewport, content);

        // Its own strip beside the page, so dragging it doesn't also drag the page the other way.
        scrollLane = Kit.Box("ScrollLane", inside, Color.clear, true).rectTransform;
        MakeScrollMark();
        gripping = false;

        messageBox = Kit.Box("Message", inside, Style.SolidControl, true);
        RectTransform box = messageBox.rectTransform;
        box.anchorMin = Vector2.zero;
        box.anchorMax = new Vector2(1, 0);
        box.pivot = new Vector2(0.5f, 0);
        box.offsetMin = new Vector2(PageLeft + gap, gap);
        box.offsetMax = new Vector2(-gap, gap + 40f);
        Kit.Round(messageBox, Style.ButtonRadius);
        messageText = Kit.Label("Text", messageBox.transform, "", Style.SmallSize, Style.Text, wrap: true);
        Kit.Fill(messageText.rectTransform, Style.Pad, 0, Style.Pad, 0);
        messageBox.gameObject.SetActive(false);
    }

    // Neon Menu: a window with a bright border. Its title and the categories are along the top, then the tabs and the page.
    private const float NeonBorder = 2f;

    // There's always room for the Hydralum button on one of its sides
    private float NeonWidth(float scale)
        => Mathf.Min(Mathf.Clamp(screen.x / scale * 0.6f, 440f, 640f), Mathf.Min(safe.width / scale - PillEdge * 2, screen.x / scale - (FloatSize + PillGap + 1f) * 2));

    // How big a window is at this Menu size, in dp of that size.
    private Vector2 WindowSize(float scale, float size)
        => neon || compact ? new Vector2(NeonWidth(scale), Mathf.Min(Mathf.Clamp(screen.y / scale * 0.9f, 300f, 540f) * Style.ShareAt(size), safe.height / scale - PillEdge * 2))
            : new Vector2(Mathf.Min(Mathf.Clamp(screen.x / scale * 0.68f, 460f, 640f), safe.width / scale - gap * 2), (screen.y / scale - gap * 2) * Style.ShareAt(size));

    private void BuildNeon()
    {
        window = WindowSize(scale, Platform.SizeFactor);
        pageWidth = window.x;
        rail = body = strip = pageTabs = null;

        Image back = Kit.Box("Neon", root, Style.Behind, true);
        Kit.Round(back, Style.PanelRadius);
        panel = back.rectTransform;
        backs.Add(back);
        PlaceSaved();

        const float side = 76f;
        Image title = Kit.Box("Title", panel, Style.Tab, true);
        Kit.Round(title, Style.PanelRadius, Corners.Top);
        Kit.Across(title.rectTransform, 0, Style.Bar);
        var name = Kit.Label("Text", title.transform, "Hydralum", Style.TextSize, Style.Text, TextAlignmentOptions.Center);
        Kit.Fill(name.rectTransform, side, 0, side, 0);
        Kit.Fit(name, Style.TextSize, window.x - side * 2, Style.Bar);
        TitleButton("Search", title.transform, false, side, Style.Accent, () => { Search(""); BuildRail(); AskSearch(); });
        TitleButton("Close", title.transform, true, side, Style.Muted, Close);

        BuildHeads();
        Image barBack = Kit.Box("Bar", panel, Style.Rail, true);
        bar = barBack.rectTransform;
        Kit.Across(bar, headHeight, Style.Bar);
        BuildInside(panel);
        Kit.Outline(panel, NeonBorder, Style.PanelRadius);        // last, so the page can't cover it
        BuildRail();
        BuildBar();
    }

    // The compact window: its name in a thin title, then Search and the categories as a plain list, with the tabs and
    // the page beside it.
    private const float ListWidth = 104f, TitleHeight = 32f, ListEdge = 6f;

    private void BuildCompact()
    {
        window = WindowSize(scale, Platform.SizeFactor);
        pageWidth = window.x - ListWidth;
        body = strip = pageTabs = null;

        Image back = Kit.Box("Compact", root, Style.Behind, true);
        Kit.Round(back, 8f);
        panel = back.rectTransform;
        backs.Add(back);
        PlaceSaved();

        RectTransform title = Kit.Rect("Title", panel);
        Kit.Across(title, 0, TitleHeight);
        var name = Kit.Label("Text", title, "Hydralum v" + HydralumAndroidBrand.Version, Style.SmallSize, Style.Accent);
        Kit.Fill(name.rectTransform, 10f, 0, 50f, 0);
        Kit.Fit(name, Style.SmallSize, window.x - 60f, TitleHeight);
        // Easier to hit than it looks
        Image close = Kit.Button("Close", title, Color.clear, Still(Close));
        Kit.TopRight(close.rectTransform, 0, 0, 44f, TitleHeight);
        Image face = Kit.Box("Face", close.transform, Style.Control);
        Kit.Round(face, 5f);
        Kit.TopRight(face.rectTransform, 7f, 6f, 24f, 20f);
        var sign = Kit.Label("Sign", face.transform, "-", Style.SmallSize, Style.Text, TextAlignmentOptions.Center);
        Kit.Fill(sign.rectTransform);

        headHeight = TitleHeight;
        rail = Kit.Rect("List", panel);
        rail.anchorMin = Vector2.zero;
        rail.anchorMax = new Vector2(0, 1);
        rail.pivot = new Vector2(0, 0.5f);
        rail.offsetMin = new Vector2(0, 0);
        rail.offsetMax = new Vector2(ListWidth, -TitleHeight);

        bar = Kit.Box("Bar", panel, Color.clear, true).rectTransform;
        Kit.Across(bar, headHeight, Style.Bar, ListWidth, 0);
        BuildInside(panel);
        Kit.Outline(panel, NeonBorder, 8f);
        BuildRail();
        BuildBar();
    }

    private float disableUntil;

    private void BuildList()
    {
        const float find = 28f, disable = 28f;
        float width = ListWidth - ListEdge * 2;
        if (lines.Count == 0)
        {
            Image field = Kit.Button("Find", rail, Style.Control, () => { Search(""); BuildRail(); AskSearch(); });
            Kit.TopLeft(field.rectTransform, ListEdge, 2f, width, find);
            var hint = Kit.Label("Text", field.transform, "Search...", Style.SmallSize, Style.Muted);
            Kit.Fill(hint.rectTransform, 8f, 0, 4f, 0);
            Kit.Fit(hint, Style.SmallSize, width - 12f, find);

            Image last = Kit.Button("Disable", rail, Style.Control, () =>
            {
                if (Time.unscaledTime > disableUntil)
                {
                    disableUntil = Time.unscaledTime + 3f;
                    Say("Tap it again to switch it all off until you restart the game.");
                    return;
                }
                disableUntil = 0;
                Disable?.Invoke();
            });
            RectTransform at = last.rectTransform;
            at.anchorMin = at.anchorMax = at.pivot = Vector2.zero;
            at.anchoredPosition = new Vector2(ListEdge, ListEdge);
            at.sizeDelta = new Vector2(width, disable);
            var off = Kit.Label("Text", last.transform, "Disable Menu", Style.SmallSize, Style.Red, TextAlignmentOptions.Center);
            Kit.Fill(off.rectTransform, 2f, 0, 2f, 0);
            Kit.Fit(off, Style.SmallSize, width - 6f, disable);
        }

        float top = find + 6f, height = Mathf.Clamp((window.y - TitleHeight - top - disable - ListEdge * 2) / categories.Count, 18f, 34f), y = top - height;
        foreach (Category c in categories)
        {
            Category to = c;
            bool current = c == category && query == null;
            y += height;
            if (!LineChanged(c, current)) continue;
            Image item = Kit.Button(c.Name, rail, Color.clear, () => Choose(to, TabIndex(to)));
            Kit.TopLeft(item.rectTransform, ListEdge, y, width, height);
            if (current)
            {
                Image fill = Kit.Box("Current", item.transform, Style.DarkAccent);
                Kit.Round(fill, 4f);
                Kit.Fill(fill.rectTransform);
            }
            var name = Kit.Label("Text", item.transform, c.Name, Style.TextSize, current ? Style.OnAccent : Style.Text);
            Kit.Fill(name.rectTransform, 6f, 0, 2f, 0);
            Kit.Fit(name, Style.TextSize, width - 8f, height);
            lines[c] = (item, current);
        }
    }

    private void TitleButton(string text, Transform title, bool right, float width, Color color, Action click)
    {
        Image button = Kit.Button(text, title, Color.clear, Still(click));
        if (right) Kit.TopRight(button.rectTransform, 4f, 4f, width - 8f, Style.Bar - 8f);
        else Kit.TopLeft(button.rectTransform, 4f, 4f, width - 8f, Style.Bar - 8f);
        var label = Kit.Label("Text", button.transform, text, Style.SmallSize, color, TextAlignmentOptions.Center);
        Kit.Fill(label.rectTransform);
        Kit.Fit(label, Style.SmallSize, width - 12f, Style.Bar - 8f);
    }

    // The categories, on as many lines as they need. The open one is filled with the accent colour.
    private readonly List<(Category category, TextMeshProUGUI name, GameObject fill)> heads = new();

    private void BuildHeads()
    {
        const float edge = 8f, between = 3f;
        RectTransform into = Kit.Rect("Categories", panel);
        var places = new List<(Image item, TextMeshProUGUI name, int tab, Rect place)>();
        for (int i = 0; i < categories.Count; i++)
        {
            Category to = categories[i];
            Image item = Kit.Button(to.Name, into, Style.Tab, () => Choose(to, TabIndex(to)));
            Image fill = Kit.Box("Current", item.transform, Style.Accent);
            Kit.Round(fill, Style.ButtonRadius);
            Kit.Fill(fill.rectTransform);
            var name = Kit.Label("Text", item.transform, to.Name, TabFits[0].size, Style.Text, TextAlignmentOptions.Center);
            fill.gameObject.SetActive(false);
            places.Add((item, name, i, default));
            heads.Add((to, name, fill.gameObject));
        }
        var fit = PlaceTabs(places, window.x - edge * 2);
        foreach (var (item, name, _, place) in places)
        {
            name.fontSize = fit.size;
            Kit.TopLeft(item.rectTransform, place.x + between, place.y + between, place.width - between * 2, place.height - between * 2);
            Kit.Fill(name.rectTransform);
        }
        float height = fit.lines == 1 ? Style.Bar : fit.lines * TabLine;
        Kit.Across(into, Style.Bar + between, height, edge, edge);
        headHeight = Style.Bar + height + between * 2;
    }

    private void MarkHead()
    {
        foreach (var (of, name, fill) in heads)
        {
            bool current = of == category && query == null;
            if (fill.activeSelf != current) fill.SetActive(current);
            name.color = current && darkText ? Style.DarkText : Style.Text;
        }
        Theme.Changed();
    }

    // For the buttons on what the menu is dragged by: they do nothing at the end of a slide.
    private Action Still(Action click) => () => { if (!movedPill) click(); };

    // The small menus leave most of the screen to the game.
    // Pill Menu is only a search bar. What it finds opens under it, or above it near the bottom.
    // Side Tabs is only the categories and Search. Tapping one opens it beside the strip, tapping it again
    // closes it. The Hydralum button stays on the screen and opens and closes the strip.
    private const float PillGap = 6f, StripWidth = 116f;

    private bool Small => pill || side;
    private Vector2 HoldSize => side ? new Vector2(StripWidth, stripHeight) : new Vector2(pageWidth, Style.Bar);     // the part that's always there
    private Vector2 MoveSize => Small ? HoldSize : window;
    private Rect HoldAt => new Rect(new Vector2(panel.anchoredPosition.x, pillTop), Small ? HoldSize : new Vector2(window.x, compact ? TitleHeight : Style.Bar));     // what it's dragged by
    private Vector2 FromTop(Vector2 point) => new Vector2(point.x, screen.y - point.y) / scale;

    private Vector2 SavedPlace         // 0..1 of the free space, like the floating button
    {
        get => neon ? Platform.NeonPlace : compact ? Platform.CompactPlace : side ? Platform.StripPlace : pill ? Platform.PillPlace : Platform.NormalPlace;
        set { if (neon) Platform.NeonPlace = value; else if (compact) Platform.CompactPlace = value; else if (side) Platform.StripPlace = value; else if (pill) Platform.PillPlace = value; else Platform.NormalPlace = value; }
    }

    private float PillWidth(float scale) => Mathf.Min(Mathf.Clamp(screen.x / scale * 0.5f, 340f, 440f), safe.width / scale - PillEdge * 2);

    private void BuildSmall()
    {
        float room = safe.width / scale - PillEdge * 2;
        pageWidth = PillWidth(scale);
        if (side)
        {
            // On a narrow screen the page gives up some width, so it fits beside the strip wherever that is.
            pageWidth = Mathf.Min(pageWidth, Mathf.Max(320f, (room - StripWidth) / 2f - PillGap), room - StripWidth - PillGap);
            stripHeight = StripRow * StripLines;
        }
        panel = Kit.Rect(side ? "SideTabs" : "Pill", root);
        rail = bar = strip = pageTabs = body = null;
        messageBox = null;
        tabsHeight = 0;
        PlaceSaved();

        if (side)
        {
            Image stripBack = Kit.Box("Strip", panel, Style.Strip, true);
            Kit.Round(stripBack, Style.PanelRadius);
            strip = stripBack.rectTransform;
            backs.Add(stripBack);
            Kit.Fill(strip);
            if (Platform.Outline) Kit.Outline(strip, NeonBorder, Style.PanelRadius);
        }
        else
        {
            Image back = Kit.Box("Bar", panel, Style.Strip, true);
            Kit.MakeRound(back, Style.Bar);
            bar = back.rectTransform;
            backs.Add(back);
            Kit.Fill(bar);
            if (Platform.Outline) Kit.Outline(panel, NeonBorder, Style.Bar / 2f, round: true);
        }

        Image bodyBack = Kit.Box("Results", panel, Style.Behind, true);
        Kit.Round(bodyBack, Style.PanelRadius);
        body = bodyBack.rectTransform;
        backs.Add(bodyBack);
        viewport = Kit.Box("Page", body, Style.Over(Style.Page), true).rectTransform;
        viewport.gameObject.AddComponent<RectMask2D>();
        content = Kit.Rect("Rows", viewport);
        Kit.Across(content, 0, 10f);
        scroll = MakeScroll(viewport, content);

        scrollLane = Kit.Box("ScrollLane", body, Color.clear, true).rectTransform;
        MakeScrollMark();
        gripping = false;
        if (side)
        {
            Image tabsBack = Kit.Box("Tabs", body, Style.Rail, true);
            Kit.Round(tabsBack, Style.PanelRadius, Corners.Top);
            pageTabs = tabsBack.rectTransform;
        }
        if (Platform.Outline) Kit.Outline(body, NeonBorder, Style.PanelRadius);        // over the page and its tabs
        PlacePage();
        SizeBody(0);

        messageBox = Kit.Box("Message", panel, Style.SolidControl);
        Kit.Round(messageBox, Style.ButtonRadius);
        messageText = Kit.Label("Text", messageBox.transform, "", Style.SmallSize, Style.Text, wrap: true);
        Kit.Fill(messageText.rectTransform, Style.Pad, 0, Style.Pad, 0);
        messageBox.gameObject.SetActive(false);

        BuildBar();
    }

    // The page and its scroll strip, under the tabs if there are any.
    private void PlacePage()
    {
        Kit.Fill(viewport, 0, tabsHeight, 0, 0);
        Kit.Fill(scrollLane, pageWidth - LaneWidth, tabsHeight, 0, 0);
        if (pageTabs == null) return;
        pageTabs.gameObject.SetActive(tabsHeight > 0);
        Kit.Across(pageTabs, 0, tabsHeight);
    }

    // Side Tabs: the search text, the open category's tabs, or Back + title on an opened page.
    private void BuildPageTabs()
    {
        if (pageTabs == null) return;
        string key = opened.Count > 0 ? "<" + opened.Peek().Title : query != null ? "?" + query : browsing ? TabsKey : "";
        if (key == tabsKey)
        {
            if (opened.Count == 0 && browsing) MarkTab();
            return;
        }
        tabsKey = key;
        tabs.Clear();
        Clear(pageTabs);
        tabsHeight = 0;
        pageTabs.gameObject.SetActive(true);           // text can only be measured while it's showing
        if (opened.Count > 0)
        {
            BuildBack(pageTabs, pageWidth);
            tabsHeight = Style.Bar;
        }
        else if (query != null)
        {
            BuildPageSearch();
            tabsHeight = Style.Bar;
        }
        else if (browsing && category.Tabs.Count(t => t.Shown) > 1)
        {
            int lines = BuildTabs(pageTabs, pageWidth);
            tabsHeight = lines == 1 ? Style.Bar : lines * TabLine;
        }
        PlacePage();
    }

    // What was typed (tap it to type again), and Clear once there's something. The Search line of the strip closes it.
    private void BuildPageSearch()
    {
        const float clearWidth = 70f;
        bool empty = query.Length == 0;
        float right = empty ? 0 : clearWidth;
        Image field = Kit.Button("Query", pageTabs, Style.Over(Style.Rail), AskSearch);
        Kit.Fill(field.rectTransform, 0, 0, right, 0);
        var text = Kit.Label("Text", field.transform, empty ? "Type the name of an option" : query, Style.TextSize, empty ? Style.Muted : Style.Text);
        Kit.Fill(text.rectTransform, Style.Pad, 0, 4f, 0);
        Kit.Fit(text, Style.TextSize, pageWidth - right - Style.Pad - 4f, Style.Bar);
        if (empty) return;

        Image clear = Kit.Button("Clear", pageTabs, Style.Over(Style.Rail), () => { Search(""); AskSearch(); });
        Kit.TopRight(clear.rectTransform, 0, 0, clearWidth, Style.Bar);
        var clearText = Kit.Label("Text", clear.transform, "Clear", Style.SmallSize, Style.Accent, TextAlignmentOptions.Center);
        Kit.Fill(clearText.rectTransform);
        Kit.Fit(clearText, Style.SmallSize, clearWidth - 4f, Style.Bar);
    }

    // The last line of the strip. It's not one of the categories, it only opens the search.
    private readonly Category searchLine = new("Search");
    private int StripLines => categories.Count + 1;

    // All of them fit on the screen, with some room left to drag the strip up and down: on short ones they're less tall.
    private float StripRow => Mathf.Clamp((safe.height / scale - PillEdge * 2) / StripLines, 24f, 36f);

    private void BuildStrip()
    {
        if (strip == null) return;
        float height = StripRow, y = -height;
        foreach (Category c in categories.Append(searchLine))
        {
            Category to = c;
            bool current = c == searchLine ? query != null : browsing && c == category;
            y += height;
            if (!LineChanged(c, current)) continue;
            Image item = Kit.Button(c.Name, strip, current ? Style.Control : Color.clear, () => { if (!movedPill) TapCategory(to); });
            var name = Kit.Label("Text", item.transform, c.Name, Style.TextSize, Style.Text);
            PlaceCategory(item, name, y, height, StripWidth, Style.Rounded ? 15f : 12f, current);
            lines[c] = (item, current);
        }
    }

    // The categories that are drawn. Only the ones that become or stop being the open one are drawn again.
    private readonly Dictionary<Category, (Image item, bool current)> lines = new();

    private bool LineChanged(Category c, bool current)
    {
        if (!lines.TryGetValue(c, out var line)) return true;
        if (line.current == current) return false;
        line.item.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(line.item.gameObject);
        return true;
    }

    // One line of the rail or strip. Rounded: a little in from the edges, with a short mark, so its round corners show.
    private static void PlaceCategory(Image item, TextMeshProUGUI name, float y, float height, float width, float pad, bool current)
    {
        float edge = Style.Rounded ? 5f : 0f, end = Style.Rounded ? 2f : 4f, between = Style.Rounded ? 1f : 0f;
        Kit.Across(item.rectTransform, y + between, height - between * 2, edge, edge);
        Kit.Fill(name.rectTransform, pad - edge, 0, end, 0);
        Kit.Fit(name, Style.TextSize, width - pad - edge - end, height);
        if (!current) return;
        Image mark = Kit.Box("Current", item.transform, Style.Accent);
        Kit.Round(mark, 1.5f);
        if (Style.Rounded) Kit.TopLeft(mark.rectTransform, 2.5f, height * 0.25f, 3f, height * 0.5f - between * 2);
        else Kit.TopLeft(mark.rectTransform, 0, 0, 3f, height);
    }

    private void TapCategory(Category to)
    {
        if (to == searchLine) { TapSearch(); return; }
        if (!browsing || to != category || opened.Count > 0) { Choose(to, TabIndex(to)); return; }
        RememberScroll();
        browsing = false;
        BuildBar();
    }

    // Opens the search and asks what for, or closes it.
    private void TapSearch()
    {
        RememberScroll();
        if (query == null || opened.Count > 0) { Search(query); AskSearch(); return; }
        Platform.StopText();
        query = null;
        BuildBar();
    }

    // The page needs room on one side of the strip. When neither has enough (a small screen, with the strip in the
    // middle), the strip moves over.
    private float MakeRoomForPage(float x, Rect free)
    {
        float needs = pageWidth + PillGap, left = x - free.x, right = free.xMax - x;
        if (Mathf.Max(left, right) >= needs - 0.5f) return x;
        return left > right ? Mathf.Min(free.x + needs, free.xMax) : Mathf.Max(free.xMax - needs, free.x);
    }

    private bool BodyShown => body != null && body.gameObject.activeSelf;

    // As tall as what's in it, up to a bit more than half the screen (or as tall as the strip).
    private void SizeBody(float height)
    {
        Rect free = PillRoom;
        float x = panel.anchoredPosition.x, y, most = screen.y / scale * 0.62f * Style.Share;
        wanted = height;
        if (side)
        {
            float bottom = free.yMax + stripHeight;
            bodyHeight = Mathf.Min(height, Mathf.Min(Mathf.Max(most, stripHeight), bottom - free.y));
            y = Mathf.Min(pillTop, bottom - bodyHeight);                            // level with the strip, higher if the screen ends first
            x += x - free.x > free.xMax - x ? -PillGap - pageWidth : StripWidth + PillGap;
        }
        else
        {
            float above = pillTop - free.y - PillGap, below = free.yMax - pillTop - PillGap;
            upward = above > below;
            bodyHeight = Mathf.Min(height, Mathf.Min(upward ? above : below, most));
            y = upward ? pillTop - PillGap - bodyHeight : pillTop + Style.Bar + PillGap;
        }
        bodyAt = new Rect(x, y, pageWidth, bodyHeight);
        body.gameObject.SetActive(height > 0);
        PlaceInPanel(body, bodyAt);
        if (messageBox != null && messageBox.gameObject.activeSelf) PlaceSmallMessage(messageBox.rectTransform.sizeDelta.y);
    }

    private void PlaceInPanel(RectTransform rt, Rect at) => Kit.TopLeft(rt, at.x - panel.anchoredPosition.x, at.y - pillTop, at.width, at.height);

    // Past the results. Beside the strip it's where the page goes, under the page, or over its bottom if it's too long.
    private void PlaceSmallMessage(float height)
    {
        float y;
        if (side)
        {
            float under = bodyAt.yMax + PillGap, bottom = (screen.y - safe.y) / scale;
            y = !BodyShown ? bodyAt.y : under + height <= bottom ? under : Mathf.Max(bodyAt.y, bodyAt.yMax - height);
        }
        else
        {
            float results = BodyShown ? bodyHeight + PillGap : 0;
            y = upward ? Mathf.Max(pillTop - PillGap - results - height, 0) : Mathf.Min(pillTop + Style.Bar + PillGap + results, screen.y / scale - height);
        }
        PlaceInPanel(messageBox.rectTransform, new Rect(bodyAt.x, y, pageWidth, height));
    }

    // Where the top-left corner of the bar or strip may be, counted from the top-left of the screen.
    private const float PillEdge = 8f;
    private Rect PillRoom
    {
        get
        {
            // The normal menu goes all the way to the edges, unless it's a card
            bool normal = !Small && !neon && !compact;
            float edge = normal ? gap : PillEdge, left = safe.x / scale + edge, top = (normal ? 0 : (screen.y - safe.yMax) / scale) + edge, bottom = (normal ? screen.y : screen.y - safe.y) / scale;
            return Rect.MinMaxRect(left, top, Mathf.Max(left, safe.xMax / scale - edge - MoveSize.x), Mathf.Max(top, bottom - edge - MoveSize.y));
        }
    }

    private void PlacePill(Vector2 at)
    {
        Rect free = PillRoom;
        at = new Vector2(Mathf.Clamp(at.x, free.x, free.xMax), Mathf.Clamp(at.y, free.y, free.yMax));
        if (side) at.x = MakeRoomForPage(at.x, free);
        pillTop = at.y;
        // At the right edge the normal menu runs on behind the notch or rounded corner there
        float behind = !Small && !neon && !compact && !Style.Rounded && at.x > free.xMax - 0.5f ? (screen.x - safe.xMax) / scale : 0;
        Kit.TopLeft(panel, at.x, at.y, MoveSize.x + behind, MoveSize.y);
        if (body != null) SizeBody(wanted);
    }

    private void PlaceSaved()
    {
        Rect free = PillRoom;
        Vector2 at = SavedPlace;
        PlacePill(new Vector2(free.x + at.x * free.width, free.y + (1f - at.y) * free.height));
    }

    // Slide the bar at the top, or the strip, to move it. Its buttons still work with a tap, but not at the end of a slide.
    private void TickPill()
    {
        Platform.Pointer(out Vector2 point, out bool down, out bool held);
        Vector2 finger = FromTop(point);
        var corner = new Vector2(panel.anchoredPosition.x, pillTop);
        if (down)
        {
            movedPill = false;
            holdingPill = !pressing && HoldAt.Contains(finger);
            pressAt = point;
            pillGrab = corner - finger;
        }
        if (!holdingPill) return;

        if (held)
        {
            if ((point - pressAt).magnitude > 10f * scale) movedPill = true;
            if (movedPill) PlacePill(finger + pillGrab);
            return;
        }

        holdingPill = false;
        if (movedPill) SavePlace(corner);
    }

    private void SavePlace(Vector2 corner)
    {
        Rect free = PillRoom;
        Vector2 before = SavedPlace;        // stays where it can't move, for when it's smaller
        SavedPlace = new Vector2(free.width > 0.5f ? (corner.x - free.x) / free.width : before.x, free.height > 0.5f ? 1f - (corner.y - free.y) / free.height : before.y);
    }

    // Two fingers on the menu make it bigger or smaller. While they're down it's only stretched, and it's
    // laid out again in its new size once one is lifted.
    internal const float Smallest = 0.45f, Biggest = 1.14f;
    private readonly Pinch resize = new();
    private Func<Fingers.Touch, bool> onIt;
    private bool resizing;
    private float newSize;
    private Vector2 grip;        // from the menu's corner to the middle of the fingers, in pixels

    private void TickResize()
    {
        float change = resize.Look(Platform.Touches, onIt ??= touch => IsOpen && !ShowsUpdate && OnIt(touch.At), -1, Time.unscaledTime, 12f * scale);
        if (!IsOpen)
        {
            if (resizing) Platform.SizeFactor = newSize;        // closed with the fingers still on it
            resizing = false;
            return;
        }
        if (!resize.Active)
        {
            if (resizing) Resized();
            return;
        }
        if (!resizing)
        {
            resizing = true;
            newSize = Platform.SizeFactor;
            grip = resize.Middle - new Vector2(panel.anchoredPosition.x * scale, screen.y - pillTop * scale);
            holdingPill = gripping = false;
            Platform.StopText();
            // What the fingers landed on isn't tapped, scrolled or slid any more
            var touchable = panel.gameObject.AddComponent<CanvasGroup>();
            touchable.interactable = touchable.blocksRaycasts = false;
            scroll.enabled = false;
        }
        newSize = Mathf.Clamp(newSize / change, Smallest, Biggest);
        float bigger = Bigger;
        panel.localScale = new Vector3(bigger, bigger, 1f);
        Vector2 corner = resize.Middle - grip * bigger;
        if (!Small)
        {
            // A window doesn't get as much taller as it gets wider: it already shows the size it's going to have
            float then = PickScale(newSize);
            Vector2 size = WindowSize(then, newSize) * then;
            panel.sizeDelta = size / (bigger * scale);
            corner = new Vector2(Mathf.Clamp(corner.x, safe.x, Mathf.Max(safe.x, safe.xMax - size.x)), Mathf.Clamp(corner.y, Mathf.Min(size.y, screen.y), screen.y));
        }
        panel.anchoredPosition = new Vector2(corner.x, corner.y - screen.y) / scale;
    }

    // How much wider it's going to be. A bigger one isn't as many dp wide, because it has to fit.
    private float Bigger
    {
        get
        {
            float then = PickScale(newSize);
            return then / scale * (!Small ? WindowSize(then, newSize).x / window.x : pill ? PillWidth(then) / PillWidth(scale) : 1f);
        }
    }

    private void Resized()
    {
        Vector2 corner = new Vector2(panel.anchoredPosition.x, -panel.anchoredPosition.y) * scale;
        resizing = false;
        movedPill = true;
        Platform.SizeFactor = newSize;
        BuildAll();
        PlacePill(corner / scale);
        SavePlace(new Vector2(panel.anchoredPosition.x, pillTop));
    }

    // On the menu itself. A slider already moves with the first finger, so that doesn't count.
    private bool OnIt(Vector2 point)
    {
        Vector2 at = FromTop(point);
        if (!Small ? !new Rect(HoldAt.position, window).Contains(at) : !HoldAt.Contains(at) && !(BodyShown && bodyAt.Contains(at))) return false;
        float down = at.y - PageTop;
        if (!Small && at.x < HoldAt.x + PageLeft) return true;
        if (down < 0 || down > PageHeight || (Small && !(BodyShown && bodyAt.Contains(at)))) return true;
        down += content.anchoredPosition.y;
        return !rows.Exists(r => r.IsSlider && down >= r.Top && down <= r.Top + r.Height);
    }

    // The search text, or Back + title on an opened page. Close is always at the right.
    private void BuildPillBar()
    {
        const float close = 62f, clear = 58f, edge = 4f;
        barHeight = Style.Bar;
        barTabs = ShownTabs();
        PillButton("Close", edge, close, Style.Muted, Close);
        if (opened.Count > 0)
        {
            const float back = 72f;
            PillButton("< Back", pageWidth - edge - back, back, Style.Accent, Back);
            var title = Kit.Label("Title", bar, opened.Peek().Title, Style.TextSize, Style.Text);
            Kit.Fill(title.rectTransform, edge + back + 4f, 0, close + edge * 2, 0);
            Kit.Fit(title, Style.TextSize, pageWidth - back - close - edge * 3 - 4f, Style.Bar);
            return;
        }

        bool empty = string.IsNullOrEmpty(query);
        float right = edge + close + (empty ? 0 : clear);
        if (!empty) PillButton("Clear", edge + close, clear, Style.Accent, () => { Search(""); AskSearch(); });
        Image field = PillButton("Query", right, pageWidth - right - edge, Color.clear, AskSearch);
        var text = Kit.Label("Text", field.transform, empty ? "Search" : query, Style.TextSize, empty ? Style.Muted : Style.Text);
        Kit.Fill(text.rectTransform, Style.Pad, 0, 4f, 0);
        Kit.Fit(text, Style.TextSize, pageWidth - right - edge - Style.Pad - 4f, Style.Bar - edge * 2);
    }

    private Image PillButton(string name, float right, float width, Color color, Action click)
    {
        Image button = Kit.Button(name, bar, Color.clear, () => { if (!movedPill) click(); });
        Kit.TopRight(button.rectTransform, right, 4f, width, Style.Bar - 8f);
        Kit.MakeRound(button, Style.Bar - 8f);
        if (color.a <= 0f) return button;
        var label = Kit.Label("Text", button.transform, name, Style.SmallSize, color, TextAlignmentOptions.Center);
        Kit.Fill(label.rectTransform);
        Kit.Fit(label, Style.SmallSize, width - 6f, Style.Bar - 8f);
        return button;
    }

    private static ScrollRect MakeScroll(RectTransform view, RectTransform rows)
    {
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = rows;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.decelerationRate = 0.05f;
        scroll.scrollSensitivity = 40f;
        return scroll;
    }

    private static void Clear(RectTransform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            GameObject child = parent.GetChild(i).gameObject;
            child.SetActive(false);
            UnityEngine.Object.Destroy(child);
        }
    }

    private void BuildRail()
    {
        if (neon) { MarkHead(); return; }
        if (rail == null) return;
        if (compact) { BuildList(); return; }
        if (lines.Count == 0)
        {
            Image close = Kit.Button("Close", rail, Style.Over(Style.Rail), Still(Close));
            Kit.Across(close.rectTransform, 0, Style.Bar);
            var closeText = Kit.Label("Text", close.transform, "Close", Style.TextSize, Style.Muted);
            Kit.Fill(closeText.rectTransform, Style.Pad, 0, 4f, 0);
            Kit.Fit(closeText, Style.TextSize, Style.RailWidth - Style.Pad - 4f, Style.Bar);
        }

        // All categories fit without scrolling: on short screens they shrink a little.
        float height = Mathf.Clamp((window.y - Style.Bar - (Style.Rounded ? 4f : 0f)) / categories.Count, 26f, 52f);
        float y = Style.Bar - height;
        foreach (Category c in categories)
        {
            Category to = c;
            bool current = c == category && query == null;
            y += height;
            if (!LineChanged(c, current)) continue;
            Image item = Kit.Button(c.Name, rail, current ? Style.SeeThrough ? Style.Control : Style.Rounded ? Style.Pressed : Style.Page : Style.Over(Style.Rail), () => Choose(to, TabIndex(to)));
            var name = Kit.Label("Text", item.transform, c.Name, Style.TextSize, current ? Style.Text : Style.Muted);
            PlaceCategory(item, name, y, height, Style.RailWidth, Style.Pad, current);
            lines[c] = (item, current);
        }
    }

    // The tabs of this category, or Back + title on an opened page, or the search text. Search is always at the right.
    private void BuildBar()
    {
        if (side)
        {
            barTabs = ShownTabs();
            BuildStrip();
            rebuild = true;      // the page brings its own tabs
            return;
        }
        if (bar == null) return;
        if (!pill && opened.Count == 0 && query == null && tabsKey == TabsKey) { MarkTab(); return; }
        tabsKey = null;
        tabs.Clear();
        Clear(bar);
        if (pill) { BuildPillBar(); return; }

        float searchWidth = neon || compact ? 0 : 70f;       // those have it somewhere else
        const float cancelWidth = 70f;
        SetBarHeight(Style.Bar);
        barTabs = ShownTabs();
        if (query != null && opened.Count == 0)
        {
            Image field = Kit.Button("Query", bar, Style.Over(Style.Rail), Still(AskSearch));
            Kit.Fill(field.rectTransform, 0, 0, cancelWidth, 0);
            bool empty = query.Length == 0;
            var text = Kit.Label("Text", field.transform, empty ? "Search" : query, Style.TextSize, empty ? Style.Muted : Style.Text);
            Kit.Fill(text.rectTransform, Style.Pad, 0, 4f, 0);
            Kit.Fit(text, Style.TextSize, pageWidth - cancelWidth - Style.Pad - 4f, Style.Bar);
            BarButton("Cancel", cancelWidth, () => Choose(category, TabIndex(category)));
            return;
        }

        if (opened.Count > 0)
        {
            if (searchWidth > 0) SearchButton(searchWidth);
            BuildBack(bar, pageWidth - searchWidth);
            return;
        }

        RectTransform view = Kit.Box("Tabs", bar, Style.Over(Style.Rail), true).rectTransform;
        Kit.Fill(view, 0, 0, searchWidth, 0);
        int lines = BuildTabs(view, pageWidth - searchWidth);
        SetBarHeight(lines == 1 && !compact ? Style.Bar : lines * TabLine);
        if (searchWidth > 0) SearchButton(searchWidth);
        tabsKey = TabsKey;
    }

    private void BuildBack(RectTransform into, float room)
    {
        Image back = Kit.Button("Back", into, Style.Over(Style.Rail), Still(Back));
        Kit.TopLeft(back.rectTransform, 0, 0, 72f, Style.Bar);
        var backText = Kit.Label("Text", back.transform, "< Back", Style.SmallSize, Style.Accent, TextAlignmentOptions.Center);
        Kit.Fill(backText.rectTransform);
        Kit.Fit(backText, Style.SmallSize, 68f, Style.Bar);
        var title = Kit.Label("Title", into, opened.Peek().Title, Style.TextSize, Style.Text);
        Kit.TopLeft(title.rectTransform, 80f, 0, room - 80f, Style.Bar);
        Kit.Fit(title, Style.TextSize, room - 80f, Style.Bar);
    }

    // Puts the category's tabs in this box. Returns how many lines they take.
    private int BuildTabs(RectTransform view, float room)
    {
        tabs.Clear();
        tabFills.Clear();
        for (int i = 0; i < category.Tabs.Count; i++)
        {
            Page tab = category.Tabs[i];
            if (!tab.Shown) continue;
            int index = i;
            Image item = Kit.Button(tab.Title, view, Style.Over(Style.Rail), Still(() => Choose(category, index)));
            if (compact) tabFills.Add(Kit.Box("Fill", item.transform, Style.DarkAccent));
            var name = Kit.Label("Text", item.transform, tab.Title, TabFits[0].size, Style.Muted, TextAlignmentOptions.Center);
            tabs.Add((item, name, index, default));
        }
        var fit = PlaceTabs(tabs, room - (compact ? ListEdge : 0), !compact);
        foreach (var (item, name, tab, place) in tabs)
        {
            name.fontSize = fit.size;
            Kit.TopLeft(item.rectTransform, place.x, place.y, place.width, place.height);
            Kit.Fill(name.rectTransform, bottom: compact ? 4f : 0);
        }
        foreach (Image pillow in tabFills)
        {
            Kit.Round(pillow, 9f);
            Kit.Fill(pillow.rectTransform, 2f, 2f, 2f, 6f);       // level with Search
        }
        tabMark = compact ? null : Kit.Box("Current", view, Style.Accent);
        if (tabMark != null) Kit.Round(tabMark, 1.5f);
        markedTab = -1;
        MarkTab();
        return fit.lines;
    }

    // The tabs that are drawn. While they're the same ones, going to another only moves the mark.
    private readonly List<(Image item, TextMeshProUGUI name, int tab, Rect place)> tabs = new();
    private readonly List<Image> tabFills = new();       // compact: behind each of them
    private string tabsKey;
    private Image tabMark;
    private int markedTab;
    private string TabsKey => category.Name + ":" + ShownTabs();

    private void MarkTab()
    {
        int current = TabIndex(category);
        if (current == markedTab) return;
        if (compact)
        {
            for (int i = 0; i < tabs.Count; i++)
            {
                Kit.Paint(tabFills[i], tabs[i].tab == current ? Style.Accent : Style.DarkAccent);
                tabs[i].name.color = Style.OnAccent;
            }
            markedTab = current;
            return;
        }
        foreach (var (item, name, tab, place) in tabs)
        {
            if (tab == markedTab) name.color = Style.Muted;
            if (tab != current) continue;
            name.color = Style.Text;
            float edge = Style.Rounded ? 8f : 0f;       // clear of the corners
            Kit.TopLeft(tabMark.rectTransform, place.x + edge, place.y + place.height - 3f - edge / 4f, place.width - edge * 2, 3f);
        }
        markedTab = current;
    }

    // Every tab is on the screen at once, so nothing needs sliding. On one line if they fit, with slightly smaller
    // text if that's enough, otherwise on more lines. The tabs of a line share its whole width.
    private const float TabLine = 36f, TabPad = 14f;
    private static readonly (int lines, float size)[] TabSizes = { (1, 14f), (1, 13f), (2, 14f), (2, 13f), (3, 13f), (3, 12f), (4, 12f) };
    private static (int lines, float size)[] TabFits => TabSizes.Select(t => (t.lines, t.size * Platform.TextFactor)).ToArray();

    private static (int lines, float size) PlaceTabs(List<(Image item, TextMeshProUGUI name, int tab, Rect place)> tabs, float room, bool wide = true)
    {
        float[] text = tabs.Select(t => Kit.TextWidth(t.name)).ToArray();
        var fits = TabFits;
        foreach (var fit in fits)
        {
            float[] widths = text.Select(w => w * fit.size / fits[0].size + TabPad).ToArray();
            List<int> lines = SplitTabs(widths, room);
            if (lines.Count > fit.lines && fit != fits[^1]) continue;

            // Even the lines out, so the last one isn't left with a single tab.
            for (float narrower = room - 4f; narrower > widths.Max(); narrower -= 4f)
            {
                List<int> evener = SplitTabs(widths, narrower);
                if (evener.Count > lines.Count) break;
                lines = evener;
            }

            float height = lines.Count == 1 && wide ? Style.Bar : TabLine;
            int first = 0;
            for (int line = 0; line < lines.Count; line++)
            {
                float spare = (room - widths.Skip(first).Take(lines[line]).Sum()) / lines[line], x = 0;
                if (!wide) spare = Mathf.Min(spare, 6f);
                for (int i = first; i < first + lines[line]; i++)
                {
                    var (item, name, tab, _) = tabs[i];
                    tabs[i] = (item, name, tab, new Rect(x, line * height, widths[i] + spare, height));
                    x += widths[i] + spare;
                }
                first += lines[line];
            }
            return (lines.Count, fit.size);
        }
        return fits[0];
    }

    // How many tabs go on each line when a line may be this wide.
    private static List<int> SplitTabs(float[] widths, float room)
    {
        var lines = new List<int>();
        float used = 0;
        foreach (float width in widths)
        {
            if (lines.Count == 0 || used + width > room) { lines.Add(0); used = 0; }
            lines[^1]++;
            used += width;
        }
        return lines;
    }

    private void SetBarHeight(float height)
    {
        barHeight = height;
        Kit.Across(bar, headHeight, height, PageLeft, 0);
        Kit.Fill(viewport, PageLeft, headHeight + height, 0, 0);
        scrollLane.anchorMin = new Vector2(1, 0);
        scrollLane.anchorMax = Vector2.one;
        scrollLane.pivot = new Vector2(1, 0.5f);
        scrollLane.offsetMin = new Vector2(-LaneWidth, 0);
        scrollLane.offsetMax = new Vector2(0, -headHeight - height);
    }

    // Some tabs come and go with a setting, so the bar is made again when this changes.
    private string ShownTabs() => string.Join(",", category.Tabs.Where(t => t.Shown).Select(t => t.Title));

    private void SearchButton(float width) => BarButton("Search", width, () => { Search(""); BuildRail(); AskSearch(); });

    private void BarButton(string text, float width, Action click)
    {
        Image button = Kit.Button(text, bar, Style.Over(Style.Rail), Still(click));
        Kit.TopRight(button.rectTransform, 0, 0, width, barHeight);
        var label = Kit.Label("Text", button.transform, text, Style.SmallSize, Style.Accent, TextAlignmentOptions.Center);
        Kit.Fill(label.rectTransform);
        Kit.Fit(label, Style.SmallSize, width - 4f, barHeight);
    }

    private void AskSearch() => Platform.AskText(query ?? "", 40, "Search options", Search);

    private void ShowPage()
    {
        RememberScroll();
        rebuild = layOutAgain = false;
        Page page = Current;
        string state = State(page);

        if (Small)
        {
            body.gameObject.SetActive(true);     // text can only be measured while it's showing
            BuildPageTabs();
        }
        LetGo();
        OpenPage(page);
        shown = page;
        shownState = state;

        // What's on the screen now, the rest of a long page over the next frames, so opening one doesn't make the game stutter.
        float top = scrollOf.TryGetValue(page, out float saved) ? saved : 0;
        waiting = RowsOf(page);
        builtTo = 0;
        line = default;
        // A slow phone may need another frame or two for the rest of the screen, except when the page has to open further down.
        fillTo = top + PageMost;
        BuildRows(fillTo, top > 0 ? float.MaxValue : 40f, 0);
        if (waiting != null) foreach (var views in spare.Values) foreach (RowView view in views) view.Show(false);      // they'd lie under the new ones
        if (Small) SizeBody(Wants);
        content.anchoredPosition = new Vector2(0, Mathf.Clamp(top, 0, Mathf.Max(0, content.sizeDelta.y - PageHeight)));
        scroll.velocity = Vector2.zero;
    }

    // Tabs stay, hidden, and so do the last few other pages, so going back to one doesn't make all of it again. What a
    // page shows is still worked out every time; rows that look the same are used again for it, and only the others are made.
    private const int KeepPages = 12;
    private sealed class Kept { internal Page Page; internal RectTransform Content; internal List<RowView> Rows; }
    private readonly List<Kept> kept = new();       // the newest last
    private Kept open;
    private readonly Dictionary<(RowKind, string, string), Queue<RowView>> spare = new();     // rows of the open page without a use yet

    private void OpenPage(Page page)
    {
        foreach (var views in spare.Values) rows.AddRange(views);
        spare.Clear();
        waiting = null;
        if (open == null || open.Page != page)
        {
            RectTransform place = open == null ? content : null;
            if (open != null)
            {
                // Only what was on the screen comes back at once, the rest a part at a time.
                float top = content.anchoredPosition.y, bottom = top + PageMost;
                content.gameObject.SetActive(false);
                foreach (RowView row in rows)
                {
                    row.Drop();
                    if (row.Top > bottom || row.Top + row.Height < top) row.Show(false);
                }
            }
            if (making != null && making.Page == page) KeepMade();
            open = kept.Find(k => k.Page == page);
            if (open != null)
            {
                kept.Remove(open);
                if (place != null)
                {
                    place.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(place.gameObject);
                }
            }
            else
            {
                if (place == null)
                {
                    place = Kit.Rect("Rows", viewport);
                    Kit.Across(place, 0, 10f);
                }
                open = new Kept { Page = page, Content = place, Rows = new List<RowView>() };
            }
            kept.Add(open);
            if (kept.Count(k => !IsTab(k.Page)) > KeepPages)
            {
                Kept oldest = kept.Find(k => !IsTab(k.Page));
                UnityEngine.Object.Destroy(oldest.Content.gameObject);
                kept.Remove(oldest);
            }
            content = open.Content;
            content.gameObject.SetActive(true);
            scroll.content = content;
            rows = open.Rows;
        }

        foreach (RowView row in rows)
        {
            row.Drop();
            var key = (row.Row.Kind, row.Row.Label, row.Row.Note);
            if (!spare.TryGetValue(key, out var views)) spare[key] = views = new Queue<RowView>();
            views.Enqueue(row);
        }
        rows.Clear();
        Theme.Changed();
    }

    private bool IsTab(Page page) => categories.Any(c => c.Tabs.Contains(page));

    // ---- tabs that are made before they're opened ------------------------------------------------------------

    private Queue<Page> ahead;           // the ones still to do, null before the first
    private Kept making;
    private List<Row> makingRows;
    private float makingTo;
    private Line makingLine;
    private int madeAhead;
    private readonly System.Diagnostics.Stopwatch aheadTime = new();

    internal bool AllAhead => ahead != null && ahead.Count == 0 && making == null;

    // Makes hidden rows for the tabs, for about this long. Called every frame while there's nothing better to do.
    internal void MakeAhead(float milliseconds)
    {
        if (canvas == null || UpdateTo != null || Platform.Pc || (Small && !side) || AllAhead) return;
        if (IsOpen)
        {
            Platform.Pointer(out _, out _, out bool touching);
            if (touching || waiting != null || rebuild || scroll.velocity.sqrMagnitude > 1f) return;
        }
        if (ahead == null)
        {
            ahead = new Queue<Page>(categories.SelectMany(c => c.Tabs));
            madeAhead = 0;
            aheadTime.Restart();
        }

        building.Restart();
        bool again = layOutAgain;
        Theme.Prepare();
        Theme.Unseen = true;
        try
        {
            do
            {
                if (making == null)
                {
                    if (ahead.Count == 0) break;
                    Page page = ahead.Dequeue();
                    if (!page.Shown || kept.Exists(k => k.Page == page)) continue;
                    // Not in the menu itself yet: text can only be measured while it's in something that's on.
                    RectTransform place = Kit.Rect("Rows", root);
                    Kit.Across(place, 0, 10f);
                    making = new Kept { Page = page, Content = place, Rows = new List<RowView>() };
                    makingRows = RowsOf(page);
                    makingTo = 0;
                    makingLine = default;
                }
                else if (making.Rows.Count == makingRows.Count) KeepMade();
                else
                {
                    var view = new RowView(this, makingRows[making.Rows.Count], making.Content, makingTo, pageWidth);
                    view.Show(false);
                    making.Rows.Add(view);
                    makingTo = makingLine.Add(view, makingTo, pageWidth);
                    madeAhead++;
                }
            }
            while (building.Elapsed.TotalMilliseconds < milliseconds);
        }
        catch (Exception ex)
        {
            Platform.LogError($"Tabs are made when they're opened: {ex}");
            if (making != null) UnityEngine.Object.Destroy(making.Content.gameObject);
            making = null;
            ahead.Clear();
            return;
        }
        finally
        {
            Theme.Unseen = false;
            layOutAgain = again;
        }
        if (AllAhead) Platform.LogInfo($"All tabs are ready ({madeAhead} rows in {aheadTime.Elapsed.TotalSeconds:0.0} s)");
    }

    private void KeepMade()
    {
        making.Content.gameObject.SetActive(false);
        making.Content.SetParent(viewport, false);
        kept.Insert(0, making);
        making = null;
        makingRows = null;
    }

    // The compact window puts short switches beside each other, as many as fit.
    private struct Line
    {
        private float top, used;
        private bool open;

        // Places this row. Gives where the next one goes when it needs a line of its own.
        internal float Add(RowView view, float next, float width)
        {
            if (!view.Short) { open = false; return next + view.Height; }
            if (open && used + view.Width <= width)
            {
                view.MoveTo(used, top);
                used += view.Width;
                return next;
            }
            view.MoveTo(0, next);
            open = true;
            top = next;
            used = view.Width;
            return next + view.Height;
        }
    }

    private Line line;
    private List<Row> waiting;      // rows of the open page that aren't made yet, null when it's complete
    private float builtTo, fillTo;       // how far down it's made, and how far it can be seen
    private readonly System.Diagnostics.Stopwatch building = new();

    internal bool PageComplete => waiting == null;

    // How tall a small menu's page would like to be, counting the rows that are still coming.
    private float Wants => opened.Count > 0 || browsing || (side ? query != null : !string.IsNullOrWhiteSpace(query))
        ? content.sizeDelta.y + tabsHeight + (waiting != null ? (waiting.Count - rows.Count) * Style.Row : 0) : 0;

    // Makes rows for as long as this allows (in milliseconds): the ones above `down` can be seen, so those get more time.
    private void BuildRows(float down, float seen, float unseen)
    {
        building.Restart();
        while (rows.Count < waiting.Count)
        {
            Row row = waiting[rows.Count];
            bool near = builtTo < down;
            RowView view = spare.TryGetValue((row.Kind, row.Label, row.Note), out var views) && views.Count > 0 && views.Peek().Fits(row) ? views.Peek() : null;
            if (!(view != null && view.IsOn) && building.Elapsed.TotalMilliseconds >= (near ? seen : unseen)) break;     // one that's still there only has to move
            if (view != null)
            {
                views.Dequeue();
                bool again = layOutAgain;
                if (!view.Use(row, builtTo, near || !view.IsOn)) { view.Destroy(); view = null; }
                layOutAgain = again;
            }
            view ??= new RowView(this, row, content, builtTo, pageWidth);
            rows.Add(view);
            builtTo = line.Add(view, builtTo, pageWidth);
        }
        if (rows.Count == waiting.Count)
        {
            waiting = null;
            foreach (var views in spare.Values) foreach (RowView view in views) view.Destroy();
            spare.Clear();
            Theme.Changed();
        }
        content.sizeDelta = new Vector2(0, builtTo + (Small ? 8f : 24f));     // room under the last row
    }

    // Only the rows on the screen and a screen around it. The others catch up when they get near.
    private void RefreshRows()
    {
        float height = PageHeight, top = content.anchoredPosition.y - height, bottom = top + height * 3f;
        foreach (RowView row in rows)
            if (row.Top < bottom && row.Top + row.Height > top) row.Refresh();
    }

    private float PageHeight => Small ? bodyHeight - tabsHeight : window.y - headHeight - barHeight;
    private float PageMost => Small ? Mathf.Max(screen.y / scale * 0.62f, stripHeight) : PageHeight;       // as tall as it can get
    private float PageTop => Small ? bodyAt.y + tabsHeight : pillTop + headHeight + barHeight;     // from the top of the screen

    private void RememberScroll()
    {
        if (shown != null && content != null) scrollOf[shown] = content.anchoredPosition.y;
    }

    // The bar at the right edge shows how far down the page you are, and can be dragged. The strip that takes the
    // touch is wider than the bar so a finger can hit it.
    private const float LaneWidth = 20f, MarkWidth = 5f;
    private static float MarkEdge => Style.Rounded ? 4f : 2f;       // from the right
    private static float MarkEnd => Style.Rounded ? 7f : 0f;        // from the top and bottom, clear of the round corners

    private void MakeScrollMark()
    {
        Image mark = Kit.Box("ScrollMark", scrollLane, Style.Control);
        Kit.Round(mark, MarkWidth / 2f);
        scrollMark = mark.rectTransform;
        Kit.TopRight(scrollMark, MarkEdge, 0, MarkWidth, 40f);
    }

    private bool gripping;
    private float gripAt;   // where on the bar it was grabbed

    private void TickScrollBar()
    {
        float total = content.sizeDelta.y, height = PageHeight;
        bool needed = total > height + 1f;
        if (scrollLane.gameObject.activeSelf != needed) scrollLane.gameObject.SetActive(needed);
        if (!needed) { gripping = false; return; }
        float room = height - MarkEnd * 2, size = Mathf.Max(28f, room * height / total);
        float at = MarkEnd + Mathf.Clamp01(content.anchoredPosition.y / (total - height)) * (room - size);

        Platform.Pointer(out Vector2 point, out bool down, out bool held);
        float finger = (screen.y - point.y) / scale - PageTop;
        if (down && finger >= 0 && LanePixels().Contains(point))
        {
            gripping = true;
            gripAt = finger >= at && finger <= at + size ? finger - at : size / 2f;   // off the bar: it jumps to the finger
            scrollMark.GetComponent<Image>().color = Style.Muted;
        }
        else if (gripping && !held)
        {
            gripping = false;
            scrollMark.GetComponent<Image>().color = Style.Control;
        }
        if (gripping)
        {
            at = Mathf.Clamp(finger - gripAt, MarkEnd, MarkEnd + room - size);
            scroll.velocity = Vector2.zero;
            content.anchoredPosition = new Vector2(0, (at - MarkEnd) / (room - size) * (total - height));
        }

        scrollMark.sizeDelta = new Vector2(MarkWidth, size);
        scrollMark.anchoredPosition = new Vector2(-MarkEdge, -at);
    }

    private Rect LanePixels()
    {
        if (Small)
        {
            return new Rect((bodyAt.xMax - LaneWidth) * scale, screen.y - (PageTop + PageHeight) * scale, LaneWidth * scale, PageHeight * scale);
        }
        float right = (panel.anchoredPosition.x + window.x) * scale;
        return new Rect(right - LaneWidth * scale, screen.y - (PageTop + PageHeight) * scale, LaneWidth * scale, PageHeight * scale);
    }

    // ---- floating button -------------------------------------------------------------------------------------

    private float FloatSize => 56f * look.button;

    private void BuildFloating()
    {
        Image back = Kit.Box("OpenButton", root, new Color(Style.SolidRail.r, Style.SolidRail.g, Style.SolidRail.b, 0.88f), true);      // if it's over an open page, that mustn't get the tap too
        floating = back.rectTransform;
        floating.anchorMin = floating.anchorMax = floating.pivot = Vector2.zero;
        floating.sizeDelta = new Vector2(FloatSize, FloatSize);
        Sprite logo = Kit.Logo();
        if (logo != null)
        {
            back.sprite = logo;
            back.color = new Color(1f, 1f, 1f, Style.LogoAlpha);
        }
        else
        {
            Kit.Round(back, Style.ButtonRadius);
            var label = Kit.Label("Text", floating, "Hydralum", Style.SmallSize, Style.Text, TextAlignmentOptions.Center);
            Kit.Fill(label.rectTransform);
            Kit.Fit(label, Style.SmallSize, FloatSize - 8f, FloatSize);
        }

        PlaceFloating(FloatHome);
    }

    // Where it was left. Kept as 0..1 of the free space, so it survives a different screen size.
    private Vector2 FloatHome => new Vector2(Platform.FloatingPlace.x * FreeX, Platform.FloatingPlace.y * FreeY);

    // The button closes the menu too, so it stays while that's open. If the menu would be under it, it steps aside to the
    // nearest free spot. Nothing is saved, so it goes back once there's room.
    private bool noRoom;        // nowhere to go: hidden while the menu is open, which has a Close of its own (not Side Tabs)

    private void KeepFloatingClear()
    {
        Vector2 home = FloatHome, best = home;
        noRoom = false;
        if (IsOpen && panel != null)
        {
            // Every frame, so without anything that has to be cleaned up again
            Rect menu = Small ? FromBottom(HoldAt) : PanelPixels(), body = BodyShown ? FromBottom(bodyAt) : default;
            if (!Small) menu = new Rect(menu.position / scale, menu.size / scale);
            if (!Clear(home, menu, body))
            {
                float nearest = float.MaxValue;
                for (int i = 0; i < (BodyShown ? 8 : 4); i++)
                {
                    Rect t = i < 4 ? menu : body;
                    Vector2 at = (i % 4) switch
                    {
                        0 => new Vector2(t.x - PillGap - FloatSize, home.y),
                        1 => new Vector2(t.xMax + PillGap, home.y),
                        2 => new Vector2(home.x, t.y - PillGap - FloatSize),
                        _ => new Vector2(home.x, t.yMax + PillGap),
                    };
                    float away = (at - home).magnitude;
                    if (away < nearest && Clear(at, menu, body)) { nearest = away; best = at; }
                }
                noRoom = nearest == float.MaxValue && !side && !neon;
            }
        }
        if ((floating.anchoredPosition - best).sqrMagnitude > 0.01f) PlaceFloating(best);
    }

    // Whether the button fits on the screen there without touching the menu. An empty `body` is nowhere.
    private bool Clear(Vector2 at, Rect menu, Rect body)
    {
        if (at.x < 0 || at.y < 0 || at.x > FreeX || at.y > FreeY) return false;
        var button = new Rect(at.x, at.y, FloatSize, FloatSize);
        return !menu.Overlaps(button) && !(body.width > 0 && body.Overlaps(button));
    }

    private Rect FromBottom(Rect r) => new Rect(r.x, screen.y / scale - r.yMax, r.width, r.height);

    private float FreeX => screen.x / scale - FloatSize;
    private float FreeY => screen.y / scale - FloatSize;

    private void PlaceFloating(Vector2 at)
        => floating.anchoredPosition = new Vector2(Mathf.Clamp(at.x, 0, FreeX), Mathf.Clamp(at.y, 0, FreeY));

    // Tap to open or close, slide to move.
    private void TickFloating()
    {
        Platform.Pointer(out Vector2 point, out bool down, out bool held);
        if (down && FloatingPixels().Contains(point))
        {
            pressing = true;
            dragged = false;
            pressAt = point;
            grabOffset = floating.anchoredPosition - point / scale;
        }
        if (!pressing) return;

        if (held)
        {
            if ((point - pressAt).magnitude > 10f * scale) dragged = true;
            if (dragged) PlaceFloating(point / scale + grabOffset);
            return;
        }

        pressing = false;
        if (dragged) Platform.FloatingPlace = new Vector2(floating.anchoredPosition.x / FreeX, floating.anchoredPosition.y / FreeY);
        else if (IsOpen) Close();
        else Open();
    }

    private Rect FloatingPixels()
    {
        Vector2 at = floating.anchoredPosition;
        return new Rect(at.x * scale, at.y * scale, FloatSize * scale, FloatSize * scale);
    }

    private Rect PanelPixels()
    {
        return new Rect(panel.anchoredPosition.x * scale, screen.y - (pillTop + window.y) * scale, panel.sizeDelta.x * scale, window.y * scale);
    }

    // ---- touch input -----------------------------------------------------------------------------------------

    // Unity UI needs an active EventSystem. The menu brings its own and only switches it on while it's open, so
    // whatever the game uses is untouched the rest of the time.
    private float nextEventsLook;

    private void KeepInputOurs()
    {
        if (events == null)
        {
            var go = new GameObject("HydralumMenuInput");
            go.SetActive(false);
            Platform.KeepAlive(go);
            events = go.AddComponent<EventSystem>();
            events.sendNavigationEvents = false;
            Platform.AddInputModule(go);
        }
        if (!events.gameObject.activeSelf) events.gameObject.SetActive(true);
        if ((gameEvents == null || !gameEvents) && Time.unscaledTime >= nextEventsLook)
        {
            nextEventsLook = Time.unscaledTime + 1f;        // it goes through everything that's loaded
            gameEvents = Platform.OtherEventSystem(events);
        }
        if (gameEvents != null && gameEvents.enabled) gameEvents.enabled = false;
        // A finger moves a little during a tap: allow about 6 dp before it counts as scrolling.
        events.pixelDragThreshold = Mathf.Max(8, Mathf.RoundToInt(6f * scale));
        if (EventSystem.current != events) EventSystem.current = events;
    }
}
