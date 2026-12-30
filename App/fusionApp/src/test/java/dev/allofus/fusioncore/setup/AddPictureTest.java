package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;

import org.junit.Test;

import java.io.File;
import java.nio.file.Files;

public class AddPictureTest {
    @Test public void bigOnesAreReadSmaller() {
        assertEquals(1, AddPictureActivity.skip(1920, 1080));
        assertEquals(1, AddPictureActivity.skip(4000, 3000));
        assertEquals(2, AddPictureActivity.skip(4096, 3000));
        assertEquals(4, AddPictureActivity.skip(3000, 12000));
        assertEquals("not a picture", 1, AddPictureActivity.skip(-1, -1));
    }
    @Test public void turnedPhotosAreTurnedBack() {
        assertEquals(0, AddPictureActivity.degrees(1));
        assertEquals(180, AddPictureActivity.degrees(3));
        assertEquals(90, AddPictureActivity.degrees(6));
        assertEquals(270, AddPictureActivity.degrees(8));
    }
    @Test public void theNameStaysInTheFolder() throws Exception {
        File folder = new File(Files.createTempDirectory("pictures").toFile(), "Images");
        byte[] any = {1, 2, 3};
        assertEquals("me.jpg", AddFontActivity.save(folder, "../../me.heic", "Picture", ".jpg", any).getName());
        assertEquals("me 2.jpg", AddFontActivity.save(folder, "me.png", "Picture", ".jpg", any).getName());
        assertEquals("Picture.png", AddFontActivity.save(folder, "???.png", "Picture", ".png", any).getName());
        assertEquals("nothing half done", 3, folder.list().length);
        assertArrayEquals(any, Files.readAllBytes(new File(folder, "me.jpg").toPath()));
    }
}
