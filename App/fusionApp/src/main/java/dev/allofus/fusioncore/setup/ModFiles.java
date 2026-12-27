package dev.allofus.fusioncore.setup;

import java.io.BufferedReader;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.StandardCopyOption;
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
    private static final String REMOVED = "hydralum-removed.txt";  // ours that the player deleted
    private static final String SET_ASIDE = "old-files";
    private static final int MOST = 60 << 20;
    private static final String[] SETTINGS = {"Hydra", "Malum", "Hydralum", "com.mrd.hydramenu.cfg", "MalumMenuPlus.cfg",
            "com.newtabgames.hydralum.androidmenu.cfg"};       // in BepInEx/config

    public record Item(String path, byte[] bytes) {
        String name() { return path.substring(path.lastIndexOf('/') + 1); }
    }

    public static final class Placed {
        public int total;
        public final List<String> written = new ArrayList<>();     // new, updated or repaired
        public final List<String> changed = new ArrayList<>();     // replaced by hand since; left alone
        public final List<String> removed = new ArrayList<>();     // deleted by the player; not put back
        public final List<String> setAside = new ArrayList<>();    // extra copies of our files
        public final List<String> others = new ArrayList<>();      // other people's mods
        public final List<File> otherFiles = new ArrayList<>();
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
     * stays, and one that was deleted in the app stays away, unless force is on.
     */
    public static Placed place(File bepInEx, List<Item> items, boolean force) throws IOException {
        Placed result = new Placed();
        result.total = items.size();
        File state = new File(bepInEx, STATE);
        String id = id(items);
        boolean replace = force || !id.equals(text(state));

        List<String> removed = force ? List.of() : removed(bepInEx);
        if (force) new File(bepInEx, REMOVED).delete();
        for (Item item : items) {
            File target = new File(bepInEx, item.path());
            if (removed.contains(item.path()) && !target.exists()) {
                result.removed.add(item.name());
                continue;
            }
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

    private static List<String> removed(File bepInEx) throws IOException {
        String text = text(new File(bepInEx, REMOVED));
        return text == null ? List.of() : List.of(text.split("\n"));
    }

    /** Deletes a mod. One of Hydralum's own stays away until the player puts them back. */
    public static void removeMod(File bepInEx, List<Item> ours, File mod) throws IOException {
        for (Item item : ours) {
            if (!mod.equals(new File(bepInEx, item.path()))) continue;
            List<String> removed = new ArrayList<>(removed(bepInEx));
            if (!removed.contains(item.path())) removed.add(item.path());
            write(new File(bepInEx, REMOVED), String.join("\n", removed).getBytes(StandardCharsets.UTF_8));
        }
        if (!mod.delete() && mod.exists()) throw new IOException(mod.getName() + " couldn't be deleted.");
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
                result.otherFiles.add(file);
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

    // ---- Other people's mods -------------------------------------------------------------------------

    /** Copies a mod to the plugins folder: a .dll, or the ones in a .zip. The names of what was added. */
    public static List<String> addMod(File bepInEx, List<Item> ours, String name, InputStream in) throws IOException {
        byte[] all = read(in, "That file is too big for a mod.");
        List<Item> found = new ArrayList<>();
        if (all.length > 3 && all[0] == 'P' && all[1] == 'K') {
            List<Item> loose = new ArrayList<>();
            long size = 0;
            try (ZipInputStream zip = new ZipInputStream(new ByteArrayInputStream(all))) {
                for (ZipEntry entry; (entry = zip.getNextEntry()) != null; ) {
                    String path = entry.getName().replace('\\', '/').toLowerCase(Locale.ROOT);
                    // Some mods come with all of BepInEx, and only what's in plugins is the mod
                    if (entry.isDirectory() || !path.endsWith(".dll") || path.matches("(.*/)?(core|dotnet|patchers|interop|unity-libs)/.*")) continue;
                    Item item = new Item(entry.getName().replace('\\', '/'), read(zip, "That file is too big for a mod."));
                    if ((size += item.bytes().length) > MOST) throw new IOException("That file is too big for a mod.");
                    (path.matches("(.*/)?plugins/.*") ? found : loose).add(item);
                }
            }
            if (found.isEmpty()) found = loose;
        } else {
            found.add(new Item(name.replace('\\', '/'), all));
        }
        found.removeIf(item -> !isMod(item.bytes()));
        if (found.isEmpty()) throw new IOException("That isn't a mod. Pick a .dll file, or a .zip with one in it.");

        Placed now = new Placed();
        look(bepInEx, new File(bepInEx, "plugins"), ours, now, 0);
        List<String> added = new ArrayList<>();
        for (Item item : found) {
            // Downloading it twice makes "Name (1).dll", and both would load
            String clean = item.name().replaceFirst("(?i)\\.dll$", "").replaceFirst(" ?\\(\\d+\\)$", "").replaceAll("[^\\p{L}\\p{N} ._+-]", "_").trim();
            String file = (clean.replace(".", "").isEmpty() ? "Mod" : clean) + ".dll";
            boolean mine = false;
            for (Item one : ours) mine |= isCopyName(file, one.name());
            if (mine) continue;
            File to = new File(bepInEx, "plugins/" + file);
            for (File other : now.otherFiles) if (other.getName().equalsIgnoreCase(file)) to = other;
            write(to, item.bytes());
            added.add(to.getName());
        }
        if (added.isEmpty()) throw new IOException("Hydralum already comes with that one.");
        return added;
    }

    // A .dll made with .NET: others can't be loaded
    static boolean isMod(byte[] file) {
        int pe = number(file, 0x3C);
        if (file.length < 2 || file[0] != 'M' || file[1] != 'Z' || number(file, pe) != 0x4550) return false;
        int kind = number(file, pe + 24) & 0xFFFF, folders = pe + 24 + (kind == 0x20B ? 112 : 96);
        return (kind == 0x10B || kind == 0x20B) && number(file, folders + 14 * 8) > 0;
    }

    private static int number(byte[] file, int at) {
        if (at < 0 || at + 4 > file.length) return -1;
        return file[at] & 255 | (file[at + 1] & 255) << 8 | (file[at + 2] & 255) << 16 | (file[at + 3] & 255) << 24;
    }

    private static byte[] read(InputStream in, String tooBig) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        byte[] part = new byte[16384];
        for (int n; (n = in.read(part)) > 0; ) {
            if (out.size() + n > MOST) throw new IOException(tooBig);
            out.write(part, 0, n);
        }
        return out.toByteArray();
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
            for (String name : new String[]{"interop", "core", "cache", "unity-libs", SET_ASIDE, "LogOutput.log", LAST_LOG, STATE, REMOVED}) {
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

    static final String LAST_LOG = "LogOutput.previous.log";

    /** BepInEx empties its log at every start, and whoever had a problem has often started the game again before sending it. */
    public static void keepLastLog(File bepInEx) {
        File log = new File(bepInEx, "LogOutput.log");
        if (!log.isFile() || log.length() == 0) return;
        try {
            Files.move(log.toPath(), new File(bepInEx, LAST_LOG).toPath(), StandardCopyOption.REPLACE_EXISTING);
        } catch (IOException e) {
            android.util.Log.w("ModFiles", "The last log could not be kept", e);
        }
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
