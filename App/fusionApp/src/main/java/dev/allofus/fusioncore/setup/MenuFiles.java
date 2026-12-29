package dev.allofus.fusioncore.setup;

import android.util.JsonReader;
import android.util.JsonToken;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.RandomAccessFile;
import java.io.StringReader;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Map;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** The configs, logs and lists the menu keeps, for the file editor. Paths count from the BepInEx folder. */
public final class MenuFiles {
    /** One tab. Files the game would miss can't be removed here, only edited: the menu has its own buttons for those. */
    enum Group {
        SHAPES("Shapes", true, true, "config/Hydra/Shapes/*.json"),
        OUTFITS("Outfits", false, true, "config/Malum/Outfits/*.json"),
        THEMES("Themes", true, true, "config/Hydralum/Themes/*.txt"),
        CONFIGS("Configs", false, false, "config/Hydra/*.json"),
        PROFILES("Profiles", false, false, "config/Malum/Profiles/*.txt"),
        LOBBIES("Lobby Presets", true, true, "config/Malum/LobbySettings/*.txt"),
        LISTS("Blacklist", false, false, "config/Hydra/Blacklist/*.json", "config/Hydra/AntiBot/*.json"),
        CHATS("Chat Logs", false, true, "config/Malum/TextLogs/*.txt"),
        HISTORY("History", false, false, "config/Malum/PlayerHistory.txt", "config/Malum/LobbyHistory.txt", "config/Hydralum/ChatTranslations.json"),
        SETTINGS("Settings", false, false, "config/*.cfg"),
        LOG("Game Log", false, false, "LogOutput.log", ModFiles.LAST_LOG);

        final String label;
        final boolean rename, remove;
        final String[] where;

        Group(String label, boolean rename, boolean remove, String... where) {
            this.label = label;
            this.rename = rename;
            this.remove = remove;
            this.where = where;
        }

        boolean canEdit() {
            return this != LOG;
        }

        boolean holds(String path) {
            for (String one : where) {
                int star = one.indexOf('*');
                if (star < 0 ? path.equals(one) : path.startsWith(one.substring(0, star)) && path.endsWith(one.substring(star + 1))
                        && path.indexOf('/', star) < 0) return true;
            }
            return false;
        }

        boolean isIn(String folder) {
            for (String one : where) if (one.startsWith(folder + "/") && one.indexOf('/', folder.length() + 1) < 0) return true;
            return false;
        }

        // Newest first
        List<File> files(File bepInEx) {
            List<File> found = new ArrayList<>();
            for (String one : where) {
                File[] all = new File(bepInEx, one).getParentFile().listFiles(File::isFile);
                if (all != null) for (File file : all) if (holds(path(bepInEx, file)) && !found.contains(file)) found.add(file);
            }
            found.sort((a, b) -> Long.compare(b.lastModified(), a.lastModified()));
            return found;
        }
    }

    private static final Map<String, String> NAMES = Map.ofEntries(
            Map.entry("blacklist.json", "Blacklist"), Map.entry("whitelist.json", "Whitelist"), Map.entry("botlist.json", "Downloaded bot list"),
            Map.entry("recorded.json", "Recorded players"), Map.entry("custombots.json", "Bots you added"),
            Map.entry("PlayerHistory.txt", "Player history"), Map.entry("LobbyHistory.txt", "Lobby history"),
            Map.entry("ChatTranslations.json", "Chat translations"), Map.entry("MalumMenuPlus.cfg", "Malum"),
            Map.entry("com.newtabgames.hydralum.androidmenu.cfg", "Hydralum Menu"), Map.entry("BepInEx.cfg", "BepInEx"),
            Map.entry("LogOutput.log", "Latest log"), Map.entry(ModFiles.LAST_LOG, "The one before"));

    /** Longer ones are only shown, and only their end. A phone gets very slow typing in them. */
    static final int MOST = 300_000;
    private static final String BOM = "\uFEFF";
    // A sign-in, which the game writes into its own log
    private static final Pattern TOKEN = Pattern.compile("eyJ[\\w-]{8,}\\.[\\w-]+(\\.[\\w-]*)?");

    record Text(String text, boolean windows, boolean bom, boolean whole) {
    }

    private MenuFiles() {
    }

    static String path(File bepInEx, File file) {
        return file.getPath().substring(bepInEx.getPath().length() + 1).replace('\\', '/');
    }

    static String name(File file) {
        String known = NAMES.get(file.getName());
        int dot = file.getName().lastIndexOf('.');
        return known != null ? known : dot > 0 ? file.getName().substring(0, dot) : file.getName();
    }

    public static String hideTokens(String text) {
        return TOKEN.matcher(text).replaceAll("(sign-in hidden)");
    }

    static Text read(File file) throws IOException {
        byte[] bytes;
        boolean whole;
        try (RandomAccessFile in = new RandomAccessFile(file, "r")) {
            long length = in.length();
            whole = length <= MOST;
            in.seek(whole ? 0 : length - MOST);
            bytes = new byte[(int) Math.min(length, MOST)];
            in.readFully(bytes);
        }
        String text = new String(bytes, StandardCharsets.UTF_8);
        if (!whole) text = text.substring(text.indexOf('\n') + 1);
        boolean bom = text.startsWith(BOM), windows = text.contains("\r\n");
        return new Text((bom ? text.substring(1) : text).replace("\r\n", "\n"), windows, bom, whole);
    }

    // Through a second file, so a full phone can't leave half of one.
    static void write(File file, String text, Text before) throws IOException {
        if (before.windows()) text = text.replace("\r\n", "\n").replace("\n", "\r\n");
        if (before.bom()) text = BOM + text;
        File next = new File(file.getPath() + ".tmp");
        try (FileOutputStream out = new FileOutputStream(next)) {
            out.write(text.getBytes(StandardCharsets.UTF_8));
            out.getFD().sync();
        } catch (IOException e) {
            next.delete();
            throw e;
        }
        if (!next.renameTo(file)) {
            next.delete();
            throw new IOException("The file couldn't be replaced");
        }
    }

    /** Tells the running game which files to load again (Menu/Game/EditedFiles.cs). */
    static void tellGame(File bepInEx, File file) {
        String path = path(bepInEx, file);
        if (!path.startsWith("config/")) return;
        File list = new File(bepInEx, "config/Hydralum/edited-files.tmp");
        File folder = list.getParentFile();
        if (!folder.isDirectory() && !folder.mkdirs()) return;
        try (FileOutputStream out = new FileOutputStream(list, true)) {
            out.write((path.substring("config/".length()) + "\n").getBytes(StandardCharsets.UTF_8));
        } catch (IOException ignored) {
            // The game then only knows after a restart
        }
    }

    /** The line of the first mistake in a .json file, 0 if there is none. */
    static int mistake(File file, String text) {
        if (!file.getName().endsWith(".json")) return 0;
        try (JsonReader json = new JsonReader(new StringReader(text))) {
            json.setLenient(Group.SHAPES.holds("config/Hydra/Shapes/" + file.getName()) && "Shapes".equals(file.getParentFile().getName()));
            json.skipValue();
            if (json.peek() != JsonToken.END_DOCUMENT) return lines(text);
            return 0;
        } catch (IOException | IllegalStateException e) {
            Matcher line = Pattern.compile("line (\\d+)").matcher(String.valueOf(e.getMessage()));
            return line.find() ? Math.max(1, Math.min(Integer.parseInt(line.group(1)), lines(text))) : lines(text);
        }
    }

    private static int lines(String text) {
        return (int) text.chars().filter(c -> c == '\n').count() + 1;
    }

    /** Null when this can't be a file's name. */
    static String cleanName(String name) {
        name = name.replaceAll("[\\\\/:*?\"<>|\\p{Cntrl}]", "").trim();
        while (name.startsWith(".")) name = name.substring(1);
        return name.isEmpty() || name.length() > 60 ? null : name;
    }

    static List<Group> groups() {
        return Arrays.asList(Group.values());
    }
}
