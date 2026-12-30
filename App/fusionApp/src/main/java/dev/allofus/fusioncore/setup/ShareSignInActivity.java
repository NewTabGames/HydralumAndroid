package dev.allofus.fusioncore.setup;

import android.app.Activity;
import android.app.ActivityManager;
import android.app.AlertDialog;
import android.content.ComponentName;
import android.content.Intent;
import android.os.Bundle;
import android.widget.Toast;

import java.io.File;
import java.io.IOException;

import dev.allofus.fusioncore.BootstrapActivity;
import dev.allofus.fusioncore.SecondaryStubActivity;
import dev.allofus.fusioncore.StubActivity;

/**
 * Hydralum in the browser's Share list: takes the address of Innersloth's page after signing in, instead of copying and
 * pasting it. What's shared is never logged or handed on.
 */
public final class ShareSignInActivity extends Activity {
    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        CharSequence shared = getIntent().getCharSequenceExtra(Intent.EXTRA_TEXT);
        setIntent(new Intent());
        if (state != null || shared == null) {
            finish();
            return;
        }
        File file = Account.file(this);
        try {
            String signIn = Account.find(shared.toString());
            Account.Saved now = Account.read(file), next = Account.check(signIn);
            // Any app can share something here, so it never swaps to another account by itself
            if (now != null && now.works() && !now.email().equalsIgnoreCase(next.email())) {
                new AlertDialog.Builder(this, android.R.style.Theme_DeviceDefault_Dialog_Alert).setTitle("Change account?")
                        .setMessage("You're signed in as " + now.email() + ". Use " + next.email() + " instead?")
                        .setNegativeButton("Cancel", null)
                        .setPositiveButton("Change", (dialog, which) -> save(file, signIn))
                        .setOnDismissListener(dialog -> finish()).show();
                return;
            }
            save(file, signIn);
        } catch (Account.Refused e) {
            show(e.getMessage());
        }
        finish();
    }

    private void save(File file, String signIn) {
        try {
            Account.save(file, signIn);
            MicroG.forget(this);
            show(null);
        } catch (Account.Refused | IOException e) {
            show(e.getMessage());
        }
    }

    // Back to the game when it's open, otherwise to the sign-in window.
    private void show(String wrong) {
        ActivityManager.AppTask game = game();
        if (game != null) {
            Toast.makeText(this, wrong == null ? "Saved. The game signs in at the main menu." : wrong, Toast.LENGTH_LONG).show();
            game.moveToFront();
            return;
        }
        startActivity(new Intent(this, SetupActivity.class).putExtra(SetupActivity.EXTRA_ACCOUNT, wrong == null ? "" : wrong)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP));
    }

    private ActivityManager.AppTask game() {
        for (ActivityManager.AppTask task : getSystemService(ActivityManager.class).getAppTasks()) {
            ComponentName top = task.getTaskInfo().topActivity;
            if (top == null) continue;
            for (Class<?> one : new Class<?>[]{StubActivity.class, SecondaryStubActivity.class, BootstrapActivity.class}) {
                if (top.getClassName().equals(one.getName())) return task;
            }
        }
        return null;
    }
}
