package dev.allofus.fusioncore.setup;

import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.ServiceConnection;
import android.content.pm.PackageManager;
import android.net.ConnectivityManager;
import android.net.NetworkCapabilities;
import android.os.Bundle;
import android.os.IBinder;
import android.os.Parcel;
import android.os.RemoteException;
import android.util.Log;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Date;
import java.util.List;
import java.util.Locale;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.FutureTask;
import java.util.concurrent.Semaphore;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.TimeoutException;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * The same sign-in as Account, but from microG, an app the player signs in to Google with once. It gives a new one
 * whenever it's asked, so nobody has to sign in again every hour. Google only gives them to Among Us, so this needs a microG
 * that reads SPOOFED_PACKAGE_NAME in the manifest. The official one doesn't. What it gives is never logged.
 */
public final class MicroG {
    static final String SITE = "https://morphe.software/microg";
    private static final String TAG = "HydralumMicroG";
    private static final String[] APPS = {"app.morphe.android.gms", "app.revanced.android.gms"};
    // The game's own number at Google, also in Shared/AccountLogin.cs
    private static final String FOR_THE_GAME = "audience:server:client_id:229679017402-kjalm0imngijq5q4vhesmsvqqgm2h5t7.apps.googleusercontent.com";
    // com.google.android.auth.IAuthManagerService
    private static final String SERVICE = "com.google.android.auth.IAuthManagerService";
    static final int GET = IBinder.FIRST_CALL_TRANSACTION, CLEAR = GET + 1;

    /** How long a sign-in should still last when the game starts, and when it's renewed while playing. */
    static final long FRESH = 50, LOW = 15;

    /** LOGIN: the player has to sign in to Google again, in microG. INTERNET: it can work later without doing anything. */
    enum Problem {NONE, LOGIN, INTERNET, OTHER}

    /** One of: the sign-in, a window of microG's that asks the player something, or what went wrong. */
    record Answer(String signIn, Intent ask, String wrong, Problem problem) {
        static Answer wrong(String why, Problem problem) {
            return new Answer(null, null, why, problem);
        }
    }

    // microG waits for Google without a limit, so this has one. Milliseconds.
    static long limit = 20_000;
    // Those that never got an answer are still waiting
    private static final Semaphore ROOM = new Semaphore(4);
    private static final int MOST_LINES = 80;
    private static final Object LOG = new Object();

    private static volatile String wrong;
    private static volatile Problem problem = Problem.NONE;
    private static final AtomicBoolean keeping = new AtomicBoolean();

    private MicroG() {
    }

    /** null when there's none this works with. */
    static String app(Context context) {
        for (String app : APPS) {
            try {
                if (context.getPackageManager().getApplicationInfo(app, 0).enabled) return app;
            } catch (PackageManager.NameNotFoundException ignored) {
            }
        }
        return null;
    }

    static String accountType(String app) {
        return app.substring(0, app.length() - ".android.gms".length());
    }

    // Next to the sign-in: Shared/AccountLogin.cs looks for it, and removes it when signing out
    static File file(Context context) {
        return new File(context.getNoBackupFilesDir(), "hydralum-microg.txt");
    }

    /** The Google account in use, or null when microG isn't. */
    static String account(Context context) {
        try {
            File file = file(context);
            String name = file.isFile() ? new String(Files.readAllBytes(file.toPath()), StandardCharsets.UTF_8).trim() : "";
            return name.isEmpty() ? null : name;
        } catch (IOException e) {
            return null;
        }
    }

    static void use(Context context, String account) throws IOException {
        wrong = null;
        problem = Problem.NONE;
        Files.write(file(context).toPath(), account.getBytes(StandardCharsets.UTF_8));
    }

    static void forget(Context context) {
        wrong = null;
        problem = Problem.NONE;
        file(context).delete();
    }

    /** Why it couldn't renew the last time, or null. */
    static String wrong() {
        return wrong;
    }

    static Problem problem() {
        return problem;
    }

    /** What happened with the sign-in, for the reports. Next to it: Menu/Game/Errors.cs reads it too. */
    static File log(Context context) {
        return new File(context.getNoBackupFilesDir(), "hydralum-sign-in-log.txt");
    }

    // Never the sign-in or the account's name
    static void note(Context context, String what) {
        Log.i(TAG, what);
        synchronized (LOG) {
            try {
                File file = log(context);
                List<String> lines = file.isFile() ? new ArrayList<>(Files.readAllLines(file.toPath(), StandardCharsets.UTF_8)) : new ArrayList<>();
                // It tries every minute: the same again is only the last one's new time
                if (!lines.isEmpty() && lines.get(lines.size() - 1).endsWith("  " + what)) {
                    if (lines.size() > 1 && lines.get(lines.size() - 2).endsWith("  " + what)) lines.remove(lines.size() - 1);
                }
                lines.add(new SimpleDateFormat("MMM d HH:mm:ss", Locale.ROOT).format(new Date()) + "  " + what);
                if (lines.size() > MOST_LINES) lines = lines.subList(lines.size() - MOST_LINES, lines.size());
                Files.write(file.toPath(), lines, StandardCharsets.UTF_8);
            } catch (IOException | RuntimeException e) {
                Log.w(TAG, "The sign-in log could not be written: " + e.getClass().getSimpleName());
            }
        }
    }

    private static boolean online(Context context) {
        try {
            ConnectivityManager internet = context.getSystemService(ConnectivityManager.class);
            NetworkCapabilities about = internet.getNetworkCapabilities(internet.getActiveNetwork());
            return about != null && about.hasCapability(NetworkCapabilities.NET_CAPABILITY_VALIDATED);
        } catch (RuntimeException e) {
            return true;        // can't tell
        }
    }

    // microG says NetworkError for nearly everything
    private static Answer noAnswer(Context context, boolean late) {
        if (!online(context)) return Answer.wrong("You're offline.", Problem.INTERNET);
        return late ? Answer.wrong("Google took too long to answer.", Problem.INTERNET)
                : Answer.wrong("microG's Google login may have expired.", Problem.LOGIN);
    }

    /** Waits for microG and the internet, so never on the main thread. */
    static Answer ask(Context context, String account) {
        return ask(context, account, null);
    }

    /** old: one it shouldn't give again, or null. */
    private static Answer ask(Context context, String account, String old) {
        String app = app(context);
        if (app == null) return Answer.wrong("microG isn't installed.", Problem.OTHER);
        Context all = context.getApplicationContext();
        if (!ROOM.tryAcquire()) {
            note(all, "Not asked: the last ones are still waiting for microG");
            return noAnswer(all, true);
        }
        FutureTask<Answer> work = new FutureTask<>(() -> askNow(all, app, account, old));
        Thread one = new Thread(() -> {
            try {
                work.run();
            } finally {
                ROOM.release();
            }
        }, "hydralum-microg");
        one.setDaemon(true);
        one.start();
        try {
            return work.get(limit, TimeUnit.MILLISECONDS);
        } catch (TimeoutException e) {
            work.cancel(true);
            note(all, "No answer after " + limit / 1000 + " s" + (online(all) ? "" : ", offline"));
            return noAnswer(all, true);
        } catch (InterruptedException e) {
            work.cancel(true);
            Thread.currentThread().interrupt();
            return Answer.wrong("microG didn't answer.", Problem.OTHER);
        } catch (ExecutionException e) {
            note(all, "Asking microG failed: " + e.getCause().getClass().getSimpleName());
            return Answer.wrong("microG didn't answer.", Problem.OTHER);
        }
    }

    private static Answer askNow(Context all, String app, String account, String old) {
        CompletableFuture<IBinder> found = new CompletableFuture<>();
        ServiceConnection connection = new ServiceConnection() {
            @Override
            public void onServiceConnected(ComponentName name, IBinder service) {
                found.complete(service);
            }

            @Override
            public void onNullBinding(ComponentName name) {
                found.cancel(false);
            }

            @Override
            public void onServiceDisconnected(ComponentName name) {
            }
        };
        try {
            Intent service = new Intent().setComponent(new ComponentName(app, "com.google.android.gms.auth.GetToken"));
            if (!all.bindService(service, connection, Context.BIND_AUTO_CREATE)) {
                note(all, "microG's service couldn't be opened");
                return Answer.wrong("microG didn't answer.", Problem.OTHER);
            }
            IBinder microG = found.get(10, TimeUnit.SECONDS);
            if (old != null) call(microG, CLEAR, all, old, null);
            Answer answer = get(microG, all, account);
            // microG keeps them for an hour, so this one can be almost over
            if (answer.signIn != null && !lasts(answer.signIn, FRESH)) {
                call(microG, CLEAR, all, answer.signIn, null);
                answer = get(microG, all, account);
            }
            return answer;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            return Answer.wrong("microG didn't answer.", Problem.OTHER);
        } catch (Exception e) {
            note(all, "microG didn't answer: " + e.getClass().getSimpleName());
            return Answer.wrong("microG didn't answer.", Problem.OTHER);
        } finally {
            try {
                all.unbindService(connection);
            } catch (IllegalArgumentException ignored) {        // was never bound
            }
        }
    }

    private static boolean lasts(String signIn, long minutes) {
        try {
            return Account.check(signIn).minutes() >= minutes;
        } catch (Account.Refused e) {
            return false;
        }
    }

    private static Answer get(IBinder microG, Context context, String account) throws RemoteException {
        Bundle said = call(microG, GET, context, account, FOR_THE_GAME);
        if (said == null) {
            note(context, "microG gave an empty answer");
            return Answer.wrong("microG didn't answer.", Problem.OTHER);
        }
        String signIn = said.getString("authtoken");
        if (signIn != null && !signIn.isEmpty()) return new Answer(signIn, null, null, Problem.NONE);
        said.setClassLoader(Intent.class.getClassLoader());
        Intent ask = said.getParcelable("userRecoveryIntent");
        if (ask != null) {
            note(context, "microG wants to ask for permission");
            return new Answer(null, ask, "microG needs your permission.", Problem.OTHER);
        }
        String error = String.valueOf(said.getString("Error"));
        note(context, "microG said no: " + error + (online(context) ? "" : ", offline"));
        return error.equals("NetworkError") || error.equals("BadAuthentication") ? noAnswer(context, false) : Answer.wrong("microG said no (" + error + ").", Problem.OTHER);
    }

    // text: the account's name, or the sign-in to clear
    private static Bundle call(IBinder microG, int what, Context context, String text, String scope) throws RemoteException {
        Bundle about = new Bundle();
        about.putString("clientPackageName", context.getPackageName());
        about.putString("androidPackageName", context.getPackageName());
        about.putBoolean("suppressProgressScreen", true);
        Parcel data = Parcel.obtain(), reply = Parcel.obtain();
        try {
            data.writeInterfaceToken(SERVICE);
            data.writeString(text);
            if (what == GET) data.writeString(scope);
            data.writeInt(1);
            about.writeToParcel(data, 0);
            microG.transact(what, data, reply, 0);
            reply.readException();
            return reply.readInt() == 0 ? null : Bundle.CREATOR.createFromParcel(reply);
        } finally {
            data.recycle();
            reply.recycle();
        }
    }

    /** Gets a new sign-in when microG is in use and the saved one lasts less than this. False when one was needed and didn't come. */
    static synchronized boolean renew(Context context, long minutes) {
        String account = account(context);
        if (account == null) return true;
        File file = Account.file(context);
        Account.Saved saved = Account.read(file);
        if (saved != null && saved.minutes() >= minutes) return true;
        return replace(context, account, file);
    }

    // microG goes by the phone's clock too, so it could give the same one again
    private static boolean replace(Context context, String account, File file) {
        String old = null;
        try {
            if (file.isFile()) old = Account.text(file);
        } catch (IOException ignored) {
        }
        Answer answer = ask(context, account, old == null || old.isEmpty() ? null : old);
        if (!account.equals(account(context))) return true;     // signed out meanwhile
        String why = answer.wrong;
        Problem what = answer.problem;
        if (answer.signIn != null) {
            try {
                note(context, "Renewed, lasts " + Account.save(file, answer.signIn).minutes() + " min");
            } catch (IOException | Account.Refused e) {
                why = "microG's sign-in couldn't be used. Check your phone's clock.";
                what = Problem.OTHER;
                note(context, "What microG gave couldn't be used: " + e.getClass().getSimpleName());
            }
        }
        wrong = why;
        problem = what;
        return why == null;
    }

    /** The game calls this when its sign-in was refused although it looked fine. */
    public static void refused(Context context, String signIn) {
        Context all = context.getApplicationContext();
        Thread one = new Thread(() -> replaceRefused(all, signIn), "hydralum-sign-in-refused");
        one.setDaemon(true);
        one.start();
    }

    private static synchronized void replaceRefused(Context context, String signIn) {
        String account = account(context);
        File file = Account.file(context);
        try {
            if (account == null || !file.isFile() || !Account.text(file).equals(signIn)) return;     // there's a newer one already
        } catch (IOException e) {
            return;
        }
        note(context, "The game's sign-in was refused, getting a new one");
        replace(context, account, file);
    }

    /** From when the game starts until it's closed. */
    public static void keepSignedIn(Context context) {
        if (!keeping.compareAndSet(false, true)) return;     // no lock: the game waits for this, and a renewal can take long
        Context all = context.getApplicationContext();
        Thread keeper = new Thread(() -> {
            try {
                while (true) {
                    TimeUnit.MINUTES.sleep(renew(all, LOW) ? 1 : 5);
                }
            } catch (InterruptedException ignored) {
            }
        }, "hydralum-sign-in");
        keeper.setDaemon(true);
        keeper.start();
    }

    /** Before the game starts, so it has a sign-in that lasts. */
    public static Thread prepare(Context context) {
        Thread one = new Thread(() -> renew(context, FRESH), "hydralum-sign-in-first");
        one.setDaemon(true);
        one.start();
        return one;
    }

    /** Only when the saved sign-in is almost over. The game starts without one if this takes too long. */
    public static void await(Context context, Thread one) throws InterruptedException {
        Account.Saved saved = Account.read(Account.file(context));
        if (saved == null || saved.minutes() < LOW) one.join(12_000);
    }
}
