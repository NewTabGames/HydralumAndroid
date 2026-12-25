package dev.allofus.fusioncore.setup;

import java.io.BufferedInputStream;
import java.io.BufferedOutputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.regex.Matcher;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;

/**
 * On its first start BepInEx makes about 100 files out of the game's code. That needs close to 3 GB of memory, so Android
 * closes the game on phones that don't have it. The app brings those files already made for the Among Us version it's
 * built for (tools/make-ready-files.ps1). For any other version BepInEx makes them itself, as before.
 * Uses no Android classes, so it can be tested on a PC.
 */
public final class ReadyMade {
    static final String MADE_FOR = "made-for.txt";              // first in the zip: MD5 of the game's libil2cpp.so
    private static final String NOTE = "assembly-hash.txt";     // where BepInEx keeps which game its files are for
    private static final String OURS = "ready-made ";

    private ReadyMade() {
    }

    /**
     * Puts the files in place if they're needed and right for this game. gameUpdated: when the game was last installed.
     * Returns true while the files in place are the app's; BepInEx must not check them then (see keep), because it
     * would compare them with a number it can only work out on the phone.
     */
    public static boolean place(File bepInEx, InputStream bundle, File gameCode, long gameUpdated) throws IOException {
        File folder = new File(bepInEx, "interop"), note = new File(folder, NOTE);
        try (ZipInputStream zip = new ZipInputStream(new BufferedInputStream(bundle))) {
            ZipEntry first = zip.getNextEntry();
            if (first == null || !MADE_FOR.equals(first.getName())) throw new IOException("The ready-made files are damaged");
            ByteArrayOutputStream made = new ByteArrayOutputStream();
            copy(zip, made);
            String madeFor = new String(made.toByteArray(), StandardCharsets.UTF_8).trim();

            String now = note.isFile() ? new String(Files.readAllBytes(note.toPath()), StandardCharsets.UTF_8).trim() : null;
            boolean ours = now != null && now.startsWith(OURS), sameGame = now != null && note.lastModified() >= gameUpdated;
            if (sameGame && (!ours || now.equals(OURS + madeFor))) return ours;

            if (!madeFor.equalsIgnoreCase(md5(gameCode))) {
                // Made for another version of the game: BepInEx has to start over
                if (ours) delete(folder);
                return false;
            }
            File part = new File(bepInEx, "interop.part");
            delete(part);
            if (!part.mkdirs()) throw new IOException("Could not create " + part.getName());
            unpack(zip, part);
            Files.write(new File(part, NOTE).toPath(), (OURS + madeFor).getBytes(StandardCharsets.UTF_8));
            delete(folder);
            if (!part.renameTo(folder)) throw new IOException("The ready-made files could not be put in place");
            return true;
        }
    }

    private static void unpack(ZipInputStream zip, File to) throws IOException {
        for (ZipEntry entry; (entry = zip.getNextEntry()) != null; ) {
            if (entry.isDirectory()) continue;
            String name = entry.getName();
            if (name.contains("/") || name.contains("\\") || name.contains("..")) throw new IOException("Unexpected file: " + name);
            try (OutputStream out = new BufferedOutputStream(new FileOutputStream(new File(to, name)))) {
                copy(zip, out);
            }
        }
    }

    // Not readAllBytes: that only exists since Android 13
    private static void copy(InputStream in, OutputStream out) throws IOException {
        byte[] buffer = new byte[64 * 1024];
        for (int n; (n = in.read(buffer)) > 0; ) out.write(buffer, 0, n);
    }

    /** Tells BepInEx to leave the files in place alone, or to make them again when the game changed. */
    public static void keep(File config, boolean ours) throws IOException {
        if (!config.isFile()) return;
        String text = new String(Files.readAllBytes(config.toPath()), StandardCharsets.UTF_8);
        String set = text.replaceAll("(?m)^(\\s*UpdateInteropAssemblies\\s*=\\s*)\\w+", "$1" + Matcher.quoteReplacement(String.valueOf(!ours)));
        if (set.equals(text)) return;
        File part = new File(config.getPath() + ".part");
        Files.write(part.toPath(), set.getBytes(StandardCharsets.UTF_8));
        if (!config.delete() || !part.renameTo(config)) throw new IOException("Could not replace " + config.getName());
    }

    static String md5(File file) throws IOException {
        try (InputStream in = new FileInputStream(file)) {
            MessageDigest digest = MessageDigest.getInstance("MD5");
            byte[] buffer = new byte[256 * 1024];
            for (int n; (n = in.read(buffer)) > 0; ) digest.update(buffer, 0, n);
            StringBuilder text = new StringBuilder();
            for (byte b : digest.digest()) text.append(String.format("%02x", b));
            return text.toString();
        } catch (NoSuchAlgorithmException e) {
            throw new IOException(e);
        }
    }

    private static void delete(File file) {
        File[] inside = file.listFiles();
        if (inside != null) for (File each : inside) delete(each);
        file.delete();
    }
}
