package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;

import org.junit.Test;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;
import java.nio.file.Files;
import java.util.List;
import java.util.zip.ZipEntry;
import java.util.zip.ZipOutputStream;

public class AddFontTest {
    private static final byte[] TTF = {0, 1, 0, 0, 0, 9, 1, 2, 3, 4, 5, 6, 7, 8}, OTF = "OTTO0123456789".getBytes();
    private final File folder = new File(temp(), "BepInEx/config/Hydralum/Fonts");

    private static File temp() {
        try { return Files.createTempDirectory("fonts").toFile(); } catch (IOException e) { throw new RuntimeException(e); }
    }
    private List<String> add(String name, byte[] file) throws IOException { return AddFontActivity.add(folder, name, new ByteArrayInputStream(file)); }
    private static byte[] zip(Object... files) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        try (ZipOutputStream zip = new ZipOutputStream(out)) {
            for (int i = 0; i < files.length; i += 2) { zip.putNextEntry(new ZipEntry((String) files[i])); zip.write((byte[]) files[i + 1]); }
        }
        return out.toByteArray();
    }

    @Test public void aFontIsCopiedWhole() throws Exception {
        assertEquals(List.of("Block Font"), add("Block Font.ttf", TTF));
        assertArrayEquals(TTF, Files.readAllBytes(new File(folder, "Block Font.ttf").toPath()));
        assertEquals("no other files", 1, folder.list().length);
        assertEquals("the same name again", List.of("Block Font 2"), add("Block Font.ttf", TTF));
        assertEquals("the ending follows what it is", List.of("Thing"), add("Thing.bin", OTF));
        assertTrue(new File(folder, "Thing.otf").isFile());
    }
    @Test public void aZipIsUnpacked() throws Exception {
        assertEquals(List.of("a", "B"), add("pack.zip", zip("readme.txt", "hi".getBytes(), "x/a.ttf", TTF, "__MACOSX/x/._a.ttf", "nothing like a font".getBytes(), "x/B.OTF", OTF)));
        assertEquals(2, folder.list().length);
        assertEquals(List.of(), add("empty.zip", zip("readme.txt", "hi".getBytes())));
    }
    @Test public void namesStayInTheFolder() throws Exception {
        assertEquals(List.of("evil"), add("pack.zip", zip("../../../evil.ttf", TTF)));
        assertEquals(List.of("a b c"), add("..\\a<b>:c.ttf", TTF));
        assertEquals(List.of("Font"), add("..ttf", TTF));
        assertEquals(40, add("long".repeat(30) + ".ttf", TTF).get(0).length());
        assertEquals(4, folder.list().length);
        assertEquals(1, folder.getParentFile().list().length);
    }
    @Test public void otherFilesAreRefused() throws Exception {
        for (byte[] bad : new byte[][]{{}, "hello, this is text".getBytes(), "wOF2aaaaaaaaaaaaaaaaa".getBytes(), {0, 1, 0, 0}}) assertEquals(List.of(), add("x.ttf", bad));
        assertFalse(folder.exists());
        assertTrue(AddFontActivity.said(List.of()).contains("isn't a font"));
        InputStream endless = new InputStream() { @Override public int read() { return 1; } @Override public int read(byte[] b, int at, int n) { return n; } };
        assertThrows(IOException.class, () -> AddFontActivity.add(folder, "x.ttf", endless));
    }
}
