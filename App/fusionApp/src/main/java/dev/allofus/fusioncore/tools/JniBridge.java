package dev.allofus.fusioncore.tools;

import android.app.Activity;
import android.content.Context;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;
import android.view.View;
import android.widget.TextView;

import java.util.Locale;

import dev.allofus.fusioncore.R;

public class JniBridge {
    private static final String TAG = "JniBridge";

    private static final Handler handler = new Handler(Looper.getMainLooper());
    private static Runnable timerRunnable;

    public static void SetLoadingState(Activity activity, boolean enabled) {
        activity.runOnUiThread(() -> {
            View view = activity.findViewById(R.id.loader);
            if (view == null) {
                Log.e(TAG, "Could not set loading state, view is null!");
                return;
            }

            view.setVisibility(enabled ? View.VISIBLE : View.GONE);
            Log.i(TAG, "Set loading state to "+enabled);

            if (!enabled && timerRunnable != null) {
                handler.removeCallbacks(timerRunnable);
            }
        });
    }

    public static void SetLoadingText(Activity activity, String text) {
        activity.runOnUiThread(() -> {
            TextView view = activity.findViewById(R.id.loadingText);
            if (view == null) {
                Log.e(TAG, "Could not set loading text, view is null!");
                return;
            }

            view.setText(plain(view.getContext(), text));
            Log.i(TAG, "Set loading text to "+text);
            TextView time = activity.findViewById(R.id.loadingTime);
            if (time == null) return;

            // reset timer
            if (timerRunnable != null) {
                handler.removeCallbacks(timerRunnable);
            }

            timerRunnable = new Runnable() {
                private int elapsedSeconds = -1;

                @Override
                public void run() {
                    elapsedSeconds++;
                    int minutes = elapsedSeconds / 60;
                    int seconds = elapsedSeconds % 60;

                    time.setText(String.format(Locale.getDefault(), "%d:%02d", minutes, seconds));

                    handler.postDelayed(this, 1000);
                }
            };
            handler.post(timerRunnable);
        });
    }

    /** Hydralum: BepInEx's own steps, in words that say what is going on. */
    static String plain(Context context, String text) {
        int known = switch (text) {
            case "Running Preloader..." -> R.string.loading_preparing;
            case "Downloading Unity assemblies..." -> R.string.bootstrap_status_downloading_libunity;
            case "Running Cpp2IL..." -> R.string.loading_reading;
            case "Generating IL2CPP Interop files..." -> R.string.loading_building;
            case "Initialized Chainloader..." -> R.string.loading_game;
            case "Running Chainloader..." -> R.string.loading_menu;
            default -> 0;
        };
        if (known != 0) return context.getString(known);
        return text.startsWith("Loading ") ? context.getString(R.string.loading_plugin, text.substring("Loading ".length())) : text;
    }
}
