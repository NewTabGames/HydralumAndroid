package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;

import org.junit.*;
import org.junit.rules.TemporaryFolder;

import java.io.*;
import java.nio.file.Files;
import java.util.*;
import java.util.zip.*;

public class ReadyMadeTest {
    @Rule public TemporaryFolder temp = new TemporaryFolder();
    private File bepInEx, game, note;
    private byte[] bundle;

    @Before public void start() throws IOException {
        bepInEx = new File(temp.getRoot(), "BepInEx");
        note = new File(bepInEx, "interop/assembly-hash.txt");
        game = temp.newFile("libil2cpp.so");
        Files.writeString(game.toPath(), "the game");
        bundle = zip(ReadyMade.MADE_FOR, ReadyMade.md5(game), "Assembly-CSharp.dll", "MZ one", "MethodAddressToToken.db", "tokens");
    }

    private static byte[] zip(String... files) throws IOException {
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        try (ZipOutputStream out = new ZipOutputStream(bytes)) {
            for (int i = 0; i < files.length; i += 2) { out.putNextEntry(new ZipEntry(files[i])); out.write(files[i + 1].getBytes()); out.closeEntry(); }
        }
        return bytes.toByteArray();
    }

    private boolean place(long updated) throws IOException { return ReadyMade.place(bepInEx, new ByteArrayInputStream(bundle), game, updated); }
    private Set<String> inside() { return new TreeSet<>(Arrays.asList(new File(bepInEx, "interop").list())); }
    private static final Set<String> ALL = new TreeSet<>(List.of("Assembly-CSharp.dll", "MethodAddressToToken.db", "assembly-hash.txt"));
    private void made(String by) throws IOException {
        note.getParentFile().mkdirs();
        Files.writeString(note.toPath(), by);
        Files.writeString(new File(bepInEx, "interop/Old.dll").toPath(), "old");
    }

    @Test public void md5IsRight() throws IOException { assertEquals("900150983cd24fb0d6963f7d28e17f72", ReadyMade.md5(write("abc"))); }
    private File write(String text) throws IOException { File f = temp.newFile(); Files.writeString(f.toPath(), text); return f; }

    @Test public void placedOnceThenLeftAlone() throws IOException {
        assertTrue(place(0));
        assertEquals(ALL, inside());
        assertFalse(new File(bepInEx, "interop.part").exists());
        File dll = new File(bepInEx, "interop/Assembly-CSharp.dll");
        assertTrue(dll.setLastModified(5_000_000));
        assertTrue(place(0));
        assertEquals(5_000_000, dll.lastModified());
    }

    // An app or phone that stopped halfway leaves no note, so everything is placed again
    @Test public void halfOfThemIsFixed() throws IOException {
        new File(bepInEx, "interop.part").mkdirs();
        Files.writeString(new File(bepInEx, "interop.part/Half.dll").toPath(), "x");
        new File(bepInEx, "interop").mkdirs();
        Files.writeString(new File(bepInEx, "interop/Half.dll").toPath(), "x");
        assertTrue(place(0));
        assertEquals(ALL, inside());
    }

    @Test public void whatBepInExMadeStays() throws IOException {
        made("0123456789abcdef");
        assertFalse(place(note.lastModified() - 1000));
        assertTrue(inside().contains("Old.dll"));
    }

    @Test public void theGameUpdatedToThisVersion() throws IOException {
        made("0123456789abcdef");
        assertTrue(place(note.lastModified() + 1000));
        assertEquals(ALL, inside());
    }

    @Test public void anotherVersionIsLeftToBepInEx() throws IOException {
        Files.writeString(game.toPath(), "another game");
        assertFalse(place(0));
        assertFalse(new File(bepInEx, "interop").exists());
        made("0123456789abcdef");
        assertFalse(place(note.lastModified() + 1000));       // it finds out itself that these are old
        assertTrue(inside().contains("Old.dll"));
    }

    @Test public void theGameUpdatedPastThisApp() throws IOException {
        assertTrue(place(0));
        Files.writeString(game.toPath(), "a newer game");
        assertFalse(place(note.lastModified() + 1000));
        assertFalse(new File(bepInEx, "interop").exists());
    }

    @Test public void theAppUpdatedToo() throws IOException {
        assertTrue(place(0));
        long updated = note.lastModified() + 1000;
        Files.writeString(game.toPath(), "a newer game");
        bundle = zip(ReadyMade.MADE_FOR, ReadyMade.md5(game), "New.dll", "MZ");
        assertTrue(place(updated));
        assertEquals(new TreeSet<>(List.of("New.dll", "assembly-hash.txt")), inside());
    }

    @Test public void reinstallingTheSameGame() throws IOException {
        assertTrue(place(0));
        assertTrue(note.setLastModified(5_000_000));
        assertTrue(place(6_000_000));
        assertEquals(ALL, inside());
    }

    @Test public void damagedBundleTouchesNothing() throws IOException {
        made("0123456789abcdef");
        bundle = zip("Assembly-CSharp.dll", "MZ");
        assertThrows(IOException.class, () -> place(note.lastModified() + 1000));
        assertTrue(inside().contains("Old.dll"));
        bundle = zip(ReadyMade.MADE_FOR, ReadyMade.md5(game), "../plugins/x.dll", "MZ");
        assertThrows(IOException.class, () -> place(note.lastModified() + 1000));
        assertTrue(inside().contains("Old.dll"));
    }

    @Test public void bepInExIsTold() throws IOException {
        File config = write("[IL2CPP]\n## UpdateInteropAssemblies text\nUpdateInteropAssemblies = true\r\nScanMethodRefs = true\n");
        ReadyMade.keep(config, true);
        String off = "[IL2CPP]\n## UpdateInteropAssemblies text\nUpdateInteropAssemblies = false\r\nScanMethodRefs = true\n";
        assertEquals(off, Files.readString(config.toPath()));
        ReadyMade.keep(config, true);
        assertEquals(off, Files.readString(config.toPath()));
        ReadyMade.keep(config, false);
        assertEquals(off.replace("false", "true"), Files.readString(config.toPath()));
        ReadyMade.keep(new File(temp.getRoot(), "none.cfg"), true);
    }
}
