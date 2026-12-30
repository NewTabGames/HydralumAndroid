package dev.allofus.fusioncore.tools;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.List;

/**
 * Hydralum: remembers which files came out of a zip in the app, with their size and time, so a start doesn't have to read
 * them all again to see that they're still right. After an app update, or when a file is missing or changed, all are checked again.
 */
final class Unpacked {
    private final File note;
    private final String version;
    private final File folder;

    Unpacked(File note, long appUpdated, File folder) {
        this.note = note;
        this.folder = folder;
        version = appUpdated + " " + folder.getAbsolutePath();
    }

    boolean isCurrent() {
        if (!note.isFile()) return false;
        try {
            String[] lines = new String(Files.readAllBytes(note.toPath()), StandardCharsets.UTF_8).split("\n");
            if (lines.length < 2 || !lines[0].equals(version)) return false;
            for (int i = 1; i < lines.length; i++) {
                String[] part = lines[i].split(" ", 3);
                File file = new File(folder, part[2]);
                if (part[0].equals("-") ? !file.isFile() : !lines[i].equals(line(file, part[2]))) return false;
            }
            return true;
        } catch (IOException | RuntimeException e) {
            return false;
        }
    }

    /** keep: files under this path belong to the player and only have to be there. */
    void save(List<String> names, String keep) throws IOException {
        List<String> lines = new ArrayList<>(List.of(version));
        for (String name : names) lines.add(keep != null && name.startsWith(keep) ? "- - " + name : line(new File(folder, name), name));
        File parent = note.getParentFile();
        if (parent != null) parent.mkdirs();
        Files.write(note.toPath(), String.join("\n", lines).getBytes(StandardCharsets.UTF_8));
    }

    void forget() {
        note.delete();
    }

    private static String line(File file, String name) {
        return file.length() + " " + file.lastModified() + " " + name;
    }
}
