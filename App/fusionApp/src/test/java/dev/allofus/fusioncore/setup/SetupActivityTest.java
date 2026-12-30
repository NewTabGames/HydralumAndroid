package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;
import static org.robolectric.Shadows.shadowOf;

import android.app.Application;
import android.content.Intent;
import android.content.pm.ApplicationInfo;
import android.content.pm.PackageInfo;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.os.Looper;
import android.view.View;
import android.view.ViewGroup;
import android.widget.TextView;

import org.junit.*;
import org.junit.runner.RunWith;
import org.robolectric.*;
import org.robolectric.android.controller.ActivityController;
import org.robolectric.annotation.*;
import org.robolectric.shadows.*;

import java.io.*;
import java.nio.file.Files;
import java.util.*;
import java.util.zip.*;

import dev.allofus.fusioncore.BootstrapActivity;
import dev.allofus.fusioncore.tools.Utilities;

@RunWith(RobolectricTestRunner.class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = 34, shadows = SetupActivityTest.AllFiles.class, qualifiers = "w411dp-h891dp-xhdpi")
public class SetupActivityTest {
    @Implements(android.os.Environment.class)
    public static class AllFiles extends ShadowEnvironment {
        static boolean on;
        @Implementation(minSdk = 30) protected static boolean isExternalStorageManager() { return on; }
    }

    // The real one only understands "/" in paths, so it fails on a Windows PC
    @Implements(androidx.core.content.FileProvider.class)
    public static class Share {
        @Implementation protected static android.net.Uri getUriForFile(android.content.Context c, String authority, File file) {
            var provider = c.getPackageManager().resolveContentProvider(authority, android.content.pm.PackageManager.GET_META_DATA);
            assertNotNull("no provider for " + authority, provider);
            assertTrue(provider.grantUriPermissions && provider.metaData.getInt("android.support.FILE_PROVIDER_PATHS") != 0);
            assertEquals(new File(c.getCacheDir(), "report"), file.getParentFile());
            return android.net.Uri.parse("content://" + authority + "/report/" + file.getName());
        }
    }

    private Application app;
    private ActivityController<SetupActivity> screen;
    private File bepInEx;

    @Before public void start() {
        app = RuntimeEnvironment.getApplication();
        ShadowBuild.setSupportedAbis(new String[]{"arm64-v8a"});
        ShadowBuild.setSupported64BitAbis(new String[]{"arm64-v8a"});
        ShadowBuild.setModel("Pixel 9");
        ShadowEnvironment.setExternalStorageState("mounted");
        AllFiles.on = (false);
        internet(true);
        ShadowStatFs.registerStats(android.os.Environment.getExternalStorageDirectory(), 9_000_000, 8_000_000, 8_000_000);
        bepInEx = new File(android.os.Environment.getExternalStorageDirectory(), "Hydralum/" + SetupActivity.GAME + "/BepInEx");
    }

    private void internet(boolean on) {
        android.net.ConnectivityManager net = app.getSystemService(android.net.ConnectivityManager.class);
        android.net.NetworkCapabilities can = ShadowNetworkCapabilities.newInstance();
        if (on) shadowOf(can).addCapability(android.net.NetworkCapabilities.NET_CAPABILITY_INTERNET);
        shadowOf(net).setNetworkCapabilities(net.getActiveNetwork(), can);
    }

    private PackageInfo game(String version, String abi) throws IOException {
        File apk = File.createTempFile("game", ".apk");
        try (ZipOutputStream out = new ZipOutputStream(new FileOutputStream(apk))) {
            out.putNextEntry(new ZipEntry("assets/bin/Data/data.unity3d"));
            out.write(new byte[100_000]);
            out.closeEntry();
        }
        PackageInfo info = new PackageInfo();
        info.packageName = SetupActivity.GAME;
        info.versionName = version;
        info.lastUpdateTime = 1000;
        info.applicationInfo = new ApplicationInfo();
        info.applicationInfo.packageName = SetupActivity.GAME;
        info.applicationInfo.sourceDir = apk.getPath();
        info.applicationInfo.nativeLibraryDir = "/data/app/x/lib/" + abi;
        shadowOf(app.getPackageManager()).installPackage(info);
        return info;
    }

    private SetupActivity open() throws Exception {
        screen = Robolectric.buildActivity(SetupActivity.class).setup();
        settle();
        return screen.get();
    }

    private void settle() throws Exception {
        for (int i = 0; i < 200; i++) {
            Thread.sleep(20);
            shadowOf(Looper.getMainLooper()).idle();
            if (find("Checking...") == null) return;
        }
        fail("still checking");
    }

    private void back() throws Exception { screen.pause().resume(); settle(); }

    private TextView find(String text) { return find(screen.get().findViewById(android.R.id.content), text); }
    private static TextView find(View v, String text) {
        if (v instanceof TextView t && t.getText().toString().contains(text)) return t;
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { TextView t = find(g.getChildAt(i), text); if (t != null) return t; }
        return null;
    }
    private void has(String... all) { for (String s : all) assertNotNull("missing: " + s + ", there is: " + words(screen.get().findViewById(android.R.id.content)), find(s)); }
    private static String words(View v) {
        if (v instanceof TextView t) return t.getText() + " | ";
        StringBuilder all = new StringBuilder();
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) all.append(words(g.getChildAt(i)));
        return all.toString();
    }
    private void tap(String s) { has(s); assertTrue(find(s).isEnabled()); find(s).performClick(); shadowOf(Looper.getMainLooper()).idle(); }

    private void shot(String name) throws IOException {
        View v = screen.get().getWindow().getDecorView();
        shadowOf(Looper.getMainLooper()).idle();
        Bitmap b = Bitmap.createBitmap(v.getWidth(), v.getHeight(), Bitmap.Config.ARGB_8888);
        v.draw(new Canvas(b));
        File dir = new File(System.getProperty("shots")); dir.mkdirs();
        try (OutputStream out = new FileOutputStream(new File(dir, name + ".png"))) { b.compress(Bitmap.CompressFormat.PNG, 100, out); }
        noCut(v);
        fits(name, v);
    }
    // Everything is on the screen, without scrolling and without lying over something else
    private void fits(String name, View v) {
        assertNull(name + " scrolls", first(v, android.widget.ScrollView.class));
        FitPage page = first(v, FitPage.class);
        List<android.graphics.Rect> all = new ArrayList<>();
        for (int i = 0; i < page.getChildCount(); i++) {
            View one = page.getChildAt(i);
            var at = new android.graphics.Rect(one.getLeft(), one.getTop(), one.getLeft() + (int) (one.getWidth() * one.getScaleX()), one.getTop() + (int) (one.getHeight() * one.getScaleY()));
            assertTrue(name + ": outside " + at + " of " + page.getWidth() + "x" + page.getHeight(), at.left >= 0 && at.top >= 0 && at.right <= page.getWidth() && at.bottom <= page.getHeight());
            for (var other : all) assertFalse(name + ": overlap", android.graphics.Rect.intersects(at, other));
            all.add(at);
        }
        // The trash can: on the screen, in the corner, beside everything else
        View trash = trash();
        var bin = at(trash);
        var whole = at(screen.get().findViewById(android.R.id.content));
        assertTrue(name + ": trash outside " + bin + " of " + whole, whole.contains(bin) && whole.right - bin.right <= bin.width() && whole.bottom - bin.bottom <= bin.width());
        assertFalse(name + ": trash over the page", android.graphics.Rect.intersects(bin, at(page)));
        for (String s : new String[]{"Start Among Us", "Get Among Us", "Allow File Access", "Free Up Space", "Try Again"}) {
            TextView main = find(s);
            if (main != null && main.isClickable()) assertFalse(name + ": trash over " + s, android.graphics.Rect.intersects(bin, at(main)));
        }
        System.out.println("fits " + name + " " + v.getWidth() + "x" + v.getHeight() + ": " + all.size() + " at " + page.scale());
    }
    private static android.graphics.Rect at(View v) {
        int[] p = new int[2];
        v.getLocationInWindow(p);
        return new android.graphics.Rect(p[0], p[1], p[0] + v.getWidth(), p[1] + v.getHeight());
    }
    private View trash() {
        ArrayList<View> found = new ArrayList<>();
        screen.get().getWindow().getDecorView().findViewsWithText(found, "Uninstall Hydralum", View.FIND_VIEWS_WITH_CONTENT_DESCRIPTION);
        assertEquals(1, found.size());
        return found.get(0);
    }
    private android.app.AlertDialog askToUninstall(String picture) throws Exception {
        assertTrue(trash().performClick());
        shadowOf(Looper.getMainLooper()).idle();
        var dialog = ShadowAlertDialog.getLatestAlertDialog();
        assertTrue(dialog.isShowing());
        View v = dialog.getWindow().getDecorView();
        if (picture != null) {
            Bitmap b = Bitmap.createBitmap(v.getWidth(), v.getHeight(), Bitmap.Config.ARGB_8888);
            v.draw(new Canvas(b));
            try (OutputStream out = new FileOutputStream(new File(System.getProperty("shots"), picture + ".png"))) { b.compress(Bitmap.CompressFormat.PNG, 100, out); }
        }
        noCut(v);
        return dialog;
    }
    private Intent uninstallPrompt() throws Exception {
        Intent sent = null;
        for (int i = 0; i < 200 && sent == null; i++) { Thread.sleep(20); shadowOf(Looper.getMainLooper()).idle(); sent = shadowOf(app).getNextStartedActivity(); }
        assertNotNull("no uninstall prompt", sent);
        assertEquals(Intent.ACTION_DELETE, sent.getAction());
        assertEquals("package:" + app.getPackageName(), sent.getDataString());
        assertTrue("would put the files back", screen.get().isFinishing());
        return sent;
    }
    private File used() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        File game = bepInEx.getParentFile();
        for (String f : new String[]{"Assets/bin/data", "BepInEx/interop/a.dll", "BepInEx/core/b.dll", "BepInEx/config/Malum/PlayerHistory.txt", "BepInEx/plugins/Reactor.dll", "PersistentData/settings.amogus", "../exit_info_1.txt"}) {
            File file = new File(game, f);
            file.getParentFile().mkdirs();
            Files.writeString(file.toPath(), "x");
        }
        return game;
    }
    private static List<String> files(File folder) throws IOException {
        if (!folder.exists()) return List.of();
        try (var all = Files.walk(folder.toPath())) { return all.filter(Files::isRegularFile).map(p -> folder.toPath().relativize(p).toString().replace('\\', '/')).sorted().toList(); }
    }

    @Test public void uninstallKeepsSettings() throws Exception {
        File game = used();
        askToUninstall("12-uninstall").getButton(android.app.AlertDialog.BUTTON_POSITIVE).performClick();
        uninstallPrompt();
        assertEquals(List.of("BepInEx/config/Malum/PlayerHistory.txt", "BepInEx/plugins/Reactor.dll", "PersistentData/settings.amogus"), files(game));
        open();         // installed again
        has("All 4 installed", "First start", "Reactor.dll");
    }
    @Test public void uninstallWipesEverything() throws Exception {
        File game = used(), root = game.getParentFile(), beside = new File(root.getParentFile(), "Download/photo.png");
        beside.getParentFile().mkdirs();
        Files.writeString(beside.toPath(), "x");
        var dialog = askToUninstall(null);
        TextView wipe = find(dialog.getWindow().getDecorView(), "Wipe everything");
        wipe.performClick();
        dialog.getButton(android.app.AlertDialog.BUTTON_POSITIVE).performClick();
        uninstallPrompt();
        assertFalse(root.exists());
        assertTrue(beside.exists());
    }
    @Test public void wipeLeavesOtherGames() throws Exception {
        File other = new File(used().getParentFile(), "com.other.game/save");
        other.getParentFile().mkdirs();
        Files.writeString(other.toPath(), "x");
        var dialog = askToUninstall(null);
        find(dialog.getWindow().getDecorView(), "Wipe everything").performClick();
        dialog.getButton(android.app.AlertDialog.BUTTON_POSITIVE).performClick();
        uninstallPrompt();
        assertEquals(List.of("com.other.game/save"), files(other.getParentFile().getParentFile()));
    }
    @Test public void uninstallCanBeCancelled() throws Exception {
        File game = used();
        List<String> before = files(game);
        askToUninstall(null).getButton(android.app.AlertDialog.BUTTON_NEGATIVE).performClick();
        shadowOf(Looper.getMainLooper()).idle();
        Thread.sleep(200);
        assertEquals(before, files(game));
        assertNull(shadowOf(app).getNextStartedActivity());
        assertFalse(screen.get().isFinishing());
    }
    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void uninstallWithoutFileAccess() throws Exception {
        RuntimeEnvironment.setFontScale(1.5f);
        game("2026.12.1", "arm64");
        open();
        var dialog = askToUninstall("13-uninstall-no-access");
        assertNotNull(find(dialog.getWindow().getDecorView(), "no file access"));
        assertNull(find(dialog.getWindow().getDecorView(), "Wipe everything"));
        dialog.getButton(android.app.AlertDialog.BUTTON_POSITIVE).performClick();
        uninstallPrompt();
    }
    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void uninstallSmallBigText() throws Exception { RuntimeEnvironment.setFontScale(1.5f); used(); askToUninstall("14-uninstall-small"); }

    private static <T extends View> T first(View v, Class<T> kind) {
        if (kind.isInstance(v)) return kind.cast(v);
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { T t = first(g.getChildAt(i), kind); if (t != null) return t; }
        return null;
    }
    // Every row and button there can be at the same time
    private void everything(String name) throws Exception {
        AllFiles.on = (true);
        game("2026.9.9", "arm64");
        open();
        Files.write(new File(bepInEx, "plugins/HydraMenu.dll").toPath(), ModFilesTest.dll("x", 7).bytes());
        Files.write(new File(bepInEx, "plugins/Reactor.dll").toPath(), ModFilesTest.dll("x", 8).bytes());
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Error loading [Hydra 2.3.0]: something\n");
        back();
        has("Update Among Us", "Restore Hydralum Files", "Share Report", "Edit Files", "Reactor.dll", "Start Among Us");
        shot(name);
    }
    @Test public void everythingOnAPhone() throws Exception { everything("9-all"); }
    @Test @Config(qualifiers = "w891dp-h411dp-land-xhdpi") public void everythingOnItsSide() throws Exception { everything("9-all-side"); }
    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void everythingSmallBigText() throws Exception { RuntimeEnvironment.setFontScale(1.5f); everything("9-all-small"); }
    @Test @Config(qualifiers = "w1067dp-h600dp-land-tvdpi") public void emulator() throws Exception {
        ShadowBuild.setSupportedAbis(new String[]{"x86_64", "arm64-v8a"});
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        has("First start", "Edit Files");
        assertNull(find("Takes several minutes"));
        shot("10-emulator");
    }
    @Test public void turningThePhone() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        RuntimeEnvironment.setQualifiers("w891dp-h411dp-land-xhdpi");
        screen.configurationChange(app.getResources().getConfiguration());
        shot("11-turned");
        RuntimeEnvironment.setQualifiers("w411dp-h891dp-port-xhdpi");
        screen.configurationChange(app.getResources().getConfiguration());
        shot("11-turned-back");
    }
    // No text may be cut off
    private void noCut(View v) {
        if (v instanceof TextView t && t.getLayout() != null) {
            assertTrue("cut off: " + t.getText(), t.getLayout().getHeight() + t.getPaddingTop() + t.getPaddingBottom() <= t.getHeight());
            for (int i = 0; i < t.getLineCount(); i++) assertTrue("cut off: " + t.getText(), t.getLayout().getLineMax(i) <= t.getWidth() - t.getPaddingLeft() - t.getPaddingRight() + 1);
        }
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) noCut(g.getChildAt(i));
    }

    @Test public void fromNothingToStarted() throws Exception {
        open();
        has("Not installed", "Get Among Us");
        assertFalse(bepInEx.exists());
        shot("1-no-game");
        tap("Get Among Us");
        assertEquals("market://details?id=" + SetupActivity.GAME, shadowOf(app).getNextStartedActivity().getDataString());

        game("2026.12.1", "arm64");
        back();
        has("Version 2026.12.1", "Allow File Access");
        shot("2-allow");
        tap("Allow File Access");
        assertEquals(android.provider.Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION, shadowOf(app).getNextStartedActivity().getAction());

        AllFiles.on = (true);
        back();
        has("All 4 installed", "First start", "Start Among Us");
        for (String f : new String[]{"plugins/HydraMenu.dll", "plugins/HydralumMenu.dll", "plugins/MalumMenuPlus.dll", "patchers/HydralumAndroidFixes.dll"}) assertTrue(f, new File(bepInEx, f).isFile());
        shot("3-ready");
        tap("Start Among Us");
        Intent start = shadowOf(app).getNextStartedActivity();
        assertEquals(BootstrapActivity.class.getName(), start.getComponent().getClassName());
        assertEquals(SetupActivity.GAME, start.getStringExtra(BootstrapActivity.EXTRA_TARGET_PACKAGE));
        assertTrue(screen.get().isFinishing());

        // The game died before BepInEx wrote anything
        open();
        has("It stopped before the menu loaded", "Share Report", "Start Among Us", "All 4 are in place");
        shot("4-stopped");
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Hydralum Menu ready\n");
        back();
        has("The menu loaded");
        assertNull(find("Share Report"));
        tap("Edit Files");
        assertTrue(ShadowDialog.getLatestDialog() instanceof FilesDialog);
        ShadowDialog.getLatestDialog().dismiss();
        shot("5-works");
    }

    @Test @Config(shadows = {AllFiles.class, Share.class}, instrumentedPackages = "androidx.core.content") public void theReportCanBeShared() throws Exception {
        game("2026.12.1", "arm64");
        AllFiles.on = (true);
        Files.createDirectories(bepInEx.toPath());
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Error loading [Hydra 2.3.0]: something eyJhbGciOiJIUzI1.eyJzdWIiOiIx.abc\n");
        Files.writeString(new File(bepInEx, "LogOutput.previous.log").toPath(), "the round before eyJhbGciOiJIUzI1.eyJzdWIiOiIx.abc\n");
        Files.writeString(new File(bepInEx.getParentFile().getParentFile(), "exit_info_5.txt").toPath(), "What happened: this" + "x".repeat(3 << 20) + "the end of it");
        dev.allofus.fusioncore.tools.StartLog.begin(app, "the start before");
        dev.allofus.fusioncore.tools.StartLog.failed("Unpacking", new IllegalStateException("no room"));
        dev.allofus.fusioncore.tools.StartLog.begin(app, "this start");
        dev.allofus.fusioncore.tools.StartLog.step("Opening the game");
        open();
        has("Hydra 2.3.0 didn't load");
        tap("Share Report");
        ShadowAlertDialog.getLatestAlertDialog().getButton(android.app.AlertDialog.BUTTON_POSITIVE).performClick();
        Intent sent = null;
        for (int i = 0; i < 100 && sent == null; i++) { Thread.sleep(20); shadowOf(Looper.getMainLooper()).idle(); sent = shadowOf(app).getNextStartedActivity(); }
        assertNotNull("" + shadowOf(ShadowAlertDialog.getLatestAlertDialog()).getMessage(), sent);
        Intent send = sent.getParcelableExtra(Intent.EXTRA_INTENT);
        assertEquals("content", ((android.net.Uri) send.getParcelableExtra(Intent.EXTRA_STREAM)).getScheme());
        String text = Files.readString(new File(app.getCacheDir(), "report/hydralum-report.txt").toPath());
        assertTrue(text, text.contains("Pixel 9") && text.contains(" MB memory, ") && text.contains("Error loading [Hydra 2.3.0]") && text.contains("the round before") && text.contains("What happened: this") && !text.contains("the end of it") && text.contains("this start") && text.contains(" s  Opening the game") && text.contains("the start before") && text.contains("FAILED: Unpacking") && text.contains("IllegalStateException: no room") && !text.contains("eyJ"));
    }

    @Test public void troubleIsExplained() throws Exception {
        AllFiles.on = (true);
        game("2026.9.9", "arm64");
        open();
        has("too old", "Update Among Us", "Start Among Us");
        Files.write(new File(bepInEx, "plugins/HydraMenu.dll").toPath(), ModFilesTest.dll("x", 7).bytes());
        Files.write(new File(bepInEx, "plugins/Reactor.dll").toPath(), ModFilesTest.dll("x", 8).bytes());
        back();
        has("Changed by hand: HydraMenu.dll", "Reactor.dll");
        shot("6-trouble");
        tap("Restore Hydralum Files");
        settle();
        has("Fixed HydraMenu.dll");
        game("2027.1.5", "arm64");
        back();
        has("newer than this Hydralum");
        game("2026.12.1", "arm");
        back();
        has("32-bit", "Get Among Us");
    }

    @Test public void oldGameDataIsRemovedAfterAnUpdate() throws Exception {
        AllFiles.on = (true);
        PackageInfo info = game("2026.12.1", "arm64");
        File assets = new File(bepInEx.getParentFile(), "Assets"), saves = new File(bepInEx.getParentFile(), "PersistentData/save");
        assets.mkdirs(); saves.mkdirs();
        assertTrue(new File(assets, ".fusion_copied").createNewFile());
        open();
        assertTrue(assets.exists());
        info.lastUpdateTime = System.currentTimeMillis() + 10_000;
        shadowOf(app.getPackageManager()).installPackage(info);
        back();
        assertFalse(assets.exists());
        assertTrue(saves.exists());
    }

    @Test public void noSpaceNoInternetWrongPhone() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        internet(false);
        open();
        has("Needed for the first start", "Connect to the Internet");
        ShadowStatFs.registerStats(android.os.Environment.getExternalStorageDirectory(), 9_000_000, 10, 10);
        back();
        has("Free Up Space");
        ShadowBuild.setSupported64BitAbis(new String[0]);
        back();
        has("This Phone Can't Run It");
        assertFalse(find("This Phone Can't Run It").isEnabled());
    }

    @Test @Config(sdk = 29) public void android10AsksTheOldWay() throws Exception {
        game("2026.12.1", "arm64");
        open();
        tap("Allow File Access");
        shadowOf(app).grantPermissions("android.permission.WRITE_EXTERNAL_STORAGE", "android.permission.READ_EXTERNAL_STORAGE");
        back();
        has("Start Among Us");
    }

    private void closed(long when, int reason, int status, int importance) {
        shadowOf(app.getSystemService(android.app.ActivityManager.class)).addApplicationExitInfo(ShadowActivityManager.ApplicationExitInfoBuilder.newBuilder()
                .setProcessName(app.getPackageName()).setPid(7).setTimestamp(when).setReason(reason).setStatus(status).setImportance(importance).build());
    }

    private static final int LOW = android.app.ApplicationExitInfo.REASON_LOW_MEMORY, SIGNAL = android.app.ApplicationExitInfo.REASON_SIGNALED;

    private void outOfMemory(String name) throws Exception {
        game("2026.12.1", "arm64");
        AllFiles.on = (true);
        closed(1000, LOW, 0, 100);      // long before this start
        open();
        tap("Start Among Us");
        open();
        has("It stopped before the menu loaded");
        closed(System.currentTimeMillis() + 1, LOW, 0, 100);
        back();
        has("ran out of memory", "before the menu loaded", "Share Report", "Start Among Us");
        noCut(screen.get().findViewById(android.R.id.content));
        shot(name);
    }
    @Test public void outOfMemoryIsExplained() throws Exception { outOfMemory("18-memory"); }
    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void outOfMemorySmallBigText() throws Exception { RuntimeEnvironment.setFontScale(1.5f); outOfMemory("18-memory-small"); }

    @Test public void outOfMemoryWhilePlaying() throws Exception {
        game("2026.12.1", "arm64");
        AllFiles.on = (true);
        open();
        tap("Start Among Us");
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Hydralum Menu ready\n");
        closed(System.currentTimeMillis() + 1, LOW, 0, 400);        // in the background that's normal
        open();
        has("The menu loaded");
        assertNull(find("memory"));
        closed(System.currentTimeMillis() + 2, SIGNAL, 9, 100);      // a phone that doesn't say why
        back();
        has("Later the phone ran out of memory");
        assertNull(find("Share Report"));
    }

    @Test public void crashesAreSavedOnceAndExplained() throws Exception {
        game("2026.12.1", "arm64");
        AllFiles.on = (true);
        open();
        tap("Start Among Us");
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Hydralum Menu ready\n[Error  :   Hydra] the last words eyJhbGciOiJIUzI1.eyJzdWIiOiIx.abc\n");
        long at = System.currentTimeMillis() + 1;
        closed(at, android.app.ApplicationExitInfo.REASON_CRASH_NATIVE, 11, 100);
        closed(at + 1, LOW, 0, 400);      // the app in the background
        File folder = bepInEx.getParentFile().getParentFile(), saved = new File(folder, "exit_info_" + at + ".txt");
        for (int i = 1; i <= 12; i++) Files.writeString(new File(folder, "exit_info_" + i + ".txt").toPath(), "old");
        open();
        has("Later: The game crashed.", "Share Report");
        noCut(screen.get().findViewById(android.R.id.content));
        shot("19-crashed");
        String text = Files.readString(saved.toPath());
        assertTrue(text, text.contains("What happened: The game crashed.\n") && text.contains("the last words") && !text.contains("eyJ"));
        assertEquals(10, dev.allofus.fusioncore.tools.CrashDetector.saved(folder).length);
        assertTrue(saved.setLastModified(5_000_000));
        open();
        assertEquals(5_000_000, saved.lastModified());
        tap("Start Among Us");
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Hydralum Menu ready\n");
        Thread.sleep(20);
        open();
        assertNull(find("crashed"));
        assertNull(find("Share Report"));
    }

    @Test public void failedStartSaysWhy() throws Exception {
        screen = Robolectric.buildActivity(SetupActivity.class, new Intent().putExtra(SetupActivity.EXTRA_ERROR, "No room left")).setup();
        settle();
        assertEquals("No room left", shadowOf(ShadowAlertDialog.getLatestAlertDialog()).getMessage());
    }

    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void smallPhoneBigText() throws Exception {
        RuntimeEnvironment.setFontScale(1.5f);
        game("2026.12.1", "arm64");
        open();
        shot("7-small-big-text");
    }

    @Test @Config(qualifiers = "w891dp-h411dp-land-xhdpi") public void onItsSide() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        shot("8-side");
    }

    // ---- Out of FusionCore's folder, and none of its screens -----------------------------------------

    private void installFusionCore() {
        PackageInfo info = new PackageInfo();
        info.packageName = "dev.allofus.fusioncore";
        info.applicationInfo = new ApplicationInfo();
        info.applicationInfo.packageName = info.packageName;
        shadowOf(app.getPackageManager()).installPackage(info);
    }
    // What version 1.0.0 leaves behind
    private File version1() throws Exception {
        File game = used(), old = new File(game.getParentFile().getParentFile(), "FusionCore");
        Files.writeString(new File(bepInEx, "LogOutput.log").toPath(), "Hydralum Menu ready\n");
        Files.createDirectories(new File(bepInEx, "config/Hydralum").toPath());
        assertTrue(game.getParentFile().renameTo(old));
        return new File(old, SetupActivity.GAME);
    }
    @Test public void updatingMovesTheOldFolder() throws Exception {
        File old = version1();
        open();
        has("All 4 are in place", "The menu loaded", "Start Among Us", "Reactor.dll");
        assertFalse(old.getParentFile().exists());
        assertTrue(new File(bepInEx, "config/Malum/PlayerHistory.txt").isFile() && new File(bepInEx, "../Assets/bin/data").isFile());
    }
    @Test public void updatingBesideFusionCore() throws Exception {
        File old = version1();
        installFusionCore();
        open();
        has("All 4 installed", "First start", "Start Among Us");
        assertNull(find("Reactor.dll"));
        assertTrue(new File(bepInEx, "config/Malum/PlayerHistory.txt").isFile());
        assertEquals(List.of("Assets/bin/data", "BepInEx/LogOutput.log", "BepInEx/core/b.dll", "BepInEx/interop/a.dll", "BepInEx/plugins/Reactor.dll", "PersistentData/settings.amogus"), files(old));
        View dialog = askToUninstall("15-uninstall-beside").getWindow().getDecorView();
        assertNull(find(dialog, "FusionCore"));
        assertNull(find(dialog, "other mods"));
    }
    @Test public void otherModsAreOnlyMentionedWhenThereAreSome() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        assertNull(find(askToUninstall("16-uninstall-plain").getWindow().getDecorView(), "other mods"));
        Files.write(new File(bepInEx, "plugins/Reactor.dll").toPath(), ModFilesTest.dll("x", 8).bytes());
        ShadowAlertDialog.getLatestAlertDialog().dismiss();
        back();
        assertNotNull(find(askToUninstall(null).getWindow().getDecorView(), "other mods in Hydralum's folder"));
    }

    // Android closed the app in the background: Android opens these again, without the game in them
    @Test public void comingBackAfterAndroidClosedTheGame() {
        for (var kind : List.of(dev.allofus.fusioncore.StubActivity.class, dev.allofus.fusioncore.SecondaryStubActivity.class)) {
            var back = Robolectric.buildActivity(kind).create(new android.os.Bundle()).get();
            Intent next = shadowOf(app).getNextStartedActivity();
            assertEquals(SetupActivity.class.getName(), next.getComponent().getClassName());
            assertEquals(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK, next.getFlags());
            assertTrue(back.isFinishing());
        }
    }
    @Test public void lockedGameIsExplained() throws Exception {
        AllFiles.on = (true);
        PackageInfo info = game("2026.12.1", "arm64");
        try (ZipOutputStream out = new ZipOutputStream(new FileOutputStream(info.applicationInfo.sourceDir))) {
            out.putNextEntry(new ZipEntry("assets/bin/Data/Managed/Metadata/global-metadata.dat"));
            out.write(new byte[100]);
            out.closeEntry();
        }
        open();
        tap("Start Among Us");
        assertNotNull(find(ShadowAlertDialog.getLatestAlertDialog().getWindow().getDecorView(), "needs an update before"));
        assertNull(shadowOf(app).getNextStartedActivity());
    }

    private void loading(String name) throws Exception {
        for (boolean first : new boolean[]{true, false}) {
            var window = Robolectric.buildActivity(android.app.Activity.class);
            var activity = window.get();
            activity.setTheme(android.R.style.Theme_Material_NoActionBar_Fullscreen);      // like the game's
            window.setup();
            View v = android.view.LayoutInflater.from(new android.view.ContextThemeWrapper(app, androidx.appcompat.R.style.Theme_AppCompat))
                    .inflate(dev.allofus.fusioncore.R.layout.loading_view, null);
            activity.setContentView(v);
            if (first) v.findViewById(dev.allofus.fusioncore.R.id.loadingNote).setVisibility(View.VISIBLE);
            TextView text = v.findViewById(dev.allofus.fusioncore.R.id.loadingText), time = v.findViewById(dev.allofus.fusioncore.R.id.loadingTime);
            for (String step : new String[]{"Running Preloader...", "Downloading Unity assemblies...", "Running Cpp2IL...", "Generating IL2CPP Interop files...", "Initialized Chainloader...", "Running Chainloader...", "Loading Hydra"}) {
                dev.allofus.fusioncore.tools.JniBridge.SetLoadingText(activity, step);
                shadowOf(Looper.getMainLooper()).idle();
                assertEquals("0:00", time.getText().toString());
                assertNotEquals(step, text.getText().toString());
                assertFalse(text.getText().toString().matches(".*(Cpp2IL|Interop|loader|IL2CPP|\\.\\.\\.).*"));
                if (step.startsWith("Generating")) {
                    shadowOf(Looper.getMainLooper()).idleFor(java.time.Duration.ofSeconds(83));
                    assertEquals("1:23", time.getText().toString());
                    View whole = activity.getWindow().getDecorView();
                    Bitmap b = Bitmap.createBitmap(whole.getWidth(), whole.getHeight(), Bitmap.Config.ARGB_8888);
                    whole.draw(new Canvas(b));
                    try (OutputStream out = new FileOutputStream(new File(System.getProperty("shots"), name + (first ? "-first" : "") + ".png"))) { b.compress(Bitmap.CompressFormat.PNG, 100, out); }
                    noCut(whole);
                    ViewGroup g = (ViewGroup) v;
                    assertTrue(name + " cut at the top", g.getChildAt(0).getTop() >= 0);
                    for (int i = 0; i < g.getChildCount(); i++) if (g.getChildAt(i).getVisibility() != View.GONE) assertTrue(name + " cut", g.getChildAt(i).getBottom() <= g.getHeight());
                }
            }
            assertEquals("Loading Hydra…", text.getText().toString());
            dev.allofus.fusioncore.tools.JniBridge.SetLoadingState(activity, false);
            shadowOf(Looper.getMainLooper()).idle();
            assertEquals(View.GONE, v.getVisibility());
        }
    }
    @Test @Config(qualifiers = "w891dp-h411dp-land-xhdpi") public void loadingScreen() throws Exception { loading("17-loading"); }
    @Test public void loadingScreenUpright() throws Exception { loading("17-loading-upright"); }
    @Test @Config(qualifiers = "w480dp-h320dp-land-hdpi") public void loadingScreenSmallBigText() throws Exception { RuntimeEnvironment.setFontScale(1.5f); loading("17-loading-small"); }
    @Test public void theFirstLoadingScreen() {
        // No game given: it goes back to the setup screen, but the screen itself has to open first
        var screen = Robolectric.buildActivity(BootstrapActivity.class).setup().get();
        assertNotNull(screen.findViewById(dev.allofus.fusioncore.R.id.loader));
        assertEquals("Launch failed", ((TextView) screen.findViewById(dev.allofus.fusioncore.R.id.loadingText)).getText().toString());
    }
    @Test public void noTextNamesFusionCore() throws Exception {
        for (var field : dev.allofus.fusioncore.R.string.class.getFields()) {
            String text = app.getString(field.getInt(null));
            assertFalse(field.getName() + ": " + text, text.replace(" ", "").contains("FusionCore") || text.contains("BepInEx"));
        }
    }

    // ---- Signing in ----------------------------------------------------------------------------------

    // Made up, and signed by nobody
    private static String token(long minutes, String more) {
        var code = Base64.getUrlEncoder().withoutPadding();
        String about = "{\"exp\":" + (System.currentTimeMillis() / 1000 + minutes * 60 + 30) + ",\"aud\":\"game\"" + more + "}";
        return code.encodeToString("{\"alg\":\"none\"}".getBytes()) + "." + code.encodeToString(about.getBytes(java.nio.charset.StandardCharsets.UTF_8)) + ".c2ln-_";
    }
    private android.content.ClipboardManager board() { return app.getSystemService(android.content.ClipboardManager.class); }
    private void copy(String s) { board().setPrimaryClip(android.content.ClipData.newPlainText("", s)); }
    private View account(String button, String picture) throws Exception {
        TextView there = clickable(screen.get().findViewById(android.R.id.content), button);
        assertNotNull(button, there);
        there.performClick();
        shadowOf(Looper.getMainLooper()).idle();
        var dialog = ShadowAlertDialog.getLatestAlertDialog();
        assertTrue(dialog.isShowing());
        View v = dialog.getWindow().getDecorView();
        picture(v, picture);
        noCut(v);
        return v;
    }
    private static TextView clickable(View v, String text) {
        if (v instanceof TextView t && t.isClickable() && t.getText().toString().equals(text)) return t;
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { TextView t = clickable(g.getChildAt(i), text); if (t != null) return t; }
        return null;
    }
    private static void picture(View v, String name) throws IOException {
        Bitmap b = Bitmap.createBitmap(v.getWidth(), v.getHeight(), Bitmap.Config.ARGB_8888);
        v.draw(new Canvas(b));
        try (OutputStream out = new FileOutputStream(new File(System.getProperty("shots"), name + ".png"))) { b.compress(Bitmap.CompressFormat.PNG, 100, out); }
    }
    private void press(View in, String label) throws Exception {
        TextView one = clickable(in, label);
        assertNotNull(label, one);
        assertEquals(View.VISIBLE, one.getVisibility());
        one.performClick();
        settle();
    }
    private void signInBeforeTheGame(String size) throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        has("Not signed in. Needed for free chat.", "Start Among Us");
        shot("18-account-row" + size);
        View window = account("Sign In", "19-account" + size);
        assertEquals(View.GONE, clickable(window, "Sign Out").getVisibility());

        press(window, "Open Sign-In");
        assertEquals("https://accounts.innersloth.com/", shadowOf(app).getNextStartedActivity().getDataString());
        press(window, "Paste & Save");
        assertNotNull(find(window, "Nothing to paste"));

        String good = token(52, ",\"email\":\"somebody.with.a.long.name@example.com\"");
        copy("https://accounts.innersloth.com/account-management?store=google&token=" + good + "&mergeId=1");
        press(window, "Paste & Save");
        assertNotNull(find(window, "Signed in. Expires in 52 min."));
        assertNotNull(find(window, "somebody.with.a.long.name@example.com"));
        assertNull(find(window, "Nothing to paste"));
        assertTrue("still on the clipboard", board().getPrimaryClip() == null || !String.valueOf(board().getPrimaryClip().getItemAt(0).getText()).contains("."));
        assertEquals(good, Files.readString(Account.file(app).toPath()));
        picture(window, "20-account-signed-in" + size);
        noCut(window);
        has("Signed in. Expires in 52 min.", "Change");
        assertNull("the address is for the player only", find("@example.com"));
        ShadowAlertDialog.getLatestAlertDialog().dismiss();
        shot("21-account-row-signed-in" + size);

        window = account("Change", "20-account-signed-in" + size);
        press(window, "Sign Out");
        assertNotNull(find(window, "Not signed in"));
        assertFalse(Account.file(app).exists());
        ShadowAlertDialog.getLatestAlertDialog().dismiss();
        has("Not signed in");
        assertEquals(0, Account.file(app).getParentFile().list().length);
    }
    @Test public void signInBeforeTheGame() throws Exception { signInBeforeTheGame(""); }
    @Test @Config(qualifiers = "w891dp-h411dp-land-xhdpi") public void signInOnItsSide() throws Exception { signInBeforeTheGame("-side"); }
    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void signInSmallBigText() throws Exception { RuntimeEnvironment.setFontScale(1.5f); signInBeforeTheGame("-small"); }

    private android.app.Activity share(String text) {
        Intent intent = new Intent(Intent.ACTION_SEND).setType("text/plain").setClass(app, ShareSignInActivity.class);
        if (text != null) intent.putExtra(Intent.EXTRA_TEXT, text);
        var one = org.robolectric.Robolectric.buildActivity(ShareSignInActivity.class, intent).setup().get();
        shadowOf(Looper.getMainLooper()).idle();
        assertNull("kept what was shared", one.getIntent().getExtras());
        return one;
    }
    @Test public void signInIsSharedFromTheBrowser() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        var found = app.getPackageManager().queryIntentActivities(new Intent(Intent.ACTION_SEND).setType("text/plain").addCategory(Intent.CATEGORY_DEFAULT).setPackage(app.getPackageName()), 0);
        assertEquals(1, found.size());
        assertEquals(ShareSignInActivity.class.getName(), found.get(0).activityInfo.name);

        File file = Account.file(app);
        String me = ",\"email\":\"me@example.com\"", good = token(50, me), page = "https://accounts.innersloth.com/account-management?store=google&token=";
        // Some browsers put the title in front of the address, or quotes around part of the page
        for (String s : new String[]{page + good + "&mergeId=1", "Among Us Account Management\n" + page + good, "Among Us Account Management - " + page + good + "&mergeId="}) {
            assertTrue(share(s).isFinishing());
            assertEquals(good, Files.readString(file.toPath()));
            Intent next = shadowOf(app).getNextStartedActivity();
            assertEquals(SetupActivity.class.getName(), next.getComponent().getClassName());
            assertEquals("", next.getStringExtra(SetupActivity.EXTRA_ACCOUNT));
            assertFalse(next.toUri(0).contains(good));
            assertTrue(file.delete());
        }
        for (String s : new String[]{"hello", "https://example.com/?token=" + good, "https://accounts.innersloth.com/", page + token(-5, me)}) {
            assertTrue(share(s).isFinishing());
            assertFalse(file.exists());
            assertTrue(shadowOf(app).getNextStartedActivity().getStringExtra(SetupActivity.EXTRA_ACCOUNT).length() > 10);
        }
        assertTrue(share(null).isFinishing());
        assertNull(shadowOf(app).getNextStartedActivity());

        // The same account again just renews it. Another one asks first.
        share(page + good);
        String newer = token(58, me), other = token(58, ",\"email\":\"other@example.com\"");
        share(page + newer);
        assertEquals(newer, Files.readString(file.toPath()));
        for (int which : new int[]{android.content.DialogInterface.BUTTON_NEGATIVE, android.content.DialogInterface.BUTTON_POSITIVE}) {
            var one = share(page + other);
            assertFalse(one.isFinishing());
            assertEquals(newer, Files.readString(file.toPath()));
            var ask = (android.app.AlertDialog) org.robolectric.shadows.ShadowDialog.getLatestDialog();
            assertTrue(ask.isShowing());
            ask.getButton(which).performClick();
            shadowOf(Looper.getMainLooper()).idle();
            assertTrue(one.isFinishing());
        }
        assertEquals(other, Files.readString(file.toPath()));
    }
    @Test public void openedAgainWhileTheOldOneIsBusy() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        for (int i = 0; i < 10; i++) {
            Robolectric.buildActivity(SetupActivity.class).setup().pause().stop().destroy();
            open();
            has("Start Among Us");
            assertNull(find("Something went wrong"));
            for (File one : new File(bepInEx, "plugins").listFiles()) Files.write(one.toPath(), new byte[i]);      // broken, so the next one fixes them
            screen.pause().stop().destroy();
        }
    }
    @Test public void sharedSignInIsShownInTheApp() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        for (String wrong : new String[]{"", "That address has no sign-in in it."}) {
            var one = screen = Robolectric.buildActivity(SetupActivity.class, new Intent().putExtra(SetupActivity.EXTRA_ACCOUNT, wrong)).setup();
            settle();       // or its check gets in the way of the next test
            var dialog = ShadowAlertDialog.getLatestAlertDialog();
            assertTrue(dialog.isShowing());
            assertNotNull(find(dialog.getWindow().getDecorView(), "Or tap Share in the browser's menu, then Hydralum."));
            if (!wrong.isEmpty()) assertNotNull(find(dialog.getWindow().getDecorView(), wrong));
            noCut(dialog.getWindow().getDecorView());
            dialog.dismiss();
            one.pause().stop().destroy();
        }
    }

    // ---- microG --------------------------------------------------------------------------------------

    // Stands in for the app: gives what's next in line, and remembers what it was asked
    private static final class FakeMicroG extends android.os.Binder {
        final java.util.ArrayDeque<android.os.Bundle> next = new java.util.ArrayDeque<>();
        final java.util.List<String> asked = java.util.Collections.synchronizedList(new java.util.ArrayList<>());
        Runnable whenAsked = () -> { };
        FakeMicroG gives(String key, String value) { android.os.Bundle b = new android.os.Bundle(); b.putString(key, value); next.add(b); return this; }
        @Override protected boolean onTransact(int code, android.os.Parcel data, android.os.Parcel reply, int flags) {
            data.enforceInterface("com.google.android.auth.IAuthManagerService");
            String text = data.readString(), scope = code == MicroG.GET ? data.readString() : "";
            assertEquals(1, data.readInt());
            android.os.Bundle about = android.os.Bundle.CREATOR.createFromParcel(data);
            assertEquals("com.newtabgames.hydralum", about.getString("androidPackageName"));
            asked.add(code == MicroG.GET ? "get " + text : "clear " + text);
            if (code == MicroG.GET) assertTrue(scope, scope.startsWith("audience:server:client_id:229679017402-"));
            whenAsked.run();
            android.os.Bundle said = code == MicroG.GET ? next.remove() : new android.os.Bundle();
            reply.writeNoException();
            reply.writeInt(1);
            said.writeToParcel(reply, 0);
            return true;
        }
    }
    private FakeMicroG microG(String app) {
        android.content.pm.PackageInfo info = new android.content.pm.PackageInfo();
        info.packageName = app;
        info.applicationInfo = new android.content.pm.ApplicationInfo();
        info.applicationInfo.packageName = app;
        info.applicationInfo.enabled = true;
        shadowOf(app().getPackageManager()).installPackage(info);
        FakeMicroG one = new FakeMicroG();
        shadowOf(app()).setComponentNameAndServiceForBindService(new android.content.ComponentName(app, "com.google.android.gms.auth.GetToken"), one);
        return one;
    }
    private android.app.Application app() { return (android.app.Application) app.getApplicationContext(); }
    private interface Work<T> { T get() throws Exception; }
    // Off the main thread, which has to keep going for the answer to come
    private <T> T away(Work<T> work) throws Exception {
        var one = new java.util.concurrent.FutureTask<T>(work::get);
        new Thread(one).start();
        for (int i = 0; i < 500 && !one.isDone(); i++) { Thread.sleep(10); shadowOf(Looper.getMainLooper()).idle(); }
        return one.get(1, java.util.concurrent.TimeUnit.SECONDS);
    }
    private void until(Work<Boolean> done) throws Exception {
        for (int i = 0; i < 300; i++) { shadowOf(Looper.getMainLooper()).idle(); if (done.get()) return; Thread.sleep(10); }
        fail("never happened");
    }
    private String saved() throws IOException { return Files.readString(Account.file(app).toPath()); }

    @Test public void microGIsAskedForTheGamesSignIn() throws Exception {
        assertNull(MicroG.app(app));
        assertTrue(away(() -> MicroG.ask(app, "me@example.com")).wrong().contains("isn't installed"));
        String good = token(58, ""), old = token(20, "");
        for (String one : new String[]{"app.revanced.android.gms", "app.morphe.android.gms"}) {
            FakeMicroG fake = microG(one).gives("authtoken", good);
            assertEquals(one, MicroG.app(app));
            assertEquals(one.replace(".android.gms", ""), MicroG.accountType(one));
            assertEquals(good, away(() -> MicroG.ask(app, "me@example.com")).signIn());
            assertEquals(List.of("get me@example.com"), fake.asked);
        }
        // One that's almost over is thrown away for a new one
        FakeMicroG fake = microG("app.morphe.android.gms").gives("authtoken", old).gives("authtoken", good);
        assertEquals(good, away(() -> MicroG.ask(app, "me@example.com")).signIn());
        assertEquals(List.of("get me@example.com", "clear " + old, "get me@example.com"), fake.asked);
        // It wants to ask the player something
        android.os.Bundle ask = new android.os.Bundle();
        ask.putParcelable("userRecoveryIntent", new Intent("microg.ask"));
        fake.next.add(ask);
        assertEquals("microg.ask", away(() -> MicroG.ask(app, "me@example.com")).ask().getAction());
        for (String error : new String[]{"NetworkError", "BadAuthentication"}) {
            online(false);
            fake.gives("Error", error).gives("Error", error);
            var offline = away(() -> MicroG.ask(app, "me@example.com"));
            assertEquals(MicroG.Problem.INTERNET, offline.problem());
            assertEquals("You're offline.", offline.wrong());
            online(true);
            var login = away(() -> MicroG.ask(app, "me@example.com"));
            assertEquals(MicroG.Problem.LOGIN, login.problem());
            assertTrue(login.wrong().contains("may have expired"));
        }
        fake.gives("Error", "ServiceDisabled");
        assertTrue(away(() -> MicroG.ask(app, "me@example.com")).wrong().contains("ServiceDisabled"));
        // It breaks
        assertTrue(away(() -> MicroG.ask(app, "me@example.com")).wrong().contains("didn't answer"));
    }
    private void online(boolean on) {
        var net = app.getSystemService(android.net.ConnectivityManager.class);
        var about = org.robolectric.shadows.ShadowNetworkCapabilities.newInstance();
        if (on) for (int can : new int[]{android.net.NetworkCapabilities.NET_CAPABILITY_INTERNET, android.net.NetworkCapabilities.NET_CAPABILITY_VALIDATED}) shadowOf(about).addCapability(can);
        shadowOf(net).setNetworkCapabilities(net.getActiveNetwork(), about);
    }
    private String signInLog() throws IOException { return Files.readString(MicroG.log(app).toPath()); }
    @Test public void microGThatNeverAnswersHoldsNothingUp() throws Exception {
        online(true);
        FakeMicroG fake = microG("app.morphe.android.gms");
        MicroG.use(app, "me@example.com");
        var never = new java.util.concurrent.CountDownLatch(1);
        fake.whenAsked = () -> { while (never.getCount() > 0) try { never.await(); } catch (InterruptedException ignored) { } };     // like the real one, it can't be interrupted
        long before = MicroG.limit;
        MicroG.limit = 300;
        try {
            for (int i = 0; i < 6; i++) {
                assertFalse(away(() -> MicroG.renew(app, MicroG.LOW)));
                assertEquals("Google took too long to answer.", MicroG.wrong());
                assertEquals(MicroG.Problem.INTERNET, MicroG.problem());
            }
            assertEquals("no more than these wait at once", 4, fake.asked.size());
            assertTrue(signInLog(), signInLog().contains("No answer after") && signInLog().contains("still waiting"));
            // The game's start goes on while a renewal is still waiting
            MicroG.limit = 3000;
            Thread first = MicroG.prepare(app);
            long began = System.nanoTime();
            MicroG.keepSignedIn(app);
            assertTrue((System.nanoTime() - began) / 1_000_000 < 1000);
            // And once microG answers, it works again
            fake.whenAsked = () -> { };
            String good = token(58, "");
            for (int i = 0; i < 6; i++) fake.gives("authtoken", good);
            never.countDown();
            until(() -> !first.isAlive());
            until(() -> away(() -> MicroG.renew(app, MicroG.LOW)));
            assertEquals(good, saved());
            assertNull(MicroG.wrong());
        } finally {
            never.countDown();
            MicroG.limit = before;
        }
    }
    @Test public void theSignInLogStaysShortAndPrivate() throws Exception {
        online(true);
        String good = token(58, ",\"email\":\"me@example.com\"");
        FakeMicroG fake = microG("app.morphe.android.gms");
        MicroG.use(app, "me@example.com");
        for (int i = 0; i < 5; i++) {
            fake.gives("Error", "NetworkError");
            assertFalse(away(() -> MicroG.renew(app, MicroG.LOW)));
        }
        assertEquals("the same again and again is its first and last time", 2, Files.readAllLines(MicroG.log(app).toPath()).size());
        fake.gives("authtoken", good);
        assertTrue(away(() -> MicroG.renew(app, MicroG.LOW)));
        assertTrue(signInLog(), signInLog().contains("NetworkError") && signInLog().contains("Renewed, lasts 5"));
        assertFalse(signInLog().contains("me@example.com") || signInLog().contains(good) || signInLog().contains(good.split("\\.")[1]));
        for (int i = 0; i < 200; i++) MicroG.note(app, "line " + i);
        assertEquals(80, Files.readAllLines(MicroG.log(app).toPath()).size());
        assertTrue(signInLog().endsWith("line 199" + System.lineSeparator()));
    }
    @Test public void anExpiredGoogleLoginCanBeFixed() throws Exception {
        online(true);
        String good = token(58, ",\"email\":\"me@example.com\"");
        FakeMicroG fake = microG("app.morphe.android.gms");
        MicroG.use(app, "me@example.com");
        fake.gives("Error", "NetworkError");
        assertFalse(away(() -> MicroG.renew(app, MicroG.LOW)));
        // Goes straight to it, without asking for the account
        var screen = Robolectric.buildActivity(MicroGActivity.class).setup();
        var one = screen.get();
        for (boolean fixed : new boolean[]{false, true}) {
            var tell = (android.app.AlertDialog) org.robolectric.shadows.ShadowDialog.getLatestDialog();
            assertTrue(tell.isShowing());
            assertNotNull(find(tell.getWindow().getDecorView(), "sign in to me@example.com"));
            picture(tell.getWindow().getDecorView(), fixed ? "33-microg-fix-again" : "33-microg-fix");
            noCut(tell.getWindow().getDecorView());
            tell.getButton(android.content.DialogInterface.BUTTON_POSITIVE).performClick();
            shadowOf(Looper.getMainLooper()).idle();
            assertFalse(one.isFinishing());
            Intent login = shadowOf(one).getNextStartedActivity();
            assertEquals("app.morphe.android.gms/org.microg.gms.auth.login.LoginActivity", login.getComponent().getPackageName() + "/" + login.getComponent().getClassName());
            assertEquals(new android.accounts.Account("me@example.com", "app.morphe"), login.getParcelableExtra("re_auth_account"));
            if (fixed) fake.gives("authtoken", good);
            else fake.gives("Error", "NetworkError");
            int before = fake.asked.size();
            screen.pause().stop();
            assertEquals("only after coming back", before, fake.asked.size());
            screen.restart().start().resume();
            until(() -> fixed ? one.isFinishing() : org.robolectric.shadows.ShadowDialog.getLatestDialog() != tell && find(org.robolectric.shadows.ShadowDialog.getLatestDialog().getWindow().getDecorView(), "sign in to me@example.com") != null);
        }
        assertEquals(good, saved());
        assertNull(MicroG.wrong());
        assertEquals(MicroG.Problem.NONE, MicroG.problem());
    }
    @Test public void otherAccountPicksOne() throws Exception {
        online(true);
        FakeMicroG fake = microG("app.morphe.android.gms").gives("Error", "NetworkError");
        MicroG.use(app, "me@example.com");
        assertFalse(away(() -> MicroG.renew(app, MicroG.LOW)));
        var one = Robolectric.buildActivity(MicroGActivity.class).setup().get();
        ((android.app.AlertDialog) org.robolectric.shadows.ShadowDialog.getLatestDialog()).getButton(android.content.DialogInterface.BUTTON_NEUTRAL).performClick();
        shadowOf(Looper.getMainLooper()).idle();
        assertFalse(one.isFinishing());
        var pick = shadowOf(one).getNextStartedActivityForResult();
        shadowOf(one).receiveResult(pick.intent, android.app.Activity.RESULT_CANCELED, null);
        assertTrue(one.isFinishing());
        assertEquals("me@example.com", MicroG.account(app));
        assertEquals(1, fake.asked.size());
    }
    @Test public void signingInCanBeCancelled() throws Exception {
        FakeMicroG fake = microG("app.morphe.android.gms").gives("authtoken", token(58, ""));
        var answer = new java.util.concurrent.CountDownLatch(1);
        fake.whenAsked = () -> { try { answer.await(); } catch (InterruptedException e) { throw new IllegalStateException(e); } };
        var one = Robolectric.buildActivity(MicroGActivity.class).setup().get();
        shadowOf(one).receiveResult(shadowOf(one).getNextStartedActivityForResult().intent, android.app.Activity.RESULT_OK, new Intent().putExtra(android.accounts.AccountManager.KEY_ACCOUNT_NAME, "me@example.com"));
        until(() -> !fake.asked.isEmpty());
        ((android.app.AlertDialog) org.robolectric.shadows.ShadowDialog.getLatestDialog()).getButton(android.content.DialogInterface.BUTTON_NEGATIVE).performClick();
        shadowOf(Looper.getMainLooper()).idle();
        assertTrue(one.isFinishing());
        answer.countDown();
        for (int i = 0; i < 30; i++) { Thread.sleep(10); shadowOf(Looper.getMainLooper()).idle(); }
        assertNull(MicroG.account(app));
        assertFalse(Account.file(app).exists());
    }
    @Test public void microGRenewsOnlyWhenNeeded() throws Exception {
        FakeMicroG fake = microG("app.morphe.android.gms");
        String low = token(10, ""), mid = token(30, ""), good = token(58, "");
        Account.save(Account.file(app), low);
        assertTrue(away(() -> MicroG.renew(app, MicroG.FRESH)));
        assertEquals("a link's sign-in is left alone", low, saved());
        MicroG.use(app, "me@example.com");
        Account.save(Account.file(app), mid);
        assertTrue(away(() -> MicroG.renew(app, MicroG.LOW)));
        assertEquals(List.of(), fake.asked);
        fake.gives("authtoken", good);
        assertTrue(away(() -> MicroG.renew(app, MicroG.FRESH)));
        assertEquals(good, saved());
        assertEquals("never the same one again", List.of("clear " + mid, "get me@example.com"), fake.asked);
        // What still works stays when renewing fails
        Account.save(Account.file(app), low);
        for (String bad : new String[]{"broken", token(-5, "")}) {
            fake.gives("authtoken", bad).gives("authtoken", bad);
            assertFalse(away(() -> MicroG.renew(app, MicroG.LOW)));
            assertEquals(low, saved());
            assertNotNull(MicroG.wrong());
        }
        // Signed out while it was asking
        Account.signOut(Account.file(app));
        fake.gives("authtoken", good).whenAsked = () -> MicroG.forget(app);
        assertTrue(away(() -> MicroG.renew(app, MicroG.FRESH)));
        assertFalse(Account.file(app).exists());
    }
    // The phone's clock is an hour behind: a sign-in that's over seems to have most of its time left
    private static String behind(long left, long clock) {
        long ends = System.currentTimeMillis() / 1000 + (left + clock) * 60 + 5;
        String about = "{\"iat\":" + (ends - 3600) + ",\"exp\":" + ends + ",\"email\":\"me@example.com\"}";
        return "h." + java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(about.getBytes(java.nio.charset.StandardCharsets.UTF_8)) + ".s";
    }
    @Test public void aWrongClockDoesNotKeepAnOldSignIn() throws Exception {
        FakeMicroG fake = microG("app.morphe.android.gms");
        MicroG.use(app, "me@example.com");
        File file = Account.file(app);
        String over = behind(-9, 61), fresh = behind(60, 61);
        Account.save(file, over);
        assertTrue(file.setLastModified(System.currentTimeMillis() - 69 * 60_000));
        assertTrue("minutes " + Account.read(file).minutes(), Account.read(file).minutes() < 0);
        assertFalse(Account.read(file).works());
        fake.gives("authtoken", fresh);
        assertTrue(away(() -> MicroG.renew(app, MicroG.FRESH)));
        assertEquals(fresh, saved());
        assertEquals(List.of("clear " + over, "get me@example.com"), fake.asked);
        long left = Account.read(file).minutes();
        assertTrue("minutes " + left, left >= 58 && left <= 60);
        // The clock was moved back after it was saved
        assertTrue(file.setLastModified(System.currentTimeMillis() + 3_600_000));
        left = Account.read(file).minutes();
        assertTrue("minutes " + left, left >= 58 && left <= 60);
        // A right clock changes nothing
        String normal = behind(30, 0);
        Account.save(file, normal);
        assertEquals(30, Account.read(file).minutes());
    }
    @Test public void aRefusedSignInIsReplaced() throws Exception {
        String old = token(52, ""), good = token(58, "");
        Account.save(Account.file(app), old);
        MicroG.refused(app, old);
        Thread.sleep(200);
        assertEquals("microG isn't in use", old, saved());
        FakeMicroG fake = microG("app.morphe.android.gms").gives("authtoken", good);
        MicroG.use(app, "me@example.com");
        MicroG.refused(app, old);
        until(() -> good.equals(saved()));
        assertEquals(List.of("clear " + old, "get me@example.com"), fake.asked);
        // It was already replaced
        MicroG.refused(app, old);
        Thread.sleep(200);
        assertEquals(2, fake.asked.size());
        assertEquals(good, saved());
    }
    @Test public void theGameOnlyWaitsForMicroGWhenItHasTo() throws Exception {
        FakeMicroG fake = microG("app.morphe.android.gms");
        MicroG.use(app, "me@example.com");
        String good = token(58, "");
        for (String had : new String[]{token(20, ""), token(10, ""), null}) {
            boolean waits = had == null || Account.check(had).minutes() < MicroG.LOW;
            if (had == null) Account.signOut(Account.file(app));
            else Account.save(Account.file(app), had);
            var answer = new java.util.concurrent.CountDownLatch(1);
            fake.gives("authtoken", good).whenAsked = () -> { try { answer.await(); } catch (InterruptedException e) { throw new IllegalStateException(e); } };
            int before = fake.asked.size();
            Thread first = MicroG.prepare(app);
            until(() -> fake.asked.size() > before);        // microG is slow from here
            Thread game = new Thread(() -> { try { MicroG.await(app, first); } catch (InterruptedException ignored) { } });
            game.start();
            game.join(waits ? 300 : 3000);
            assertEquals(waits, game.isAlive());
            answer.countDown();
            until(() -> !game.isAlive() && !first.isAlive());
            assertEquals("it's renewed either way", good, saved());
        }
    }
    @Test public void withoutMicroGItSaysWhereToGetIt() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        press(account("Sign In", "30-microg-account"), "Sign In with microG");
        assertEquals(MicroGActivity.class.getName(), shadowOf(app).getNextStartedActivity().getComponent().getClassName());
        var one = Robolectric.buildActivity(MicroGActivity.class).setup().get();
        var tell = (android.app.AlertDialog) org.robolectric.shadows.ShadowDialog.getLatestDialog();
        tell.getButton(android.content.DialogInterface.BUTTON_POSITIVE).performClick();
        shadowOf(Looper.getMainLooper()).idle();
        assertEquals("https://morphe.software/microg", shadowOf(app).getNextStartedActivity().getDataString());
        assertTrue(one.isFinishing());
    }
    @Test public void signingInWithMicroG() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        String good = token(58, ",\"email\":\"me@example.com\""), newer = token(59, ",\"email\":\"me@example.com\"");
        FakeMicroG fake = microG("app.morphe.android.gms");
        android.os.Bundle ask = new android.os.Bundle();
        ask.putParcelable("userRecoveryIntent", new Intent("microg.ask"));
        fake.next.add(ask);
        fake.gives("authtoken", good);
        var one = Robolectric.buildActivity(MicroGActivity.class).setup().get();
        var pick = shadowOf(one).getNextStartedActivityForResult();
        assertEquals("[app.morphe]", java.util.Arrays.toString(pick.intent.getStringArrayExtra("allowableAccountTypes") != null ? pick.intent.getStringArrayExtra("allowableAccountTypes") : pick.intent.getStringArrayExtra("accountTypes")));
        shadowOf(one).receiveResult(pick.intent, android.app.Activity.RESULT_OK, new Intent().putExtra(android.accounts.AccountManager.KEY_ACCOUNT_NAME, "me@example.com"));
        android.content.Intent[] asks = new Intent[1];
        until(() -> { var next = shadowOf(one).getNextStartedActivityForResult(); if (next != null) asks[0] = next.intent; return asks[0] != null; });
        assertEquals("microg.ask", asks[0].getAction());
        assertNull(MicroG.account(app));
        shadowOf(one).receiveResult(asks[0], android.app.Activity.RESULT_CANCELED, null);      // what microG says after Allow
        until(one::isFinishing);
        assertEquals(good, saved());
        assertEquals("me@example.com", MicroG.account(app));

        open();
        has("Signed in. It renews by itself.", "Change", "Start Among Us");
        View window = account("Change", "31-microg-signed-in");
        assertNotNull(find(window, "me@example.com"));
        press(window, "Sign Out");
        assertNotNull(find(window, "Not signed in"));
        assertNull(MicroG.account(app));
        assertFalse(Account.file(app).exists());

        // A link takes over
        MicroG.use(app, "me@example.com");
        copy("https://accounts.innersloth.com/account-management?token=" + newer);
        press(window, "Paste & Save");
        assertNull(MicroG.account(app));
        assertNotNull(find(window, "Expires in 59 min."));
        ShadowAlertDialog.getLatestAlertDialog().dismiss();
    }
    @Test public void theSetupScreenRenewsIt() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        MicroG.use(app, "me@example.com");
        Files.writeString(Account.file(app).toPath(), token(-5, ""));
        String good = token(58, "");
        FakeMicroG fake = microG("app.morphe.android.gms").gives("authtoken", good);
        open();
        until(() -> find("Signed in. It renews by itself.") != null);
        settle();
        assertEquals(good, saved());
        assertEquals("one clear, one get", 2, fake.asked.size());
        // It can't: says so, once, and the game can still be started
        Files.writeString(Account.file(app).toPath(), token(-5, ""));
        online(true);
        fake.gives("Error", "NetworkError");
        back();
        until(() -> find("may have expired") != null);
        settle();
        has("Sign in again for free chat.", "Sign In", "Start Among Us");
        shot("32-microg-could-not-renew");
        assertEquals("only once more", 4, fake.asked.size());
    }
    @Test public void microGCancelledChangesNothing() throws Exception {
        microG("app.morphe.android.gms");
        var one = Robolectric.buildActivity(MicroGActivity.class).setup().get();
        shadowOf(one).receiveResult(shadowOf(one).getNextStartedActivityForResult().intent, android.app.Activity.RESULT_CANCELED, null);
        assertTrue(one.isFinishing());
        assertNull(MicroG.account(app));
        assertFalse(Account.file(app).exists());
    }

    // ---- Mods ----------------------------------------------------------------------------------------

    private View mods() { return ShadowDialog.getLatestDialog().findViewById(android.R.id.content); }
    private void delete(View window, String mod, String picture) throws Exception {
        described(window, "Delete " + mod).performClick();
        shadowOf(Looper.getMainLooper()).idle();
        var ask = (android.app.AlertDialog) ShadowDialog.getLatestDialog();
        if (picture != null) { picture(ask.getWindow().getDecorView(), picture); noCut(ask.getWindow().getDecorView()); }
        ask.getButton(android.app.AlertDialog.BUTTON_POSITIVE).performClick();
        until(() -> described(window, "Delete " + mod) == null && find("Checking...") == null);
    }
    private void mods(String name) throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        open();
        assertNull(clickable(screen.get().findViewById(android.R.id.content), "Mods"));
        tap("Edit Files");
        var files = ShadowDialog.getLatestDialog();
        View window = mods();
        for (String s : new String[]{"HydraMenu.dll", "part of Hydralum", "+ Add Mod", "Shapes"}) assertNotNull(s, find(window, s));

        press(window, "+ Add Mod");
        Intent pick = shadowOf(screen.get()).getNextStartedActivityForResult().intent;
        assertEquals(Intent.ACTION_OPEN_DOCUMENT, pick.getAction());
        var file = android.net.Uri.parse("content://files/AuraMenu.dll");
        shadowOf(app.getContentResolver()).registerInputStream(file, new ByteArrayInputStream(ModFilesTest.mod(1, true)));
        shadowOf(screen.get()).receiveResult(pick, android.app.Activity.RESULT_OK, new Intent().setData(file));
        until(() -> find(window, "Added AuraMenu.dll") != null && find("Checking...") == null);
        assertTrue(new File(bepInEx, "plugins/AuraMenu.dll").isFile());
        assertNotNull(find(window, "600 B"));
        View all = ShadowDialog.getLatestDialog().getWindow().getDecorView();
        relay(all);
        picture(all, name);
        noCut(all);
        has("Other mods");
        delete(window, "AuraMenu.dll", null);
        assertFalse(new File(bepInEx, "plugins/AuraMenu.dll").exists());
        assertNull(find("Other mods"));

        var text = android.net.Uri.parse("content://files/notes.txt");
        shadowOf(app.getContentResolver()).registerInputStream(text, new ByteArrayInputStream("hello".getBytes()));
        press(window, "+ Add Mod");
        shadowOf(screen.get()).receiveResult(shadowOf(screen.get()).getNextStartedActivityForResult().intent, android.app.Activity.RESULT_OK, new Intent().setData(text));
        until(() -> find(window, "That isn't a mod.") != null && find("Checking...") == null);

        // One of ours stays away, also after coming back, until it's put back
        delete(window, "HydraMenu.dll", name + "-delete");
        back();
        assertFalse(new File(bepInEx, "plugins/HydraMenu.dll").exists());
        press(window, "Shapes");
        assertNotNull(find(window, "Nothing here yet."));
        files.dismiss();
        has("Deleted: HydraMenu.dll", "Start Among Us");
        shot(name + "-deleted");
        tap("Restore Hydralum Files");
        settle();
        assertTrue(new File(bepInEx, "plugins/HydraMenu.dll").isFile());
        assertNull(find("Deleted:"));
    }
    private static void relay(View v) {
        v.measure(View.MeasureSpec.makeMeasureSpec(v.getWidth(), View.MeasureSpec.EXACTLY), View.MeasureSpec.makeMeasureSpec(v.getHeight(), View.MeasureSpec.EXACTLY));
        v.layout(0, 0, v.getMeasuredWidth(), v.getMeasuredHeight());
    }
    private static View described(View v, String start) {
        if (v.getContentDescription() != null && v.getContentDescription().toString().startsWith(start)) return v;
        if (v instanceof ViewGroup g) for (int i = 0; i < g.getChildCount(); i++) { View found = described(g.getChildAt(i), start); if (found != null) return found; }
        return null;
    }
    @Test public void modsWindow() throws Exception { mods("40-mods"); }
    @Test @Config(qualifiers = "w891dp-h411dp-land-xhdpi") public void modsOnItsSide() throws Exception { mods("40-mods-side"); }
    @Test @Config(qualifiers = "w320dp-h480dp-hdpi") public void modsSmallBigText() throws Exception { RuntimeEnvironment.setFontScale(1.5f); mods("40-mods-small"); }

    @Test public void expiredSignInIsShown() throws Exception {
        AllFiles.on = (true);
        game("2026.12.1", "arm64");
        Account.file(app).getParentFile().mkdirs();
        Files.writeString(Account.file(app).toPath(), token(-5, ""));
        open();
        has("Your sign-in has expired", "Sign In", "Start Among Us");
        Files.writeString(Account.file(app).toPath(), "broken");
        back();
        has("Not signed in");
    }
    @Test public void onlyRealSignInsAreSaved() throws Exception {
        File file = new File(File.createTempFile("account", "").getPath() + ".txt");
        String good = token(30, "");
        for (String s : new String[]{good, "  " + good + "\n", "https://accounts.innersloth.com/x#id_token=" + good, "HTTPS://Accounts.Innersloth.com/?a=b&token=" + good.replace("-", "%2D")}) {
            assertEquals(30, Account.save(file, s).minutes());
            assertEquals(good, Files.readString(file.toPath()));
            assertTrue(file.delete());
        }
        String[][] bad = {{null, "Nothing to paste"}, {"  ", "Nothing to paste"}, {"hello", "isn't a sign-in"}, {"a.b.c", "couldn't be read"}, {"a.%%%.c", "couldn't be read"},
                {"https://innersloth.com.evil.com/?token=" + good, "isn't from innersloth.com"}, {"https://evilinnersloth.com/?token=" + good, "isn't from innersloth.com"},
                {"https:///x", "isn't from innersloth.com"}, {"https://accounts.innersloth.com/login", "no sign-in in it"}, {token(0, ""), "already expired"}, {token(-90, ""), "already expired"}};
        for (String[] one : bad) {
            try { Account.save(file, one[0]); fail("took " + one[0]); }
            catch (Account.Refused e) { assertTrue(one[0] + " -> " + e.getMessage(), e.getMessage().contains(one[1])); assertFalse(e.getMessage().contains(good)); }
            assertFalse(file.exists());
        }
    }
    @Implements(android.system.Os.class)
    public static class Variables {
        static final Map<String, String> all = new HashMap<>();
        @Implementation protected static void setenv(String name, String value, boolean overwrite) { all.put(name, value); }
    }
    @Test @Config(shadows = {AllFiles.class, Variables.class}) public void theGameIsToldWhereTheSignInIs() throws Exception {
        Variables.all.clear();
        Robolectric.buildActivity(BootstrapActivity.class).setup();
        assertEquals(Account.file(app).getPath(), Variables.all.get(Account.VARIABLE));
        assertTrue("would be in Android's backups", Account.file(app).getPath().contains("no_backup"));
    }
}
