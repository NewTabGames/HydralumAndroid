package dev.allofus.fusioncore.setup;

import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.ServiceConnection;
import android.content.pm.PackageManager;
import android.os.Bundle;
import android.os.IBinder;
import android.os.Parcel;
import android.os.RemoteException;
import android.util.Log;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.TimeUnit;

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

    /** One of: the sign-in, a window of microG's that asks the player something, or what went wrong. */
    record Answer(String signIn, Intent ask, String wrong) {
        static Answer wrong(String why) {
            return new Answer(null, null, why);
        }
    }

    private static volatile String wrong;
    private static Thread keeper;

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
        Files.write(file(context).toPath(), account.getBytes(StandardCharsets.UTF_8));
    }

    static void forget(Context context) {
        wrong = null;
        file(context).delete();
    }

    /** Why it couldn't renew the last time, or null. */
    static String wrong() {
        return wrong;
    }

    /** Waits for microG and the internet, so never on the main thread. */
    static Answer ask(Context context, String account) {
        String app = app(context);
        if (app == null) return Answer.wrong("microG isn't installed.");
        Context all = context.getApplicationContext();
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
            if (!all.bindService(service, connection, Context.BIND_AUTO_CREATE)) return Answer.wrong("microG didn't answer.");
            IBinder microG = found.get(10, TimeUnit.SECONDS);
            Answer answer = get(microG, all, account);
            // microG keeps them for an hour, so this one can be almost over
            if (answer.signIn != null && !lasts(answer.signIn, FRESH)) {
                call(microG, CLEAR, all, answer.signIn, null);
                answer = get(microG, all, account);
            }
            return answer;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            return Answer.wrong("microG didn't answer.");
        } catch (Exception e) {
            Log.w(TAG, "No answer: " + e.getClass().getSimpleName());
            return Answer.wrong("microG didn't answer.");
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
        if (said == null) return Answer.wrong("microG didn't answer.");
        String signIn = said.getString("authtoken");
        if (signIn != null && !signIn.isEmpty()) return new Answer(signIn, null, null);
        said.setClassLoader(Intent.class.getClassLoader());
        Intent ask = said.getParcelable("userRecoveryIntent");
        if (ask != null) return new Answer(null, ask, "microG needs your permission.");
        String error = String.valueOf(said.getString("Error"));
        Log.w(TAG, "Refused: " + error);
        return Answer.wrong(error.equals("NetworkError") ? "microG couldn't reach Google, or isn't signed in to that account." : "microG said no (" + error + ").");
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
        Answer answer = ask(context, account);
        if (!account.equals(account(context))) return true;     // signed out meanwhile
        String why = answer.wrong;
        if (answer.signIn != null) {
            try {
                Log.i(TAG, "Renewed, lasts " + Account.save(file, answer.signIn).minutes() + " min");
            } catch (IOException | Account.Refused e) {
                why = "microG's sign-in couldn't be used.";
            }
        }
        wrong = why;
        return why == null;
    }

    /** From when the game starts until it's closed. */
    public static synchronized void keepSignedIn(Context context) {
        if (keeper != null) return;
        Context all = context.getApplicationContext();
        keeper = new Thread(() -> {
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
