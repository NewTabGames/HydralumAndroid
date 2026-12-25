package dev.allofus.fusioncore.setup;

import java.io.BufferedReader;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import java.util.zip.CRC32;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;

/** Puts Hydralum's files in BepInEx and checks them. Uses no Android classes, so it can be tested on a PC. */
public final class ModFiles {
    private static final String STATE = "hydralum-files.txt";      // which build's files were placed last
    private static final String SET_ASIDE = "old-files";
    private static final String[] SETTINGS = {"Hydra", "Malum", "Hydralum", "com.mrd.hydramenu.cfg", "MalumMenuPlus.cfg",
            "com.newtabgames.hydralum.androidmenu.cfg"};       // in BepInEx/config

    public record Item(String path, byte[] bytes) {
        String name() { return path.substring(path.lastIndexOf('/') + 1); }
    }

    public static final class Placed {
        public int total;
        public final List<String> written = new ArrayList<>();     // new, updated or repaired
        public final List<String> changed = new ArrayList<>();     // replaced by hand since; left alone
        public final List<String> setAside = new ArrayList<>();    // extra copies of our files
        public final List<String> others = new ArrayList<>();      // other people's mods
    }

    private ModFiles() {
    }

    public static List<Item> read(InputStream zip) throws IOException {
        List<Item> items = new ArrayList<>();
        try (ZipInputStream in = new ZipInputStream(zip)) {
            for (ZipEntry entry; (entry = in.getNextEntry()) != null; ) {
                if (entry.isDirectory()) continue;
                ByteArrayOutputStream out = new ByteArrayOutputStream();
                byte[] buffer = new byte[64 * 1024];
                for (int n; (n = in.read(buffer)) > 0; ) out.write(buffer, 0, n);
                items.add(new Item(entry.getName(), out.toByteArray()));
            }
        }
        if (items.isEmpty()) throw new IOException("Hydralum's files are missing from the app");
        return items;
    }

    /**
     * Writes what is missing, broken or from an older version of the app. A working file that was swapped by hand
     * stays, unless force is on.
     */
    public static Placed place(File bepInEx, List<Item> items, boolean force) throws IOException {
        Placed result = new Placed();
        result.total = items.size();
        File state = new File(bepInEx, STATE);
        String id = id(items);
        boolean replace = force || !id.equals(text(state));

        for (Item item : items) {
            File target = new File(bepInEx, item.path());
            if (same(target, item.bytes())) continue;
            if (!replace && isDll(target)) {
                result.changed.add(item.name());
                continue;
            }
            write(target, item.bytes());
            if (!same(target, item.bytes())) throw new IOException(item.name() + " could not be saved");
            result.written.add(item.name());
        }
        for (String folder : new String[]{"plugins", "patchers"}) {
            look(bepInEx, new File(bepInEx, folder), items, result, 0);
        }
        if (replace) write(state, id.getBytes(StandardCharsets.UTF_8));
        return result;
    }

    // "HydraMenu (1).dll" or a copy in the wrong folder would load twice.
    private static void look(File bepInEx, File folder, List<Item> items, Placed result, int depth) throws IOException {
        File[] files = folder.listFiles();
        if (files == null) return;
        for (File file : files) {
            if (file.isDirectory()) {
                if (depth < 4) look(bepInEx, file, items, result, depth + 1);
                continue;
            }
            if (!file.getName().toLowerCase(Locale.ROOT).endsWith(".dll")) continue;
            boolean placed = false, copy = false;
            for (Item item : items) {
                if (file.equals(new File(bepInEx, item.path()))) placed = true;
                else if (isCopyName(file.getName(), item.name())) copy = true;
            }
            if (placed) continue;
            if (!copy) {
                result.others.add(file.getName());
                continue;
            }
            File aside = new File(bepInEx, SET_ASIDE);
            if (!aside.isDirectory() && !aside.mkdirs()) throw new IOException("Could not create " + aside.getName());
            File to = new File(aside, file.getName() + ".off");
            for (int i = 2; to.exists(); i++) to = new File(aside, file.getName() + "." + i + ".off");
            if (!file.renameTo(to)) throw new IOException("Could not move " + file.getName());
            result.setAside.add(file.getName());
        }
    }

    /**
     * Version 1.0.0 kept everything in FusionCore's folder. Moves it to Hydralum's own, once: the whole folder, or only
     * Hydralum's part of it when the real FusionCore is installed too (shared) and still needs the rest.
     */
    public static void moveOld(File old, File game, List<Item> items, boolean shared) throws IOException {
        File from = new File(old, "BepInEx"), config = new File(from, "config");
        if (!from.isDirectory() || new File(game, "BepInEx").exists()) return;
        boolean placed = new File(from, STATE).isFile();        // by this app, and not by hand for FusionCore
        if (!placed && !new File(config, "Hydralum").isDirectory()) return;
        if (!shared) {
            move(old, game);
            File before = old.getParentFile();
            File[] logs = before.listFiles((dir, name) -> name.startsWith("java_crash_") || name.startsWith("exit_info_"));
            if (logs != null) for (File log : logs) log.renameTo(new File(game.getParentFile(), log.getName()));
            before.delete();        // only works when it's empty
            return;
        }
        if (!placed) for (Item item : items) if (new File(from, item.path()).exists()) return;

        // Copied beside the new folder first, so a full phone or a closed app never leaves half of it
        File part = new File(game.getParentFile(), game.getName() + ".part");
        List<String> stuck = new ArrayList<>();
        delete(part, stuck);
        try {
            for (String name : SETTINGS) copy(new File(config, name), new File(part, "BepInEx/config/" + name));
            copy(new File(old, "PersistentData"), new File(part, "PersistentData"));
            File made = new File(part, "BepInEx");
            if (!made.isDirectory() && !made.mkdirs()) throw new IOException("Could not create " + made.getName());
            move(part, game);
        } catch (IOException e) {
            delete(part, stuck);
            throw e;
        }
        for (String name : SETTINGS) delete(new File(config, name), stuck);
        if (placed) {
            for (Item item : items) delete(new File(from, item.path()), stuck);
            delete(new File(from, STATE), stuck);
        }
    }

    private static void move(File from, File to) throws IOException {
        File parent = to.getParentFile();
        if (!parent.isDirectory() && !parent.mkdirs()) throw new IOException("Could not create " + parent.getName());
        to.delete();        // only works when it's empty
        if (!from.renameTo(to)) throw new IOException("Hydralum's files could not be moved to their new folder. Close Among Us and try again");
    }

    private static void copy(File from, File to) throws IOException {
        File[] inside = from.listFiles();
        if (inside != null) {
            if (!to.isDirectory() && !to.mkdirs()) throw new IOException("Could not create " + to.getName());
            for (File each : inside) copy(each, new File(to, each.getName()));
        } else if (from.isFile()) {
            File parent = to.getParentFile();
            if (!parent.isDirectory() && !parent.mkdirs()) throw new IOException("Could not create " + parent.getName());
            Files.copy(from.toPath(), to.toPath());
        }
    }

    /**
     * Clears the game's folder before an uninstall. keepSettings leaves the settings, the game's own saves and other
     * people's mods; everything else in there is made again on the next first start.
     */
    public static void remove(File game, List<Item> items, boolean keepSettings) throws IOException {
        List<String> stuck = new ArrayList<>();
        if (keepSettings) {
            File bepInEx = new File(game, "BepInEx");
            delete(new File(game, "Assets"), stuck);
            for (String name : new String[]{"interop", "core", "cache", "unity-libs", SET_ASIDE, "LogOutput.log", STATE}) {
                delete(new File(bepInEx, name), stuck);
            }
            for (Item item : items) delete(new File(bepInEx, item.path()), stuck);
        } else {
            delete(game, stuck);
        }
        if (!stuck.isEmpty()) throw new IOException(stuck.size() + (stuck.size() == 1 ? " file" : " files") + " could not be removed, like " + stuck.get(0));
    }

    private static void delete(File file, List<String> stuck) {
        File[] inside = Files.isSymbolicLink(file.toPath()) ? null : file.listFiles();
        if (inside != null) for (File each : inside) delete(each, stuck);
        if (!file.delete() && file.exists() && !file.isDirectory()) stuck.add(file.getName());
    }

    static boolean isCopyName(String file, String ours) {
        String base = ours.substring(0, ours.length() - 4);
        return Pattern.matches("(?i)(copy of )?" + Pattern.quote(base) + "( ?\\(\\d+\\)| ?- ?copy.*|_\\d+|-\\d+| copy.*)?\\.dll", file);
    }

    /** FusionCore ships this option on, and it breaks the first start. */
    public static void fixConfig(File config) throws IOException {
        String text = text(config);
        if (text == null) return;
        String fixed = text.replaceAll("(?m)^(\\s*DumpDummyAssemblies\\s*=\\s*)true\\b", "$1false");
        if (!fixed.equals(text)) write(config, fixed.getBytes(StandardCharsets.UTF_8));
    }

    /** FusionCore copies the game's data once and never again, so after a game update the old copy has to go. */
    public static boolean gameDataIsOld(File assets, long gameUpdated) {
        File marker = new File(assets, ".fusion_copied");
        return marker.isFile() && marker.lastModified() < gameUpdated;
    }

    public enum Start { NONE, LOADED, PLUGIN_FAILED, STOPPED }

    public record LastStart(Start result, String plugin) {
    }

    private static final Pattern FAILED = Pattern.compile("Error loading \\[([^\\]]+)");

    /** What BepInEx's log says about the last start. started: when Start was last tapped, or 0. */
    public static LastStart lastStart(File log, long started) {
        if (!log.isFile()) return new LastStart(started > 0 ? Start.STOPPED : Start.NONE, null);
        if (started > 0 && log.lastModified() + 5000 < started) return new LastStart(Start.STOPPED, null);
        boolean ready = false;
        try (BufferedReader reader = new BufferedReader(new InputStreamReader(new FileInputStream(log), StandardCharsets.UTF_8))) {
            for (String line; (line = reader.readLine()) != null; ) {
                Matcher failed = FAILED.matcher(line);
                if (failed.find()) return new LastStart(Start.PLUGIN_FAILED, failed.group(1).replaceAll("\\+[0-9a-f]+$", ""));
                if (line.contains("Hydralum Menu ready")) ready = true;
            }
        } catch (IOException e) {
            return new LastStart(Start.NONE, null);
        }
        return new LastStart(ready ? Start.LOADED : Start.STOPPED, null);
    }

    /** -1 when a is older than b, 1 when newer, 0 when equal. "2026.12.1" style. */
    public static int compareVersions(String a, String b) {
        String[] x = a.split("[^0-9]+"), y = b.split("[^0-9]+");
        for (int i = 0; i < Math.max(x.length, y.length); i++) {
            int c = Integer.compare(part(x, i), part(y, i));
            if (c != 0) return c;
        }
        return 0;
    }

    private static int part(String[] parts, int i) {
        try {
            return i < parts.length && !parts[i].isEmpty() ? Integer.parseInt(parts[i]) : 0;
        } catch (NumberFormatException e) {
            return 0;
        }
    }

    private static String id(List<Item> items) {
        CRC32 crc = new CRC32();
        for (Item item : items) {
            crc.update(item.path().getBytes(StandardCharsets.UTF_8));
            crc.update(item.bytes());
        }
        return Long.toHexString(crc.getValue());
    }

    private static boolean same(File file, byte[] bytes) throws IOException {
        return file.isFile() && file.length() == bytes.length && java.util.Arrays.equals(Files.readAllBytes(file.toPath()), bytes);
    }

    private static boolean isDll(File file) throws IOException {
        if (!file.isFile() || file.length() < 1024) return false;
        try (InputStream in = new FileInputStream(file)) {
            return in.read() == 'M' && in.read() == 'Z';
        }
    }

    private static String text(File file) throws IOException {
        return file.isFile() ? new String(Files.readAllBytes(file.toPath()), StandardCharsets.UTF_8) : null;
    }

    // Written beside the target and renamed, so a full disk or a closed app never leaves half a file.
    private static void write(File target, byte[] bytes) throws IOException {
        File parent = target.getParentFile();
        if (parent != null && !parent.isDirectory() && !parent.mkdirs()) throw new IOException("Could not create " + parent.getName());
        File part = new File(parent, target.getName() + ".part");
        try (FileOutputStream out = new FileOutputStream(part)) {
            out.write(bytes);
            out.getFD().sync();
        } catch (IOException e) {
            part.delete();
            throw e;
        }
        if (target.exists() && !target.delete() || !part.renameTo(target)) {
            part.delete();
            throw new IOException("Could not replace " + target.getName());
        }
    }
}
