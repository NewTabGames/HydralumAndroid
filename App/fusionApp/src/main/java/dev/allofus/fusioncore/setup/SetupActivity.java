package dev.allofus.fusioncore.setup;

import android.Manifest;
import android.app.ActivityManager;
import android.app.AlertDialog;
import android.app.ApplicationExitInfo;
import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.net.ConnectivityManager;
import android.net.NetworkCapabilities;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Environment;
import android.os.StatFs;
import android.provider.Settings;
import android.text.SpannableString;
import android.text.style.ForegroundColorSpan;
import android.text.style.RelativeSizeSpan;
import android.util.Log;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.RadioButton;
import android.widget.RadioGroup;
import android.widget.ScrollView;
import android.widget.TextView;

import androidx.activity.result.ActivityResultLauncher;
import androidx.activity.result.contract.ActivityResultContracts;
import androidx.appcompat.app.AppCompatActivity;
import androidx.core.content.FileProvider;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.RandomAccessFile;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Enumeration;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.zip.ZipEntry;
import java.util.zip.ZipFile;

import dev.allofus.fusioncore.BootstrapActivity;
import dev.allofus.fusioncore.BuildConfig;
import dev.allofus.fusioncore.R;
import dev.allofus.fusioncore.tools.CrashDetector;
import dev.allofus.fusioncore.tools.GlobalMetadata;
import dev.allofus.fusioncore.tools.StartLog;
import dev.allofus.fusioncore.tools.Utilities;

/** The first screen: checks everything the menu needs, fixes what it can, and starts the game. */
public class SetupActivity extends AppCompatActivity {
    public static final String GAME = "com.innersloth.spacemafia";
    public static final String EXTRA_ERROR = "start_error";
    static final String EXTRA_ACCOUNT = "account";
    private static final String TAG = "HydralumSetup";
    private static final String STARTED = "started";
    private static final String ACCOUNT = "Account";

    private static final int BACK = 0xFF17191C, CARD = 0xFF101214, CONTROL = 0xFF34393F, TEXT = 0xFFECEDEE, MUTED = 0xFF9AA0A6;
    private static final int RED = 0xFFC42B34, GOOD = 0xFF4CB86B, WARN = 0xFFE3A63C, BAD = 0xFFE5534B;

    enum Mark { GOOD, WARN, BAD, WAIT }

    enum Next {
        CHECKING("Checking..."), PHONE("This Phone Can't Run It"), GET_GAME("Get Among Us"), ALLOW("Allow File Access"),
        SPACE("Free Up Space"), INTERNET("Connect to the Internet"), RETRY("Try Again"), START("Start Among Us");

        final String label;

        Next(String label) {
            this.label = label;
        }
    }

    record Row(Mark mark, String title, String text) {
    }

    /** Everything one check found. */
    static final class Report {
        final List<Row> rows = new ArrayList<>();
        Next next = Next.START;
        boolean updateGame, filesChanged, filesRemoved, trouble, files, otherMods;
        String account;
        final List<File> ours = new ArrayList<>(), mods = new ArrayList<>();

        void add(Mark mark, String title, String text) {
            rows.add(new Row(mark, title, text));
        }

        // Keeps the first thing in the way: later ones wait for it.
        void stop(Next step) {
            if (next == Next.START) next = step;
        }
    }

    // Android can close this screen and open it again while the old one is still working on the same files
    private static final Object FILES = new Object();
    private final ExecutorService worker = Executors.newSingleThreadExecutor();
    private FitPage page;
    private TextView button;
    private ImageView trash;
    private Report report;
    private boolean watchingCrashes, renewed;
    private Runnable accountWindow;     // shows it again, while it's open
    private String modsSaid = "";

    private final ActivityResultLauncher<String[]> askStorage =
            registerForActivityResult(new ActivityResultContracts.RequestMultiplePermissions(), granted -> {
                if (!canWrite()) open(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:" + getPackageName())));
            });
    private final ActivityResultLauncher<String[]> pickMod =
            registerForActivityResult(new ActivityResultContracts.OpenDocument(), file -> {
                if (file != null) addMod(file);
            });
    private final ActivityResultLauncher<String[]> askForGame =
            registerForActivityResult(new ActivityResultContracts.RequestMultiplePermissions(), granted -> launch());

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        build();
        String error = getIntent().getStringExtra(EXTRA_ERROR);
        String account = getIntent().getStringExtra(EXTRA_ACCOUNT);
        if (account != null && state == null) openAccount(account);
        if (error != null && state == null) {
            new AlertDialog.Builder(this).setTitle("The game didn't start").setMessage(error).setPositiveButton("OK", null).show();
        }
    }

    // Also runs when coming back from the Play Store or the phone's settings.
    @Override
    protected void onResume() {
        super.onResume();
        renewed = false;
        if (accountWindow != null) accountWindow.run();
        check(false);
    }

    @Override
    protected void onDestroy() {
        worker.shutdown();
        super.onDestroy();
    }

    // ---- Checking ------------------------------------------------------------------------------------

    void check(boolean putBack) {
        if (worker.isShutdown()) return;
        button.setText(Next.CHECKING.label);
        button.setEnabled(false);
        worker.execute(() -> {
            Report result = new Report();
            try {
                synchronized (FILES) {
                    if (worker.isShutdown()) return;
                    run(result, putBack);
                }
            } catch (Throwable t) {
                Log.e(TAG, "Check failed", t);
                result.add(Mark.BAD, "Something went wrong", String.valueOf(t.getMessage() != null ? t.getMessage() : t));
                result.stop(Next.RETRY);
                result.trouble = true;
            }
            runOnUiThread(() -> {
                if (isDestroyed()) return;
                show(result);
                renew();
            });
        });
    }

    // After the check, so it never holds up the start. The game's own start waits for it.
    private void renew() {
        if (renewed || worker.isShutdown() || MicroG.account(this) == null) return;
        renewed = true;
        Account.Saved account = Account.read(Account.file(this));
        if (account != null && account.minutes() >= MicroG.FRESH) return;
        worker.execute(() -> {
            MicroG.renew(this, MicroG.FRESH);
            runOnUiThread(() -> {
                if (isDestroyed()) return;
                if (accountWindow != null) accountWindow.run();
                check(false);
            });
        });
    }

    private void run(Report r, boolean putBack) throws IOException {
        // The phone
        boolean arm64 = List.of(Build.SUPPORTED_64_BIT_ABIS).contains("arm64-v8a");
        String phone = Build.MODEL + ", Android " + Build.VERSION.RELEASE;
        if (!arm64) {
            r.add(Mark.BAD, "Phone", phone + ". It needs a 64-bit ARM phone, and this one isn't.");
            r.stop(Next.PHONE);
        }

        // Among Us
        PackageInfo game = game();
        if (game == null) {
            r.add(Mark.BAD, "Among Us", "Not installed.");
            r.stop(Next.GET_GAME);
        } else {
            String has = String.valueOf(game.versionName), made = BuildConfig.GAME_VERSION;
            int compared = ModFiles.compareVersions(has, made);
            String libs = game.applicationInfo.nativeLibraryDir;
            if (libs != null && (libs.endsWith("/arm") || libs.endsWith("/x86"))) {
                r.add(Mark.BAD, "Among Us", "This copy is 32-bit. Uninstall it and get it from the Play Store.");
                r.stop(Next.GET_GAME);
            } else if (compared < 0) {
                r.add(Mark.WARN, "Among Us", "Version " + has + " is too old. Update it to " + made + ".");
                r.updateGame = true;
            } else if (compared > 0) {
                r.add(Mark.WARN, "Among Us", "Version " + has + " is newer than this Hydralum, which is made for " + made
                        + ". The menu may not work until Hydralum updates.");
            } else {
                r.add(Mark.GOOD, "Among Us", "Version " + has);
            }
        }

        // File access
        if (!canWrite()) {
            r.add(Mark.BAD, "File access", "Needed to put the menu's files in place. Turn it on for Hydralum, then come back.");
            r.stop(Next.ALLOW);
            r.add(Mark.WAIT, "Menu files", "Waiting for file access.");
            return;
        }
        r.add(Mark.GOOD, "File access", "Allowed");
        // Before anything is made in the new folder
        File storage = Environment.getExternalStorageDirectory();
        try (InputStream bundle = getAssets().open("hydralum.zip")) {
            ModFiles.moveOld(new File(storage, "FusionCore/" + GAME), new File(storage, Utilities.FOLDER + "/" + GAME),
                    ModFiles.read(bundle), installed("dev.allofus.fusioncore"));
        }
        if (!watchingCrashes) {
            watchingCrashes = true;
            CrashDetector.init(getApplicationContext());
        }

        File folder = Utilities.getExternalFusionCoreDirectory(GAME, null);
        File bepInEx = new File(folder, "BepInEx"), assets = new File(folder, "Assets");
        boolean firstStart = isFirstStart(bepInEx);

        // The game's data from before a game update
        if (game != null && ModFiles.gameDataIsOld(assets, game.lastUpdateTime)) {
            if (!Utilities.deleteRecursive(assets)) throw new IOException("The old game data could not be removed. Close Among Us and try again.");
        }

        // Space
        long needs = 80L << 20;
        if (firstStart) needs += 250L << 20;
        if (game != null && !new File(assets, ".fusion_copied").isFile()) needs += dataSize(game);
        long free = new StatFs(Environment.getExternalStorageDirectory().getPath()).getAvailableBytes();
        if (free < needs) {
            r.add(Mark.BAD, "Storage", "Needs " + (needs >> 20) + " MB free, and there are only " + (free >> 20) + " MB.");
            r.stop(Next.SPACE);
        } else {
            r.add(Mark.GOOD, "Storage", "Enough space");
        }

        // The menu's files
        try (InputStream bundle = getAssets().open("hydralum.zip")) {
            List<ModFiles.Item> items = ModFiles.read(bundle);
            ModFiles.Placed placed = ModFiles.place(bepInEx, items, putBack);
            for (ModFiles.Item item : items) if (!placed.removed.contains(item.name())) r.ours.add(new File(bepInEx, item.path()));
            r.mods.addAll(placed.otherFiles);
            ModFiles.fixConfig(new File(bepInEx, "config/BepInEx.cfg"));
            r.filesChanged = !placed.changed.isEmpty() || !placed.removed.isEmpty();
            r.filesRemoved = !placed.removed.isEmpty();
            r.files = true;
            r.otherMods = !placed.others.isEmpty();
            String text = r.filesRemoved ? "Deleted: " + String.join(", ", placed.removed)
                    : !placed.changed.isEmpty() ? "Changed by hand: " + String.join(", ", placed.changed)
                    : placed.written.isEmpty() ? "All " + placed.total + " are in place"
                    : placed.written.size() == placed.total ? "All " + placed.total + " installed"
                    : "Fixed " + String.join(", ", placed.written);
            if (!placed.setAside.isEmpty()) text += ". Moved extra copies out: " + String.join(", ", placed.setAside);
            r.add(r.filesChanged ? Mark.WARN : Mark.GOOD, "Menu files", text);
            if (!placed.others.isEmpty()) r.add(Mark.WARN, "Other mods", String.join(", ", placed.others) + ". If something breaks, try without them.");
        }

        // Signing in is optional, so it never stops the start
        Account.Saved account = Account.read(Account.file(this));
        r.account = account != null && account.works() ? "Change" : "Sign In";
        r.add(account == null ? Mark.WAIT : account.works() ? Mark.GOOD : Mark.WARN, ACCOUNT, accountState(account));

        // The first start downloads a part of Unity
        if (!new File(getDir("fusion_runtime", MODE_PRIVATE), GAME + "/libunity.so").isFile()) {
            boolean online = online();
            r.add(online ? Mark.GOOD : Mark.BAD, "Internet", online ? "Connected" : "Needed for the first start.");
            if (!online) r.stop(Next.INTERNET);
        }

        // How the last start went
        long started = getPreferences(MODE_PRIVATE).getLong(STARTED, 0);
        ModFiles.LastStart last = ModFiles.lastStart(new File(bepInEx, "LogOutput.log"), started);
        String ended = ended(started);
        switch (last.result()) {
            case LOADED -> {
                if (ended == null) r.add(Mark.GOOD, "Last start", "The menu loaded");
                else if (ended.equals(CrashDetector.OUT_OF_MEMORY)) r.add(Mark.WARN, "Last start", "The menu loaded. Later the phone ran out of memory, so Android closed the game. Closing other apps helps.");
                else {
                    r.add(Mark.WARN, "Last start", "The menu loaded. Later: " + ended + " Share the report below.");
                    r.trouble = true;
                }
            }
            case PLUGIN_FAILED -> r.add(Mark.WARN, "Last start", last.plugin() + " didn't load. Share the report below.");
            case STOPPED -> r.add(Mark.WARN, "Last start", CrashDetector.OUT_OF_MEMORY.equals(ended)
                    ? "The phone ran out of memory, so Android closed the game before the menu loaded. Close your other apps and try again."
                    : r.filesRemoved ? "The menu didn't load. You deleted some of its files."
                    : "It stopped before the menu loaded. Try once more, and if it happens again share the report below.");
            case NONE -> {
                if (r.next == Next.START) r.add(Mark.WAIT, "First start", "");
            }
        }
        if (last.result() == ModFiles.Start.STOPPED || last.result() == ModFiles.Start.PLUGIN_FAILED) r.trouble = true;
    }

    private String memory() {
        ActivityManager.MemoryInfo memory = new ActivityManager.MemoryInfo();
        getSystemService(ActivityManager.class).getMemoryInfo(memory);
        return (memory.totalMem >> 20) + " MB memory, " + (memory.availMem >> 20) + " MB free";
    }

    /** What ended the game since it was started, in words, or null when it was just closed. */
    private String ended(long started) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R || started <= 0) return null;
        ActivityManager manager = getSystemService(ActivityManager.class);
        if (manager == null) return null;
        for (ApplicationExitInfo exit : manager.getHistoricalProcessExitReasons(getPackageName(), 0, 8)) {
            String what = exit.getTimestamp() < started ? null : CrashDetector.whatHappened(exit);
            if (what != null) return what;
        }
        return null;
    }

    public static boolean isFirstStart(File bepInEx) {
        String[] files = new File(bepInEx, "interop").list();
        return files == null || files.length < 10;
    }

    private PackageInfo game() {
        try {
            return getPackageManager().getPackageInfo(GAME, PackageManager.GET_PERMISSIONS);
        } catch (PackageManager.NameNotFoundException e) {
            return null;
        }
    }

    private static long dataSize(PackageInfo game) {
        List<String> apks = new ArrayList<>();
        if (game.applicationInfo.sourceDir != null) apks.add(game.applicationInfo.sourceDir);
        if (game.applicationInfo.splitSourceDirs != null) Collections.addAll(apks, game.applicationInfo.splitSourceDirs);
        long size = 0;
        for (String apk : apks) {
            try (ZipFile zip = new ZipFile(apk)) {
                for (Enumeration<? extends ZipEntry> all = zip.entries(); all.hasMoreElements(); ) {
                    ZipEntry entry = all.nextElement();
                    if (entry.getName().startsWith("assets/")) size += Math.max(0, entry.getSize());
                }
            } catch (IOException e) {
                Log.w(TAG, "Could not read " + apk, e);
            }
        }
        return size;
    }

    private boolean canWrite() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) return Environment.isExternalStorageManager();
        return checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE) == PackageManager.PERMISSION_GRANTED;
    }

    private boolean online() {
        ConnectivityManager net = getSystemService(ConnectivityManager.class);
        NetworkCapabilities now = net == null ? null : net.getNetworkCapabilities(net.getActiveNetwork());
        return now != null && now.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET);
    }

    // ---- Buttons -------------------------------------------------------------------------------------

    private void next() {
        if (report == null) return;
        switch (report.next) {
            case GET_GAME -> openStore();
            case ALLOW -> askForAccess();
            case SPACE -> open(new Intent(Settings.ACTION_INTERNAL_STORAGE_SETTINGS));
            case INTERNET -> open(new Intent(Settings.ACTION_WIRELESS_SETTINGS));
            case RETRY -> check(false);
            case START -> start();
            default -> {
            }
        }
    }

    private void openStore() {
        if (!open(new Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=" + GAME)))) {
            open(new Intent(Intent.ACTION_VIEW, Uri.parse("https://play.google.com/store/apps/details?id=" + GAME)));
        }
    }

    private void askForAccess() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) {
            askStorage.launch(new String[]{Manifest.permission.READ_EXTERNAL_STORAGE, Manifest.permission.WRITE_EXTERNAL_STORAGE});
        } else if (!open(new Intent(Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION, Uri.parse("package:" + getPackageName())))) {
            open(new Intent(Settings.ACTION_MANAGE_ALL_FILES_ACCESS_PERMISSION));
        }
    }

    private boolean open(Intent intent) {
        try {
            startActivity(intent);
            return true;
        } catch (ActivityNotFoundException | SecurityException e) {
            Log.w(TAG, "Nothing opens " + intent, e);
            return false;
        }
    }

    // The game runs inside this app, so what it asks for has to be allowed here.
    private void start() {
        PackageInfo game = game();
        if (game == null) {
            check(false);
            return;
        }
        SharedPreferences seen = getPreferences(MODE_PRIVATE);
        List<String> ask = new ArrayList<>();
        if (game.requestedPermissions != null && !seen.getBoolean("asked", false)) {
            for (String permission : game.requestedPermissions) {
                if (checkSelfPermission(permission) != PackageManager.PERMISSION_GRANTED) ask.add(permission);
            }
        }
        seen.edit().putBoolean("asked", true).apply();
        if (ask.isEmpty()) launch();
        else askForGame.launch(ask.toArray(new String[0]));
    }

    private void launch() {
        PackageInfo game = game();
        if (game == null) return;
        if (GlobalMetadata.isEncrypted(game.applicationInfo) && !GlobalMetadata.hasValidOverride(GAME)) {
            new AlertDialog.Builder(this).setTitle("Hydralum can't open this version")
                    .setMessage("This version of Among Us is locked, and Hydralum needs an update before it can start it.")
                    .setPositiveButton("OK", null).show();
            return;
        }
        SharedPreferences saved = getPreferences(MODE_PRIVATE);
        boolean quick = QuickStart.next(saved, last(), updated());
        saved.edit().putLong(STARTED, System.currentTimeMillis()).apply();
        Intent intent = new Intent(this, BootstrapActivity.class)
                .putExtra(BootstrapActivity.EXTRA_QUICK, quick)
                .putExtra(BootstrapActivity.EXTRA_TARGET_PACKAGE, GAME)
                .addFlags(Intent.FLAG_ACTIVITY_NO_ANIMATION | Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        startActivity(intent);
        finish();
    }

    private ModFiles.Start last() {
        long started = getPreferences(MODE_PRIVATE).getLong(STARTED, 0);
        File bepInEx = new File(Utilities.getExternalFusionCoreDirectory(GAME, null), "BepInEx");
        return CrashDetector.OUT_OF_MEMORY.equals(ended(started)) ? ModFiles.Start.NONE : ModFiles.lastStart(new File(bepInEx, "LogOutput.log"), started).result();
    }

    private long updated() {
        try {
            return getPackageManager().getPackageInfo(getPackageName(), 0).lastUpdateTime;
        } catch (PackageManager.NameNotFoundException e) {
            return 0;
        }
    }

    // ---- Signing in ----------------------------------------------------------------------------------

    private String accountState(Account.Saved account) {
        if (MicroG.account(this) != null) {
            return account != null && account.works() ? "Signed in. It renews by itself."
                    : MicroG.wrong() == null ? "Renewing your sign-in..."
                    : MicroG.wrong() + (MicroG.problem() == MicroG.Problem.INTERNET ? " It tries again when the game starts." : " Sign in again for free chat.");
        }
        return account == null ? "Not signed in. Needed for free chat."
                : !account.works() ? "Your sign-in has expired. Sign in again for free chat."
                : "Signed in. Expires in " + account.minutes() + " min.";
    }

    // said: what went wrong with a sign-in shared from the browser, or empty
    private void openAccount(String wrong) {
        File file = Account.file(this);
        LinearLayout box = column();
        box.setPadding(dp(24), dp(12), dp(24), 0);
        TextView state = text("", 15, TEXT, true), email = text("", 13, MUTED, false), said = text("", 14, WARN, false);
        TextView signOut = button("Sign Out", CONTROL, 14);
        Runnable update = () -> {
            Account.Saved account = Account.read(file);
            state.setText(accountState(account));
            state.setTextColor(account == null ? TEXT : account.works() ? GOOD : WARN);
            email.setText(account == null ? "" : account.email());
            email.setVisibility(email.length() == 0 ? View.GONE : View.VISIBLE);
            signOut.setVisibility(account == null && MicroG.account(this) == null ? View.GONE : View.VISIBLE);
        };
        box.addView(state, wide());
        box.addView(email, wide());
        TextView microG = button("Sign In with microG", RED, 14);
        microG.setOnClickListener(v -> {
            said.setText("");
            MicroGActivity.open(this);
        });
        tall(box, microG);
        TextView steps = text("""
                If microG doesn't work, use a link. It lasts an hour:
                1. Tap Open Sign-In and sign in on Innersloth's site.
                2. After signing in, do one of these:
                \u2022 Copy the page's URL, come back and tap Paste & Save.
                \u2022 Or tap Share in the browser's menu, then Hydralum.""", 14, MUTED, false);
        steps.setPadding(0, dp(14), 0, dp(4));
        box.addView(steps, wide());

        TextView site = button("Open Sign-In", CONTROL, 14), paste = button("Paste & Save", CONTROL, 14);
        site.setOnClickListener(v -> {
            said.setText("");
            if (!open(new Intent(Intent.ACTION_VIEW, Uri.parse(Account.SIGN_IN)))) said.setText("No browser could be opened.");
        });
        paste.setOnClickListener(v -> {
            try {
                Account.save(file, takeCopied());
                MicroG.forget(this);
                said.setText("");
            } catch (Account.Refused | IOException e) {
                said.setText(e.getMessage());
            }
            update.run();
            check(false);
        });
        signOut.setOnClickListener(v -> {
            try {
                MicroG.forget(this);
                Account.signOut(file);
                said.setText("");
            } catch (IOException e) {
                said.setText(e.getMessage());
            }
            update.run();
            check(false);
        });
        for (TextView view : new TextView[]{site, paste, signOut}) tall(box, view);
        said.setPadding(0, dp(10), 0, 0);
        box.addView(said, wide());
        update.run();
        said.setText(wrong);

        ScrollView fits = new ScrollView(this);         // only moves when it doesn't fit
        fits.setVerticalScrollBarEnabled(false);
        fits.addView(box);
        accountWindow = update;
        new AlertDialog.Builder(this).setTitle("Innersloth Account").setView(fits).setPositiveButton("Close", null)
                .setOnDismissListener(dialog -> accountWindow = null).show();
    }

    private void tall(LinearLayout box, TextView button) {
        button.setMinHeight(dp(44));
        box.addView(button, gap());
    }

    // Also clears it: whoever has that address can use the account.
    private String takeCopied() {
        ClipboardManager board = getSystemService(ClipboardManager.class);
        ClipData copied = board == null ? null : board.getPrimaryClip();
        if (copied == null || copied.getItemCount() == 0) return "";
        String text = String.valueOf(copied.getItemAt(0).coerceToText(this));
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) board.clearPrimaryClip();
        else board.setPrimaryClip(ClipData.newPlainText("", ""));
        return text;
    }

    // ---- Mods ----------------------------------------------------------------------------------------

    // The Mods tab in Edit Files shows these
    List<File> mods(boolean ours) {
        return report == null ? List.of() : ours ? report.ours : report.mods;
    }

    /** What happened with the last one that was added or deleted, or empty. */
    String modsSaid() {
        return modsSaid;
    }

    void pickMod() {
        modsSaid = "";
        try {
            pickMod.launch(new String[]{"*/*"});        // phones don't know what a .dll is
        } catch (ActivityNotFoundException e) {
            modsSaid = "This phone has no app to pick files with.";
            FilesDialog.showMods();
        }
    }

    void removeMod(File mod) {
        changeMods((bepInEx, ours) -> {
            ModFiles.removeMod(bepInEx, ours, mod);
            return "";
        });
    }

    private void addMod(Uri file) {
        changeMods((bepInEx, ours) -> {
            try (InputStream in = getContentResolver().openInputStream(file)) {
                if (in == null) throw new IOException("That file couldn't be opened.");
                return "Added " + String.join(", ", ModFiles.addMod(bepInEx, ours, AddFontActivity.nameOf(this, file, "Mod.dll"), in))
                        + ". It loads the next time you start the game.";
            }
        });
    }

    private interface Change {
        String make(File bepInEx, List<ModFiles.Item> ours) throws IOException;
    }

    private void changeMods(Change change) {
        worker.execute(() -> {
            String said;
            try (InputStream bundle = getAssets().open("hydralum.zip")) {
                synchronized (FILES) {
                    said = change.make(new File(Utilities.getExternalFusionCoreDirectory(GAME, null), "BepInEx"), ModFiles.read(bundle));
                }
            } catch (IOException | RuntimeException e) {
                Log.e(TAG, "Could not change the mods", e);
                said = e instanceof IOException && e.getMessage() != null ? e.getMessage() : "That didn't work.";
            }
            String message = said;
            runOnUiThread(() -> {
                if (isDestroyed()) return;
                modsSaid = message;
                check(false);
            });
        });
    }

    private LinearLayout.LayoutParams gap() {
        LinearLayout.LayoutParams at = wide();
        at.topMargin = dp(8);
        return at;
    }

    // ---- Uninstalling --------------------------------------------------------------------------------

    private void askToUninstall() {
        boolean canClean = canWrite();
        LinearLayout box = column();
        box.setPadding(dp(24), dp(12), dp(24), 0);
        box.addView(text(canClean ? "Among Us stays on your phone."
                : "Hydralum has no file access, so its files stay on your phone. Allow it first to remove them too.", 14, MUTED, false));
        RadioGroup choice = new RadioGroup(this);
        RadioButton keep = choice(choice, "Keep my settings", "They come back if you reinstall. You'll need to sign in again.");
        choice(choice, "Wipe everything", report != null && !report.otherMods ? "Settings, player history and the game's saved settings."
                : "Settings, player history, other mods in Hydralum's folder and the game's saved settings.");
        choice.check(keep.getId());
        if (canClean) box.addView(choice, wide());
        ScrollView fits = new ScrollView(this);         // only moves when huge text doesn't fit
        fits.setVerticalScrollBarEnabled(false);
        fits.addView(box);
        new AlertDialog.Builder(this).setTitle("Uninstall Hydralum?").setView(fits)
                .setNegativeButton("Cancel", null)
                .setPositiveButton("Uninstall", (dialog, which) -> {
                    if (canClean) uninstall(choice.getCheckedRadioButtonId() == keep.getId());
                    else askAndroidToUninstall();
                }).show();
    }

    private RadioButton choice(RadioGroup group, String title, String note) {
        SpannableString words = new SpannableString(title + "\n" + note);
        words.setSpan(new ForegroundColorSpan(MUTED), title.length(), words.length(), 0);
        words.setSpan(new RelativeSizeSpan(0.85f), title.length(), words.length(), 0);
        RadioButton view = new RadioButton(this);
        view.setId(View.generateViewId());
        view.setText(words);
        view.setTextSize(16);
        view.setTextColor(TEXT);
        view.setPadding(dp(8), dp(10), 0, dp(10));
        group.addView(view, wide());
        return view;
    }

    private boolean installed(String app) {
        try {
            getPackageManager().getPackageInfo(app, 0);
            return true;
        } catch (PackageManager.NameNotFoundException e) {
            return false;
        }
    }

    // Once the app is gone nothing can clean up after it, so its files go first.
    private void uninstall(boolean keepSettings) {
        if (worker.isShutdown()) return;
        button.setText("Removing Files...");
        button.setEnabled(false);
        trash.setEnabled(false);
        worker.execute(() -> {
            String problem = null;
            try {
                List<ModFiles.Item> items;
                try (InputStream in = getAssets().open("hydralum.zip")) {
                    items = ModFiles.read(in);
                }
                File folder = Utilities.getExternalFusionCoreDirectory(GAME, null), all = folder.getParentFile();
                synchronized (FILES) {
                    ModFiles.remove(folder, items, keepSettings);
                    File[] logs = all.listFiles((dir, name) -> name.startsWith("java_crash_") || name.startsWith("exit_info_"));
                    if (logs != null) for (File log : logs) log.delete();
                    all.delete();       // only works when it's empty
                }
            } catch (Exception e) {
                Log.e(TAG, "Uninstall cleanup failed", e);
                problem = String.valueOf(e.getMessage());
            }
            String failed = problem;
            runOnUiThread(() -> {
                if (isDestroyed()) return;
                trash.setEnabled(true);
                if (failed == null) {
                    askAndroidToUninstall();
                    return;
                }
                new AlertDialog.Builder(this).setTitle("Some files are left").setMessage(failed + ".")
                        .setNegativeButton("Cancel", (dialog, which) -> check(false))
                        .setOnCancelListener(dialog -> check(false))
                        .setPositiveButton("Uninstall Anyway", (dialog, which) -> askAndroidToUninstall()).show();
            });
        });
    }

    // Closes this screen too: coming back to it would put the files in place again while Android removes the app.
    private void askAndroidToUninstall() {
        Uri app = Uri.parse("package:" + getPackageName());
        if (open(new Intent(Intent.ACTION_DELETE, app)) || open(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, app))) finish();
        else check(false);
    }

    // ---- The report ----------------------------------------------------------------------------------

    private void share() {
        new AlertDialog.Builder(this)
                .setTitle("Share Report")
                .setMessage("It says what went wrong. It can contain player names and friend codes, so only send it to whoever gave you Hydralum.")
                .setNegativeButton("Cancel", null)
                .setPositiveButton("Share", (dialog, which) -> {
                    if (!worker.isShutdown()) worker.execute(this::makeReport);
                }).show();
    }

    private void makeReport() {
        try {
            File file = new File(getCacheDir(), "report/hydralum-report.txt");
            File folder = file.getParentFile();
            if (!folder.isDirectory() && !folder.mkdirs()) throw new IOException("No room for the report");
            try (FileOutputStream out = new FileOutputStream(file)) {
                StringBuilder text = new StringBuilder("Hydralum " + BuildConfig.VERSION_NAME + "\n" + Build.MANUFACTURER + " " + Build.MODEL
                        + ", Android " + Build.VERSION.RELEASE + ", " + String.join(" ", Build.SUPPORTED_ABIS) + ", " + memory() + "\n\n");
                if (report != null) for (Row row : report.rows) text.append(row.mark()).append("  ").append(row.title()).append(": ").append(row.text()).append('\n');
                out.write(text.toString().getBytes(StandardCharsets.UTF_8));
                append(out, StartLog.file(this), 1 << 18);
                append(out, StartLog.previous(this), 1 << 18);
                append(out, MicroG.log(this), 1 << 16);
                if (canWrite()) {
                    append(out, new File(Utilities.getExternalFusionCoreDirectory(GAME, null), "BepInEx/LogOutput.log"), 3 << 20);
                    append(out, newestCrash(), 1 << 20, true);
                    append(out, new File(Utilities.getExternalFusionCoreDirectory(GAME, null), "BepInEx/" + ModFiles.LAST_LOG), 1 << 20);
                }
            }
            Uri uri = FileProvider.getUriForFile(this, getPackageName() + ".report", file);
            Intent send = new Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_STREAM, uri)
                    .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            send.setClipData(ClipData.newRawUri("report", uri));
            runOnUiThread(() -> open(Intent.createChooser(send, "Share Report")));
        } catch (Exception e) {
            Log.e(TAG, "Report failed", e);
            runOnUiThread(() -> {
                if (!isDestroyed()) new AlertDialog.Builder(this).setMessage("The report could not be made: " + e.getMessage()).setPositiveButton("OK", null).show();
            });
        }
    }

    private static File newestCrash() {
        File[] files = CrashDetector.saved(Utilities.getExternalFusionCoreDirectory(null, null));
        return files.length == 0 ? null : files[0];
    }

    // The end of a long file says more than its start.
    private static void append(FileOutputStream out, File file, int most) throws IOException {
        append(out, file, most, false);
    }

    // A log matters most at its end, a crash file at its start
    private static void append(FileOutputStream out, File file, int most, boolean start) throws IOException {
        if (file == null || !file.isFile()) return;
        out.write(("\n\n===== " + file.getName() + " =====\n").getBytes(StandardCharsets.UTF_8));
        try (RandomAccessFile in = new RandomAccessFile(file, "r")) {
            in.seek(start ? 0 : Math.max(0, in.length() - most));
            byte[] end = new byte[(int) Math.min(in.length(), most)];
            in.readFully(end);
            out.write(MenuFiles.hideTokens(new String(end, StandardCharsets.UTF_8)).getBytes(StandardCharsets.UTF_8));
        }
    }

    // ---- The screen ----------------------------------------------------------------------------------

    private void build() {
        getWindow().setStatusBarColor(BACK);
        getWindow().setNavigationBarColor(BACK);

        // Not too wide on a tablet; a phone on its side has more width than height to spare
        LinearLayout root = new LinearLayout(this) {
            @Override
            protected void onMeasure(int width, int height) {
                int most = dp(View.MeasureSpec.getSize(height) < dp(520) ? 960 : 620);
                // The trash can sits in the screen's corner: the big button makes room for it when it reaches that far
                boolean apart = View.MeasureSpec.getSize(width) - getPaddingRight() - dp(54) >= Math.min(View.MeasureSpec.getSize(width), most);
                ((LinearLayout.LayoutParams) button.getLayoutParams()).rightMargin = apart ? 0 : dp(54 + 10);
                super.onMeasure(View.MeasureSpec.makeMeasureSpec(Math.min(View.MeasureSpec.getSize(width), most), View.MeasureSpec.EXACTLY), height);
            }
        };
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(BACK);
        root.setPadding(dp(20), dp(20), dp(20), dp(20));
        Utilities.applyWindowInsets(root, dp(20));

        LinearLayout head = new LinearLayout(this);
        head.setGravity(Gravity.CENTER_VERTICAL);
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.hydralum_logo);
        head.addView(logo, new LinearLayout.LayoutParams(dp(52), dp(52)));
        LinearLayout names = column();
        names.setPadding(dp(14), 0, 0, 0);
        names.addView(text("Hydralum", 22, TEXT, true));
        names.addView(text("Android " + BuildConfig.VERSION_NAME, 13, MUTED, false));
        head.addView(names);
        root.addView(head);

        page = new FitPage(this);
        LinearLayout.LayoutParams fill = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 0, 1);
        fill.setMargins(0, dp(16), 0, dp(12));
        root.addView(page, fill);

        button = button(Next.CHECKING.label, RED, 17);
        button.setMinHeight(dp(54));
        button.setOnClickListener(v -> next());
        root.addView(button, wide());

        LinearLayout middle = new LinearLayout(this);
        middle.setGravity(Gravity.CENTER_HORIZONTAL);
        middle.setBackgroundColor(BACK);
        middle.addView(root, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));

        trash = new ImageView(this);
        trash.setImageResource(R.drawable.ic_trash);
        trash.setScaleType(ImageView.ScaleType.CENTER);
        trash.setBackground(new RippleDrawable(ColorStateList.valueOf(0x33FFFFFF), box(CONTROL), null));
        trash.setContentDescription("Uninstall Hydralum");
        trash.setFocusable(true);
        trash.setOnClickListener(v -> askToUninstall());
        FrameLayout corner = new FrameLayout(this);
        corner.setPadding(dp(20), dp(20), dp(20), dp(20));
        Utilities.applyWindowInsets(corner, dp(20));
        corner.addView(trash, new FrameLayout.LayoutParams(dp(54), dp(54), Gravity.BOTTOM | Gravity.RIGHT));

        FrameLayout screen = new FrameLayout(this);
        screen.addView(middle);
        screen.addView(corner);
        setContentView(screen);
    }

    private void show(Report r) {
        report = r;
        page.clear();
        for (Row row : r.rows) {
            LinearLayout card = new LinearLayout(this);
            card.setGravity(Gravity.CENTER_VERTICAL);
            card.setPadding(dp(14), dp(11), dp(14), dp(11));
            card.setBackground(box(CARD));
            int color = switch (row.mark()) {
                case GOOD -> GOOD;
                case WARN -> WARN;
                case BAD -> BAD;
                case WAIT -> MUTED;
            };
            String sign = switch (row.mark()) {
                case GOOD -> "✓";
                case WARN -> "!";
                case BAD -> "✕";
                case WAIT -> "–";
            };
            TextView mark = text(sign, 18, color, true);
            mark.setGravity(Gravity.CENTER);
            card.addView(mark, new LinearLayout.LayoutParams(dp(24), ViewGroup.LayoutParams.WRAP_CONTENT));
            LinearLayout words = column();
            words.setPadding(dp(12), 0, 0, 0);
            words.addView(text(row.title(), 15, TEXT, true));
            if (!row.text().isEmpty()) words.addView(text(row.text(), 13, MUTED, false));
            card.addView(words, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1));
            if (row.title().equals(ACCOUNT)) {
                TextView change = button(r.account, CONTROL, 14);
                change.setMinHeight(dp(40));
                change.setOnClickListener(v -> openAccount(""));
                LinearLayout.LayoutParams at = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT);
                at.leftMargin = dp(10);
                card.addView(change, at);
            }
            page.card(card);
        }

        if (r.updateGame) small("Update Among Us", this::openStore);
        if (r.filesChanged) small("Restore Hydralum Files", () -> check(true));
        if (r.trouble) small("Share Report", this::share);
        if (r.files) small("Edit Files", () -> {
            modsSaid = "";
            FilesDialog.open(this, "");
        });

        FilesDialog.showMods();
        button.setText(r.next.label);
        button.setEnabled(r.next != Next.PHONE);
        button.setAlpha(button.isEnabled() ? 1f : 0.5f);
    }

    private void small(String label, Runnable action) {
        TextView view = button(label, CONTROL, 14);
        view.setMinHeight(dp(44));
        view.setOnClickListener(v -> action.run());
        page.button(view);
    }

    private TextView button(String label, int color, int size) {
        TextView view = text(label, size, Color.WHITE, true);
        view.setGravity(Gravity.CENTER);
        view.setPadding(dp(12), dp(8), dp(12), dp(8));
        view.setBackground(new RippleDrawable(ColorStateList.valueOf(0x33FFFFFF), box(color), null));
        view.setClickable(true);
        view.setFocusable(true);
        return view;
    }

    private TextView text(String value, int size, int color, boolean bold) {
        TextView view = new TextView(this);
        view.setText(value);
        view.setTextSize(size);
        view.setTextColor(color);
        if (bold) view.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        return view;
    }

    private GradientDrawable box(int color) {
        GradientDrawable box = new GradientDrawable();
        box.setColor(color);
        box.setCornerRadius(dp(8));
        return box;
    }

    private LinearLayout column() {
        LinearLayout view = new LinearLayout(this);
        view.setOrientation(LinearLayout.VERTICAL);
        return view;
    }

    private static LinearLayout.LayoutParams wide() {
        return new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
    }

    private int dp(float value) {
        return Math.round(value * getResources().getDisplayMetrics().density);
    }
}
