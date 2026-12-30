package dev.allofus.fusioncore.tools;

import android.content.Context;
import android.util.Log;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.StandardCopyOption;
import java.util.Locale;

/**
 * Hydralum: every step of a start with its time, for the shared report. Each line is written at once, so after a crash the
 * last one says how far it came. Once .NET runs, HydralumAndroidFixes goes on in the same file (Patcher/StartLog.cs).
 */
public final class StartLog {
    public static final String FILE_VARIABLE = "HYDRALUM_START_LOG", TIME_VARIABLE = "HYDRALUM_START_TIME";
    private static final String TAG = "FusionCore";
    private static File file;
    private static long began;

    private StartLog() {
    }

    public static File file(Context context) {
        return new File(context.getFilesDir(), "start-log.txt");
    }

    public static File previous(Context context) {
        return new File(context.getFilesDir(), "start-log.previous.txt");
    }

    public static synchronized long begin(Context context, String about) {
        file = file(context);
        began = System.currentTimeMillis();
        try {
            if (file.isFile()) Files.move(file.toPath(), previous(context).toPath(), StandardCopyOption.REPLACE_EXISTING);
        } catch (IOException e) {
            Log.w(TAG, "The last start log could not be kept", e);
        }
        write(new java.util.Date(began) + "\n" + about + "\n");
        return began;
    }

    public static synchronized void step(String what) {
        Log.i(TAG, "Start: " + what);
        write(line(what));
    }

    public static synchronized void failed(String what, Throwable error) {
        Log.e(TAG, what, error);
        write(line("FAILED: " + what) + (error == null ? "" : Log.getStackTraceString(error) + "\n"));
    }

    private static String line(String what) {
        return String.format(Locale.ROOT, "%6.2f s  %s\n", (System.currentTimeMillis() - began) / 1000.0, what);
    }

    private static void write(String text) {
        if (file == null) return;
        try (FileOutputStream out = new FileOutputStream(file, true)) {
            out.write(text.getBytes(StandardCharsets.UTF_8));
        } catch (IOException e) {
            Log.w(TAG, "The start log could not be written", e);
        }
    }
}
