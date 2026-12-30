package dev.allofus.fusioncore.setup;

import android.accounts.AccountManager;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.widget.Toast;

import java.io.IOException;

import dev.allofus.fusioncore.BuildConfig;

/** Signs in with microG: picks the Google account, and lets microG ask what it needs to. Also opened by the menu. */
public final class MicroGActivity extends Activity {
    private static final int PICK = 1, ASK = 2;
    private static final String NAME = "name", FIXING = "fixing";

    private String name;
    // fixing: microG's own sign-in was opened. away: and it's in front now.
    private boolean fixing, away;
    private boolean stay;       // a dialog closed, but there's more to come

    /** The menu calls this, from the game's own thread. */
    public static void open(Activity from) {
        from.startActivity(new Intent().setClassName(BuildConfig.APPLICATION_ID, MicroGActivity.class.getName()));
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) {
            name = state.getString(NAME);
            fixing = away = state.getBoolean(FIXING);
            return;     // the picker or microG's window is already open
        }
        String app = MicroG.app(this);
        if (app == null) {
            tell("Get microG first", "microG is a free app that keeps you signed in. Install it, then come back and tap Sign In with microG again.\n\nGet it from the page this opens. Other versions of microG may not work.")
                    .setNegativeButton("Cancel", null)
                    .setPositiveButton("Get microG", (dialog, which) -> start(new Intent(Intent.ACTION_VIEW, Uri.parse(MicroG.SITE)), 0)).show();
            return;
        }
        name = MicroG.account(this);
        if (name != null && MicroG.problem() == MicroG.Problem.LOGIN) tellToFix(MicroG.wrong());
        else pick();
    }

    private void pick() {
        String app = MicroG.app(this);
        if (app == null) finish();
        else start(AccountManager.newChooseAccountIntent(null, null, new String[]{MicroG.accountType(app)}, null, null, null, null), PICK);
    }

    private void tellToFix(String wrong) {
        tell("Sign in to microG again", wrong + "\n\nTap Fix Sign-In, sign in to " + name + ", then come back here.")
                .setNegativeButton("Cancel", null)
                .setNeutralButton("Other Account", (dialog, which) -> {
                    stay = true;
                    pick();
                })
                .setPositiveButton("Fix Sign-In", (dialog, which) -> {
                    stay = true;
                    fix();
                }).show();
    }

    // microG's own page for signing in to that account again. It doesn't say when it's done, so coming back is what counts.
    private void fix() {
        String app = MicroG.app(this);
        if (app == null) {
            finish();
            return;
        }
        Intent login = new Intent().setClassName(app, "org.microg.gms.auth.login.LoginActivity")
                .putExtra("re_auth_account", new android.accounts.Account(name, MicroG.accountType(app)));
        fixing = true;
        for (Intent one : new Intent[]{login, getPackageManager().getLaunchIntentForPackage(app)}) {
            try {
                if (one == null) continue;
                startActivity(one);
                MicroG.note(this, "Opened microG to sign in again");
                return;
            } catch (ActivityNotFoundException | SecurityException ignored) {
            }
        }
        fixing = false;
        Toast.makeText(this, "Open microG and sign in to your account again.", Toast.LENGTH_LONG).show();
        finish();
    }

    @Override
    protected void onPause() {
        super.onPause();
        away = fixing;
    }

    @Override
    protected void onResume() {
        super.onResume();
        if (!fixing || !away) return;
        fixing = away = false;
        signIn(true);
    }

    @Override
    protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);
        state.putString(NAME, name);
        state.putBoolean(FIXING, fixing);
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request == PICK) name = result == RESULT_OK && data != null ? data.getStringExtra(AccountManager.KEY_ACCOUNT_NAME) : null;
        // microG's permission window says "cancelled" even after Allow, so asking again is what tells
        if (name == null) {
            finish();
            return;
        }
        signIn(request == PICK);
    }

    private void signIn(boolean mayAsk) {
        AlertDialog waiting = new AlertDialog.Builder(this, android.R.style.Theme_DeviceDefault_Dialog_Alert).setMessage("Signing in...").setCancelable(false)
                .setNegativeButton("Cancel", (dialog, which) -> finish()).show();
        new Thread(() -> {
            MicroG.Answer answer = MicroG.ask(this, name);
            runOnUiThread(() -> {
                if (isDestroyed() || isFinishing()) return;     // cancelled
                waiting.dismiss();
                if (answer.ask() != null && mayAsk) {
                    start(answer.ask(), ASK);
                    return;
                }
                String wrong = answer.wrong();
                if (answer.signIn() != null) {
                    try {
                        Account.save(Account.file(this), answer.signIn());
                        MicroG.use(this, name);
                        MicroG.note(this, "Signed in with microG");
                        Toast.makeText(this, "Signed in. It renews by itself.", Toast.LENGTH_LONG).show();
                        finish();
                        return;
                    } catch (Account.Refused | IOException e) {
                        wrong = "microG's sign-in couldn't be used.";
                        MicroG.note(this, "What microG gave couldn't be used: " + e.getClass().getSimpleName());
                    }
                }
                if (answer.problem() == MicroG.Problem.LOGIN) {
                    tellToFix(wrong);
                    return;
                }
                tell("microG didn't work", wrong + "\n\nTry again, or sign in with a link instead.").setPositiveButton("OK", null).show();
            });
        }).start();
    }

    private void start(Intent window, int request) {
        try {
            if (request == 0) startActivity(window);
            else startActivityForResult(window, request);
        } catch (ActivityNotFoundException | SecurityException e) {
            Toast.makeText(this, request == 0 ? "No browser could be opened." : "microG's window couldn't be opened.", Toast.LENGTH_LONG).show();
            finish();
        }
    }

    private AlertDialog.Builder tell(String title, String message) {
        return new AlertDialog.Builder(this, android.R.style.Theme_DeviceDefault_Dialog_Alert).setTitle(title).setMessage(message).setOnDismissListener(dialog -> {
            if (!stay) finish();
            stay = false;
        });
    }
}
