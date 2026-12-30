package dev.allofus.fusioncore.tools;

import static org.junit.Assert.*;

import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.nio.file.Files;
import java.util.zip.CRC32;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;
import java.util.zip.ZipOutputStream;

/** Installing a newer app over an older one, and what a normal start checks. */
@RunWith(RobolectricTestRunner.class)
public class UnpackedTest {
    @Rule public final TemporaryFolder temp = new TemporaryFolder();
    private File folder, note;

    @Before public void folders() throws IOException {
        folder = temp.newFolder("BepInEx");
        note = new File(temp.getRoot(), "app/unpacked/BepInEx.zip.txt");
    }

    private static byte[] zip(String... files) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        try (ZipOutputStream zip = new ZipOutputStream(out)) {
            zip.putNextEntry(new ZipEntry("plugins/"));
            for (int i = 0; i < files.length; i += 2) {
                byte[] bytes = files[i + 1].getBytes();
                CRC32 crc = new CRC32();
                crc.update(bytes);
                ZipEntry entry = new ZipEntry(files[i]);
                entry.setMethod(ZipEntry.STORED);
                entry.setSize(bytes.length);
                entry.setCrc(crc.getValue());
                zip.putNextEntry(entry);
                zip.write(bytes);
            }
        }
        return out.toByteArray();
    }

    // What Utilities.extractZipFromAssets does. True when the files had to be checked.
    private boolean start(byte[] zip, long appUpdated) throws IOException {
        Unpacked unpacked = new Unpacked(note, appUpdated, folder);
        if (unpacked.isCurrent()) return false;
        unpacked.forget();
        unpacked.save(Utilities.extractZipFromStream(new ZipInputStream(new ByteArrayInputStream(zip)), folder, "config/"), "config/");
        return true;
    }

    private String read(String name) throws IOException {
        return new String(Files.readAllBytes(new File(folder, name).toPath()));
    }

    private void write(String name, String text) throws IOException {
        Files.write(new File(folder, name).toPath(), text.getBytes());
    }

    @Test public void updatingTheAppReplacesTheFiles() throws IOException {
        byte[] old = zip("config/BepInEx.cfg", "standard", "core/a.dll", "plain a", "core/b.dll", "same");
        // The version before this one left files but no note
        Utilities.extractZipFromStream(new ZipInputStream(new ByteArrayInputStream(old)), folder, "config/");
        write("config/BepInEx.cfg", "the player's");
        write("plugins/Mine.dll", "another mod");

        byte[] now = zip("config/BepInEx.cfg", "standard", "core/a.dll", "compiled ahead", "core/b.dll", "same", "core/c.dll", "new");
        assertTrue(start(now, 2));
        assertEquals("compiled ahead", read("core/a.dll"));
        assertEquals("new", read("core/c.dll"));
        assertEquals("the player's", read("config/BepInEx.cfg"));
        assertEquals("another mod", read("plugins/Mine.dll"));

        assertFalse("nothing changed", start(now, 2));
        write("config/BepInEx.cfg", "changed by the player again");
        assertFalse(start(now, 2));

        // The next update, also when a file kept its size
        byte[] next = zip("config/BepInEx.cfg", "standard", "core/a.dll", "compiled AHEAD", "core/b.dll", "same", "core/c.dll", "new");
        assertTrue(start(next, 3));
        assertEquals("compiled AHEAD", read("core/a.dll"));
        assertEquals("changed by the player again", read("config/BepInEx.cfg"));
        assertFalse(start(next, 3));
    }

    // The app reads them from start to end, which stops early at an entry that isn't written the way that needs
    @Test public void theAppsOwnZipsCanBeUnpacked() throws IOException {
        for (String name : new String[]{"BepInEx-arm64.zip", "dotnet-arm64.zip"}) {
            File zip = new File("src/main/assets", name), to = temp.newFolder(name);
            java.util.List<String> all = new java.util.ArrayList<>();
            try (java.util.zip.ZipFile file = new java.util.zip.ZipFile(zip)) {
                file.stream().filter(e -> !e.isDirectory()).forEach(e -> all.add(e.getName()));
                assertTrue(name, all.size() > 40);
                try (ZipInputStream in = new ZipInputStream(new java.io.FileInputStream(zip))) {
                    assertEquals(all, Utilities.extractZipFromStream(in, to, null));
                }
                for (String one : all) assertEquals(one, file.getEntry(one).getSize(), new File(to, one).length());
                // Without these the same files would be written again after every update
                try (ZipInputStream in = new ZipInputStream(new java.io.FileInputStream(zip))) {
                    for (ZipEntry e; (e = in.getNextEntry()) != null; ) assertTrue(name + " " + e.getName(), e.getSize() >= 0 && e.getCrc() >= 0);
                }
            }
        }
    }

    @Test public void missingAndChangedFilesComeBack() throws IOException {
        byte[] zip = zip("config/BepInEx.cfg", "standard", "core/a.dll", "right");
        assertTrue(start(zip, 1));
        assertTrue(new File(folder, "core/a.dll").delete());
        assertTrue(start(zip, 1));
        assertEquals("right", read("core/a.dll"));

        write("core/a.dll", "wrong");
        assertTrue(new File(folder, "core/a.dll").setLastModified(1000));
        assertTrue(start(zip, 1));
        assertEquals("right", read("core/a.dll"));

        assertTrue(new File(folder, "config/BepInEx.cfg").delete());
        assertTrue(start(zip, 1));
        assertEquals("standard", read("config/BepInEx.cfg"));

        Files.write(note.toPath(), "broken".getBytes());
        assertTrue(start(zip, 1));
        assertFalse(start(zip, 1));
    }
}
