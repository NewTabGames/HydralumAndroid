package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;
import static org.robolectric.Shadows.shadowOf;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.Dialog;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.os.Looper;
import android.view.View;
import android.view.ViewGroup;
import android.widget.EditText;
import android.widget.TextView;

import org.junit.*;
import org.junit.runner.RunWith;
import org.robolectric.*;
import org.robolectric.annotation.*;
import org.robolectric.shadows.*;

import java.io.*;
import java.nio.file.Files;

@RunWith(RobolectricTestRunner.class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = 34, qualifiers = "w891dp-h411dp-land-xhdpi")
public class FilesDialogTest {
    private Activity activity;
    private File bepInEx;
    private Dialog screen;

    @Before public void start() throws Exception {
        activity = Robolectric.buildActivity(Activity.class).setup().get();
        bepInEx = new File(android.os.Environment.getExternalStorageDirectory(), "Hydralum/" + SetupActivity.GAME + "/BepInEx");
        put("config/Hydra/default.json", "{\n  \"a\": true\n}");
        put("config/Hydra/last_config.txt", "default");
        put("config/Hydra/Shapes/heart.json", "// a heart\n{ \"rows\": [ \"X X\", \" X \", ] }");
        put("config/Hydra/Blacklist/blacklist.json", "[]");
        put("config/Hydra/Blacklist/whitelist.json", "[]");
        put("config/Hydra/AntiBot/recorded.json", "[]");
        put("config/Malum/Profiles/Default.txt", "\uFEFFnoClip = True\r\nspeed = 2\r\n");
        put("config/Malum/TextLogs/chat-1.txt", "Red: hi\n");
        put("config/Hydralum/HydralumChat.token", "very-secret");
        put("config/Hydralum/Themes/Ocean.txt", "Accent=#112233\n");
        put("config/MalumMenuPlus.cfg", "[Menu]\n");
        put("LogOutput.log", "started\neyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0In0.abc-DEF_1 end\n");
    }

    @After public void end() { if (screen != null) screen.dismiss(); idle(); }

    private File put(String path, String text) throws IOException {
        File file = new File(bepInEx, path);
        file.getParentFile().mkdirs();
        Files.writeString(file.toPath(), text);
        return file;
    }
    private String text(String path) throws IOException { return Files.readString(new File(bepInEx, path).toPath()); }
    private static void idle() { shadowOf(Looper.getMainLooper()).idle(); }

    private void open(String path) {
        FilesDialog.open(activity, path.isEmpty() ? "" : bepInEx.getPath().replace('\\', '/') + "/" + path);
        idle();
        screen = ShadowDialog.getLatestDialog();
        assertTrue(screen instanceof FilesDialog && screen.isShowing());
    }
    private View all() { return screen.findViewById(android.R.id.content); }
    private static TextView find(View v, String text, boolean exact) {
        if (v instanceof TextView t && (exact ? t.getText().toString().equals(text) : t.getText().toString().contains(text))) return t;
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { TextView t = find(g.getChildAt(i), text, exact); if (t != null) return t; }
        return null;
    }
    private void has(String... all) { for (String s : all) assertNotNull("missing: " + s, find(all(), s, false)); }
    private void not(String... all) { for (String s : all) assertNull("shouldn't be there: " + s, find(all(), s, false)); }
    private void tap(String s) {
        View v = find(all(), s, true);
        assertNotNull("missing: " + s, v);
        while (!v.hasOnClickListeners()) v = (View) v.getParent();
        v.performClick();
        idle();
    }
    private EditText box() { return box(all()); }
    private static EditText box(View v) {
        if (v instanceof EditText e) return e;
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { EditText e = box(g.getChildAt(i)); if (e != null) return e; }
        return null;
    }
    private AlertDialog question() { return ShadowAlertDialog.getLatestAlertDialog(); }
    private void answer(int button) { question().getButton(button).performClick(); idle(); }

    private void shot(String name) throws IOException {
        idle();
        View v = screen.getWindow().getDecorView();
        assertTrue("no size", v.getWidth() > 200);
        Bitmap b = Bitmap.createBitmap(v.getWidth(), v.getHeight(), Bitmap.Config.ARGB_8888);
        v.draw(new Canvas(b));
        File dir = new File(System.getProperty("shots")); dir.mkdirs();
        try (OutputStream out = new FileOutputStream(new File(dir, name + ".png"))) { b.compress(Bitmap.CompressFormat.PNG, 100, out); }
        fits(v, v.getWidth());
    }
    // Nothing cut off, nothing past the side
    private void fits(View v, int width) {
        if (v instanceof TextView t && t.getLayout() != null && !(t instanceof EditText)) {
            int[] at = new int[2]; t.getLocationInWindow(at);
            assertTrue("past the side: " + t.getText(), at[0] >= 0 && at[0] + t.getWidth() <= width);
            assertTrue("cut off: " + t.getText(), t.getLayout().getHeight() + t.getPaddingTop() + t.getPaddingBottom() <= t.getHeight());
        }
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) fits(g.getChildAt(i), width);
    }

    @Test public void listsEveryKind() throws Exception {
        open("");
        for (MenuFiles.Group group : MenuFiles.groups()) has(group.label);
        has("heart");
        shot("f1-shapes");
        tap("Outfits"); has("Nothing here yet."); not("heart");
        tap("Configs"); has("default"); not("last_config");
        tap("Blacklist"); has("Blacklist", "Whitelist", "Recorded players");
        tap("Settings"); has("Malum");
        for (MenuFiles.Group group : MenuFiles.groups()) { tap(group.label); not("HydralumChat", ".token", "very-secret"); }
        screen.onBackPressed();
        assertFalse(screen.isShowing());
    }

    @Test public void theMenusButtonsOpenTheRightPlace() throws Exception {
        String[][] all = {{"config/Hydra/", "default"}, {"config/Hydra/Shapes", "heart"}, {"config/Hydra/Blacklist", "Recorded players"},
                {"config/Malum/Profiles", "Default"}, {"config/Malum/TextLogs", "chat-1"}, {"config/Hydralum/Themes", "Ocean"}, {"config/Malum/Outfits", "Nothing here yet."}};
        for (String[] one : all) { open(one[0].replaceAll("/$", "")); has(one[1]); screen.dismiss(); idle(); }
        open("config"); has("heart"); screen.dismiss(); idle();
        open("config/MalumMenuPlus.cfg"); assertEquals("[Menu]\n", box().getText().toString()); screen.dismiss(); idle();
        open("config/Hydra/Shapes/heart.json"); has("Rename", "Delete");
    }

    @Test public void editsAndTellsTheGame() throws Exception {
        open("config/Malum/Profiles/Default.txt");
        assertEquals("noClip = True\nspeed = 2\n", box().getText().toString());
        not("Rename", "Delete");
        box().setText("noClip = False\nspeed = 2\n");
        shot("f2-edit");
        tap("Save");
        assertEquals("\uFEFFnoClip = False\r\nspeed = 2\r\n", text("config/Malum/Profiles/Default.txt"));
        assertEquals("Malum/Profiles/Default.txt\n", text("config/Hydralum/edited-files.tmp"));
        assertFalse(new File(bepInEx, "config/Malum/Profiles/Default.txt.tmp").exists());
        tap("< Back");
        has("Default.txt");
    }

    @Test public void unsavedChangesAreAskedAbout() throws Exception {
        open("config/Hydralum/Themes/Ocean.txt");
        box().setText("Accent=#445566\n");
        screen.onBackPressed();
        idle();
        assertEquals("Save your changes?", shadowOf(question()).getMessage());
        answer(AlertDialog.BUTTON_NEUTRAL);
        assertNotNull(box());
        screen.onBackPressed(); idle(); answer(AlertDialog.BUTTON_NEGATIVE);
        assertNull(box());
        assertEquals("Accent=#112233\n", text("config/Hydralum/Themes/Ocean.txt"));
        tap("Ocean"); box().setText("Accent=#445566\n"); screen.onBackPressed(); idle(); answer(AlertDialog.BUTTON_POSITIVE);
        assertNull(box());
        assertEquals("Accent=#445566\n", text("config/Hydralum/Themes/Ocean.txt"));
    }

    @Test public void mistakesAreCaught() throws Exception {
        open("config/Hydra/default.json");
        box().setText("{\n  \"a\": true\n  \"b\": 1\n}");
        tap("Save");
        assertTrue("" + shadowOf(question()).getMessage(), shadowOf(question()).getMessage().toString().contains("line 3"));
        assertEquals("{\n  \"a\": true\n}", text("config/Hydra/default.json"));
        answer(AlertDialog.BUTTON_POSITIVE);
        assertEquals(box().getText().toString().indexOf("  \"b\""), box().getSelectionStart());
        tap("Save"); answer(AlertDialog.BUTTON_NEGATIVE);
        assertTrue(text("config/Hydra/default.json").contains("\"b\""));

        File strict = new File(bepInEx, "config/Hydra/x.json"), shape = new File(bepInEx, "config/Hydra/Shapes/x.json");
        assertEquals(0, MenuFiles.mistake(strict, "{\"a\": [1, 2.5, null, \"x\"]}"));
        assertTrue(MenuFiles.mistake(strict, "{\"a\": 1") > 0);
        assertTrue(MenuFiles.mistake(strict, "") > 0);
        assertTrue(MenuFiles.mistake(strict, "{} {}") > 0);
        assertEquals(0, MenuFiles.mistake(shape, text("config/Hydra/Shapes/heart.json")));
        assertTrue(MenuFiles.mistake(shape, "{ \"rows\": [ \"X\" ") > 0);
        assertEquals(0, MenuFiles.mistake(new File("a.txt"), "{"));
    }

    @Test public void renameAndDelete() throws Exception {
        open("config/Hydra/Shapes/heart.json");
        tap("Rename");
        box(question().getWindow().getDecorView()).setText("../my: heart");
        answer(AlertDialog.BUTTON_POSITIVE);
        assertTrue(new File(bepInEx, "config/Hydra/Shapes/my heart.json").isFile());
        assertFalse(new File(bepInEx, "config/Hydra/Shapes/heart.json").exists());
        has("my heart");
        tap("Delete");
        answer(AlertDialog.BUTTON_NEGATIVE);
        assertTrue(new File(bepInEx, "config/Hydra/Shapes/my heart.json").isFile());
        tap("Delete");
        answer(AlertDialog.BUTTON_POSITIVE);
        assertFalse(new File(bepInEx, "config/Hydra/Shapes/my heart.json").exists());
        has("Nothing here yet.");
    }

    @Test public void theLogIsOnlyShownAndHidesSignIns() throws Exception {
        open("");
        tap("Game Log"); tap("Latest log");
        assertNull(box());
        has("started", "(sign-in hidden) end"); not("eyJ", "Save", "Delete");
        tap("Copy");
        String copied = ((android.content.ClipboardManager) activity.getSystemService("clipboard")).getPrimaryClip().getItemAt(0).getText().toString();
        assertTrue(copied.contains("started") && !copied.contains("eyJ"));
        shot("f3-log");
    }

    private static GrabScrollView scroll(View v) {
        if (v instanceof GrabScrollView s) return s;
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { GrabScrollView s = scroll(g.getChildAt(i)); if (s != null) return s; }
        return null;
    }
    private void touch(GrabScrollView on, int action, float x, float y) {
        android.view.MotionEvent e = android.view.MotionEvent.obtain(1000, 1000, action, x, y, 0);
        on.dispatchTouchEvent(e);
        e.recycle();
        idle();
    }

    @Test public void theScrollBarCanBeDragged() throws Exception {
        put("config/Malum/Profiles/Long.txt", "toggle = True\n".repeat(400));
        for (int i = 0; i < 30; i++) put("config/Hydralum/Themes/T" + i + ".txt", "Accent=#112233\n");
        put("config/Malum/TextLogs/long.txt", "Red: hello there\n".repeat(40_000));
        int shots = 6;
        for (String path : new String[]{"config/Malum/Profiles/Long.txt", "config/Hydralum/Themes", "config/Malum/TextLogs/long.txt"}) {
            open(path);
            GrabScrollView s = scroll(all());
            s.scrollTo(0, 0);
            int most = s.getChildAt(0).getHeight() - s.getHeight();
            float x = s.getWidth() - 20, middle = s.barHeight() / 2, room = s.getHeight() - s.barHeight();
            assertTrue(path + " has nothing to scroll", most > 100 && room > 50);
            String before = box() == null ? null : box().getText().toString();
            touch(s, 0, x, middle);
            assertEquals("taking hold doesn't move it", 0, s.getScrollY());
            touch(s, 2, x, middle + room / 2);
            assertEquals(path, most / 2f, s.getScrollY(), most / 100f + 2);
            shot("f" + shots++ + "-scroll");
            assertEquals("drawing it doesn't pull it back", most / 2f, s.getScrollY(), most / 100f + 2);
            touch(s, 2, x - 400, middle + room / 4);        // the finger may slide off sideways
            assertEquals(path, most / 4f, s.getScrollY(), most / 100f + 2);
            touch(s, 2, x, middle + room + 500);
            assertEquals(path, most, s.getScrollY());
            touch(s, 1, x, middle + room + 500);
            touch(s, 0, x, s.getHeight() - middle);
            touch(s, 2, x, -500);
            touch(s, 1, x, -500);
            assertEquals(path, 0, s.getScrollY());
            assertTrue("still open", screen.isShowing());
            if (before != null) assertEquals(before, box().getText().toString());
            screen.dismiss(); idle();
        }
        open("config/Hydralum/Themes");
        GrabScrollView s = scroll(all());
        touch(s, 0, s.getWidth() - 20, s.getHeight() - 60);         // below the bar is still the list
        touch(s, 1, s.getWidth() - 20, s.getHeight() - 60);
        shadowOf(Looper.getMainLooper()).idleFor(java.time.Duration.ofMillis(500));
        assertNotNull("tapping a file next to the bar opens it", box());
    }

    @Test public void veryLongFilesAreOnlyShown() throws Exception {
        put("config/Malum/TextLogs/long.txt", "first\n" + "Red: hello there\n".repeat(40_000) + "last\n");
        open("config/Malum/TextLogs/long.txt");
        assertNull(box());
        has("too long to edit", "last"); not("first", "Save");
    }

    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void smallPhoneBigText() throws Exception {
        RuntimeEnvironment.setFontScale(1.5f);
        activity = Robolectric.buildActivity(Activity.class).setup().get();
        open("");
        shot("f4-small-big-text");
        tap("heart");
        shot("f5-small-big-text-edit");
    }
}
