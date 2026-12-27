package dev.allofus.fusioncore.tools;

import static org.junit.Assert.*;

import org.junit.Test;

import java.io.File;
import java.util.Arrays;
import java.util.Collection;
import java.util.List;

/** The two shapes Android's own class has had: the game's folders have to come first in both. */
public class NativeLibraryManagerTest {
    static class Element {
        final String path;
        Element(File file) { path = file.getName(); }
        @Override public String toString() { return path; }
    }

    static class Android8 {
        private final Element[] nativeLibraryPathElements = makePathElements(List.of(new File("app"), new File("system")));
        private static Element[] makePathElements(List<File> files) { return files.stream().map(Element::new).toArray(Element[]::new); }
        @SuppressWarnings("unused") private static Object[] makePathElements(List<File> files, File optimized, List<Exception> errors, ClassLoader loader) { throw new AssertionError("the one for classes"); }
    }

    static class Android9 {
        Element[] nativeLibraryPathElements = {new Element(new File("app")), new Element(new File("system"))};
        public void addNativePath(Collection<String> paths) {
            for (String path : paths) {
                nativeLibraryPathElements = Arrays.copyOf(nativeLibraryPathElements, nativeLibraryPathElements.length + 1);
                nativeLibraryPathElements[nativeLibraryPathElements.length - 1] = new Element(new File(path));
            }
        }
    }

    @Test public void foldersComeFirst() throws Exception {
        for (Object list : new Object[] {new Android8(), new Android9()}) {
            NativeLibraryManager.prependNativePath(list, "game");
            NativeLibraryManager.prependNativePath(list, "overrides");
            java.lang.reflect.Field field = list.getClass().getDeclaredField("nativeLibraryPathElements");
            field.setAccessible(true);
            assertEquals(list.getClass().getSimpleName(), "[overrides, game, app, system]", Arrays.toString((Object[]) field.get(list)));
        }
    }
}
