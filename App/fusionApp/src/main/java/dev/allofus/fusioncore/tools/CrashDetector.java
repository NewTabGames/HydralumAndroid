package dev.allofus.fusioncore.tools;

import android.app.ActivityManager;
import android.app.ApplicationExitInfo;
import android.content.Context;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.Environment;
import android.util.Log;

import androidx.annotation.RequiresApi;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileWriter;
import java.io.IOException;
import java.io.InputStreamReader;
import java.nio.ByteBuffer;
import java.nio.charset.CharacterCodingException;
import java.nio.charset.CodingErrorAction;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;

public class CrashDetector {
    public static final String TAG = "CrashDetector";

    public static void init(Context context) {
        setupUncaughtExceptionHandler(context);

        ActivityManager activityManager = context.getSystemService(ActivityManager.class);
        if (activityManager == null) {
            Log.e(TAG, "failed to get activity manager");
            return;
        }

        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return;
        File folder = Utilities.getExternalFusionCoreDirectory(null, null);
        for (var exitInfo : activityManager.getHistoricalProcessExitReasons(context.getPackageName(), 0, 4)) {
            String what = whatHappened(exitInfo);
            // Named after when it happened, so opening the app again doesn't save it twice
            var outputFile = new File(folder, "exit_info_" + exitInfo.getTimestamp() + ".txt");
            if (what == null || outputFile.exists() || savedAlready(folder, exitInfo.getTimestamp())) continue;
            writeExitInfo(context, exitInfo, what, outputFile);
            Log.i(TAG, "wrote exit info log to " + outputFile.getAbsolutePath());
        }
        keepNewest(folder);
    }

    /** What went wrong, in words, or null when the game was just closed. */
    @RequiresApi(api = Build.VERSION_CODES.R)
    public static String whatHappened(ApplicationExitInfo exit) {
        boolean inUse = exit.getImportance() <= ActivityManager.RunningAppProcessInfo.IMPORTANCE_FOREGROUND;
        return switch (exit.getReason()) {
            case ApplicationExitInfo.REASON_CRASH -> "The app crashed.";
            case ApplicationExitInfo.REASON_CRASH_NATIVE -> "The game crashed.";
            case ApplicationExitInfo.REASON_ANR -> "The game stopped responding.";
            case ApplicationExitInfo.REASON_LOW_MEMORY -> inUse ? OUT_OF_MEMORY : null;
            // Phones that can't tell the reason only say that something ended it (signal 9)
            case ApplicationExitInfo.REASON_SIGNALED -> inUse && exit.getStatus() == 9 && !ActivityManager.isLowMemoryKillReportSupported() ? OUT_OF_MEMORY : null;
            default -> null;
        };
    }
    public static final String OUT_OF_MEMORY = "The phone ran out of memory, so Android closed the game.";

    public static File[] saved(File folder) {
        File[] files = folder.listFiles((dir, name) -> name.matches("(java_crash|exit_info)_\\d+\\.txt"));
        if (files == null) return new File[0];
        java.util.Arrays.sort(files, java.util.Comparator.comparingLong(CrashDetector::when).reversed());
        return files;
    }

    private static long when(File file) {
        try {
            return Long.parseLong(file.getName().replaceAll("\\D", ""));
        } catch (NumberFormatException e) {
            return 0;
        }
    }

    // The app's own handler already wrote this one, with more in it
    private static boolean savedAlready(File folder, long time) {
        for (File file : saved(folder)) if (file.getName().startsWith("java_crash_") && Math.abs(when(file) - time) < 10_000) return true;
        return false;
    }

    private static void keepNewest(File folder) {
        File[] files = saved(folder);
        for (int i = 10; i < files.length; i++) files[i].delete();
    }

    // What the game wrote before it ended. Its next start overwrites that file.
    private static String gameLog(long ended) {
        File log = new File(Utilities.getExternalFusionCoreDirectory(dev.allofus.fusioncore.setup.SetupActivity.GAME, null), "BepInEx/LogOutput.log");
        if (!log.isFile() || Math.abs(log.lastModified() - ended) > 10 * 60_000) return "";
        try (var in = new java.io.RandomAccessFile(log, "r")) {
            in.seek(Math.max(0, in.length() - 20_000));
            byte[] end = new byte[(int) Math.min(in.length(), 20_000)];
            in.readFully(end);
            return "=".repeat(50) + "\nThe end of the game's log:\n" + dev.allofus.fusioncore.setup.MenuFiles.hideTokens(new String(end, StandardCharsets.UTF_8)) + "\n";
        } catch (java.io.IOException e) {
            Log.e(TAG, "failed to read the game's log", e);
            return "";
        }
    }

    private static void setupUncaughtExceptionHandler(Context context) {
        Thread.UncaughtExceptionHandler defaultHandler = Thread.getDefaultUncaughtExceptionHandler();

        Thread.setDefaultUncaughtExceptionHandler((thread, throwable) -> {
            try {
                File fusionFolder = Utilities.getExternalFusionCoreDirectory(null, null);
                File outputFile = new File(fusionFolder, "java_crash_" + System.currentTimeMillis() + ".txt");

                try (FileWriter writer = new FileWriter(outputFile, false)) {
                    writer.write("Hydralum Java Crash Log:\n");
                    writer.write("What happened: The app crashed: " + throwable.toString().split("\n")[0] + "\n");
                    writer.write(buildDeviceData(context));
                    writer.write("=".repeat(50) + "\n");
                    writer.write("Thread: " + thread.getName() + " (ID: " + thread.getId() + ")\n");
                    writer.write("Exception Stack Trace:\n");
                    writer.write(Log.getStackTraceString(throwable));
                }
                Log.i(TAG, "Saved uncaught Java crash trace to " + outputFile.getAbsolutePath());
            } catch (Exception e) {
                Log.e(TAG, "Failed to write uncaught Java exception log", e);
            }

            if (defaultHandler != null) {
                defaultHandler.uncaughtException(thread, throwable);
            }
        });
    }

    private static String buildDeviceData(Context context) {
        PackageInfo packageInfo = null;
        try {
            packageInfo = context.getPackageManager().getPackageInfo(context.getPackageName(), 0);
        } catch (PackageManager.NameNotFoundException e) {
            Log.e(TAG, "failed to get packageinfo");
        }

        var sb = new StringBuilder()
                .append("API Level: ").append(Build.VERSION.SDK_INT).append("\n")
                .append("Android Version: ").append(Build.VERSION.RELEASE).append("\n")
                .append("Device Model: ").append(Build.MODEL).append("\n")
                .append("Manufacturer: ").append(Build.MANUFACTURER).append("\n")
                .append("Brand: ").append(Build.BRAND).append("\n")
                .append("Product: ").append(Build.PRODUCT).append("\n")
                .append("Device: ").append(Build.DEVICE).append("\n")
                .append("Hardware: ").append(Build.HARDWARE).append("\n")
                .append("Board: ").append(Build.BOARD).append("\n")
                .append("Bootloader: ").append(Build.BOOTLOADER).append("\n")
                .append("Type: ").append(Build.TYPE).append("\n")
                .append("Fingerprint: ").append(Build.FINGERPRINT).append("\n");

        if (packageInfo != null) {
            sb.append("Package Name: ").append(packageInfo.packageName).append("\n")
                    .append("Version Name: ").append(packageInfo.versionName).append("\n")
                    .append("Version Code: ").append(packageInfo.versionCode).append("\n");
        }

        return sb.toString();
    }

    @RequiresApi(api = Build.VERSION_CODES.R)
    private static void writeExitInfo(Context context, ApplicationExitInfo exitInfo, String what, File outputFile) {
        try (var writer = new FileWriter(outputFile, false)) {
            writer.write("Hydralum Exit Log:\n");
            writer.write("What happened: " + what + "\n");
            writer.write(buildDeviceData(context));
            writer.write("=".repeat(50) + "\n");
            writer.write(exitInfo.toString() + "\n");
            writer.write(dotnetSaid(exitInfo.getPid()));
            writer.write(gameLog(exitInfo.getTimestamp()));
            if (what.equals(OUT_OF_MEMORY)) return;

            // ApplicationExitInfo does NOT provide trace streams for REASON_CRASH (Java exceptions)
            if (exitInfo.getReason() == ApplicationExitInfo.REASON_CRASH) {
                writer.write("Note: Java runtime crashes do not populate ApplicationExitInfo trace streams.\n");
                writer.write("Description: " + exitInfo.getDescription() + "\n");
                return;
            }

            var inputStream = exitInfo.getTraceInputStream();
            if (inputStream == null) {
                writer.write("failed to get trace input stream\n");
                Log.e(TAG, "No trace input stream");
                return;
            }

            byte[] rawBytes;
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                rawBytes = inputStream.readAllBytes();
            } else {
                rawBytes = new byte[inputStream.available()];
                var read = inputStream.read(rawBytes);
                if (read < 0) {
                    writer.write("failed to read trace input stream\n");
                    Log.e(TAG, "No trace input stream bytes");
                    return;
                }
            }
            if (rawBytes == null || rawBytes.length == 0) {
                writer.write("failed to read trace input stream\n");
                Log.e(TAG, "No trace input stream bytes");
                return;
            }

            writer.write("=".repeat(50) + "\n");
            writer.write("Tombstone / Trace Data:\n");

            var decoded = tryDecodeAsUtf8(rawBytes);
            if (decoded != null) {
                writer.write(decoded);
            } else {
                var tombstoneDecoded = dev.allofus.fusioncore.proto.TombstoneProtos.Tombstone.parseFrom(rawBytes);
                writer.write(crashedThread(tombstoneDecoded));
                writer.write(tombstoneDecoded.toString());
            }

        } catch (Exception e) {
            Log.e(TAG, "failed to extract exit info data", e);
        }
    }

    // .NET says why it ended the game, with the code that ran, but only in the phone's log. An app can read its own part of it.
    static String dotnetSaid(int pid) {
        List<String> lines = new ArrayList<>();
        try {
            Process logcat = new ProcessBuilder("logcat", "-d", "-v", "threadtime", "-b", "main,crash", "DOTNET:V", "libc:F", "*:S").redirectErrorStream(true).start();
            try (var reader = new BufferedReader(new InputStreamReader(logcat.getInputStream(), StandardCharsets.UTF_8))) {
                for (String line; (line = reader.readLine()) != null; ) if (isFrom(line, pid)) lines.add(line);
            } finally {
                logcat.destroy();
            }
        } catch (IOException e) {
            Log.w(TAG, "The phone's log could not be read", e);
        }
        if (lines.isEmpty()) return "";
        // The reason is at the start, and the rest can be very long
        return "What .NET said:\n" + String.join("\n", lines.subList(0, Math.min(lines.size(), 400))) + "\n" + "=".repeat(50) + "\n";
    }

    // "12-28 22:19:36.454 29626  5499 F libc    : ..."
    static boolean isFrom(String line, int pid) {
        String[] part = line.trim().split("\\s+", 4);
        return part.length == 4 && part[2].equals(String.valueOf(pid));
    }

    /** What the thread that crashed was doing. The whole file has it too, but after thousands of lines. */
    static String crashedThread(dev.allofus.fusioncore.proto.TombstoneProtos.Tombstone tombstone) {
        var thread = tombstone.getThreadsMap().get(tombstone.getTid());
        if (thread == null) return "";
        var text = new StringBuilder("Crashed thread: " + thread.getName() + ", " + tombstone.getSignalInfo().getName() + " " + tombstone.getAbortMessage() + "\n");
        for (var frame : thread.getCurrentBacktraceList()) {
            text.append(String.format(java.util.Locale.ROOT, "  %08x  %s  %s (file offset %x)\n", frame.getRelPc(), frame.getFileName().replaceAll(".*/", ""),
                    frame.getFunctionName(), frame.getFileMapOffset()));
        }
        return text + "=".repeat(50) + "\n";
    }

    private static String tryDecodeAsUtf8(byte[] bytes) {
        try {
            var decoder = StandardCharsets.UTF_8.newDecoder()
                    .onMalformedInput(CodingErrorAction.REPORT)
                    .onUnmappableCharacter(CodingErrorAction.REPORT);
            return decoder.decode(ByteBuffer.wrap(bytes)).toString();
        } catch (CharacterCodingException e) {
            return null;
        }
    }
}