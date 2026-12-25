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
        bepInEx = new File(android.os.Environment.getExternalStorageDirectory(), "FusionCore/" + SetupActivity.GAME + "/BepInEx");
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
    private void has(String... all) { for (String s : all) assertNotNull("missing: " + s, find(s)); }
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
        System.out.println("fits " + name + " " + v.getWidth() + "x" + v.getHeight() + ": " + all.size() + " at " + page.scale());
    }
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
        has("Update Among Us", "Put the Menu's Own Files Back", "Share Report", "Edit Files", "Reactor.dll", "Start Among Us");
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
        has("On an emulator it can also crash", "Edit Files");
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
            for (int i = 0; i < t.getLineCount(); i++) assertTrue("cut off: " + t.getText(), t.getLayout().getLineWidth(i) <= t.getWidth() - t.getPaddingLeft() - t.getPaddingRight() + 1);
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
        assertTrue(text, text.contains("Pixel 9") && text.contains("Error loading [Hydra 2.3.0]") && !text.contains("eyJ"));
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
        tap("Put the Menu's Own Files Back");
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
}
