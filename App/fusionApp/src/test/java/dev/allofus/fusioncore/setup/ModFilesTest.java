package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;

import org.junit.*;
import org.junit.rules.TemporaryFolder;

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.*;

public class ModFilesTest {
    @Rule public TemporaryFolder temp = new TemporaryFolder();
    private File root;
    private List<ModFiles.Item> one, two;

    @Before public void start() {
        root = new File(temp.getRoot(), "BepInEx");
        one = List.of(dll("plugins/HydraMenu.dll", 1), dll("plugins/HydralumMenu.dll", 2), dll("plugins/MalumMenuPlus.dll", 3), dll("patchers/HydralumAndroidFixes.dll", 4));
        two = List.of(dll("plugins/HydraMenu.dll", 5), dll("plugins/HydralumMenu.dll", 6), dll("plugins/MalumMenuPlus.dll", 3), dll("patchers/HydralumAndroidFixes.dll", 4));
    }

    static ModFiles.Item dll(String path, int seed) {
        byte[] b = new byte[5000 + seed];
        new Random(seed).nextBytes(b);
        b[0] = 'M'; b[1] = 'Z';
        return new ModFiles.Item(path, b);
    }

    private File f(String path) { return new File(root, path); }
    private void put(String path, byte[] b) throws IOException { f(path).getParentFile().mkdirs(); Files.write(f(path).toPath(), b); }
    private void good(List<ModFiles.Item> items) throws IOException {
        for (var i : items) assertArrayEquals(i.path(), i.bytes(), Files.readAllBytes(f(i.path()).toPath()));
    }

    @Test public void freshThenNothingToDo() throws IOException {
        assertEquals(4, ModFiles.place(root, one, false).written.size());
        good(one);
        assertTrue(ModFiles.place(root, one, false).written.isEmpty());
        try (var all = Files.walk(root.toPath())) { assertFalse(all.anyMatch(p -> p.toString().endsWith(".part"))); }
    }

    @Test public void appUpdateReplacesOnlyWhatChanged() throws IOException {
        ModFiles.place(root, one, false);
        assertEquals(List.of("HydraMenu.dll", "HydralumMenu.dll"), ModFiles.place(root, two, false).written);
        good(two);
    }

    @Test public void copiedByHandBeforeTheApp() throws IOException {
        for (var i : two) put(i.path(), i.bytes());
        ModFiles.place(root, one, false);
        good(one);
    }

    @Test public void missingEmptyAndBrokenAreFixed() throws IOException {
        ModFiles.place(root, one, false);
        assertTrue(f("plugins/HydraMenu.dll").delete());
        put("plugins/HydralumMenu.dll", new byte[0]);
        put("plugins/MalumMenuPlus.dll", "<html>not a dll</html>".repeat(100).getBytes());
        assertEquals(3, ModFiles.place(root, one, false).written.size());
        good(one);
    }

    @Test public void swappedByHandStaysUntilPutBack() throws IOException {
        ModFiles.place(root, one, false);
        put("plugins/HydraMenu.dll", dll("x", 9).bytes());
        var r = ModFiles.place(root, one, false);
        assertEquals(List.of("HydraMenu.dll"), r.changed);
        assertTrue(r.written.isEmpty());
        assertEquals(List.of("HydraMenu.dll"), ModFiles.place(root, one, true).written);
        good(one);
    }

    @Test public void extraCopiesMoveOutAndOtherModsStay() throws IOException {
        byte[] b = dll("x", 9).bytes();
        for (String p : new String[]{"plugins/HydraMenu (1).dll", "plugins/sub/HydralumMenu.dll", "plugins/HydralumAndroidFixes.dll", "patchers/MalumMenuPlus - Copy.dll", "plugins/Reactor.dll", "plugins/HydraMenuExtras.dll", "plugins/notes.txt"}) put(p, b);
        var r = ModFiles.place(root, one, false);
        assertEquals(4, r.setAside.size());
        assertEquals(new TreeSet<>(List.of("Reactor.dll", "HydraMenuExtras.dll")), new TreeSet<>(r.others));
        assertEquals(4, f("old-files").list().length);
        assertTrue(f("plugins/Reactor.dll").isFile() && f("plugins/notes.txt").isFile());
        good(one);
        put("plugins/HydraMenu (1).dll", b);
        ModFiles.place(root, one, false);
        assertEquals("a second one with the same name is kept too", 5, f("old-files").list().length);
    }

    @Test public void configOnlyChangesThatLine() throws IOException {
        put("config/BepInEx.cfg", "A = true\r\n# DumpDummyAssemblies = true?\r\nDumpDummyAssemblies = true\r\nUpdateInteropAssemblies = true\r\n".getBytes());
        ModFiles.fixConfig(f("config/BepInEx.cfg"));
        assertEquals("A = true\r\n# DumpDummyAssemblies = true?\r\nDumpDummyAssemblies = false\r\nUpdateInteropAssemblies = true\r\n", Files.readString(f("config/BepInEx.cfg").toPath()));
        ModFiles.fixConfig(f("config/none.cfg"));
    }

    @Test public void oldGameData() throws IOException {
        File assets = temp.newFolder("Assets"), marker = new File(assets, ".fusion_copied");
        assertFalse(ModFiles.gameDataIsOld(assets, 5_000_000L));
        assertTrue(marker.createNewFile() && marker.setLastModified(10_000_000L));
        assertTrue(ModFiles.gameDataIsOld(assets, 20_000_000L));
        assertFalse(ModFiles.gameDataIsOld(assets, 5_000_000L));
    }

    @Test public void lastStart() throws IOException {
        File log = f("LogOutput.log");
        assertEquals(ModFiles.Start.NONE, ModFiles.lastStart(log, 0).result());
        assertEquals(ModFiles.Start.STOPPED, ModFiles.lastStart(log, 1000).result());
        put("LogOutput.log", "[Info   :Hydralum Menu] Hydralum Menu ready\n".getBytes());
        assertEquals(ModFiles.Start.LOADED, ModFiles.lastStart(log, 1000).result());
        assertEquals("an older log says nothing about this start", ModFiles.Start.STOPPED, ModFiles.lastStart(log, System.currentTimeMillis() + 60_000).result());
        put("LogOutput.log", "[Message:   BepInEx] Preloader started\n".getBytes());
        assertEquals(ModFiles.Start.STOPPED, ModFiles.lastStart(log, 0).result());
        put("LogOutput.log", "[Error  :   BepInEx] Error loading [MalumMenuPlus 3.3.0+752c9d2af1e5]: x\nHydralum Menu ready\n".getBytes());
        assertEquals(new ModFiles.LastStart(ModFiles.Start.PLUGIN_FAILED, "MalumMenuPlus 3.3.0"), ModFiles.lastStart(log, 0));
    }

    @Test public void theLogBeforeIsKept() throws IOException {
        File root = f("LogOutput.log").getParentFile();
        ModFiles.keepLastLog(root);
        assertFalse(f("LogOutput.previous.log").exists());
        put("LogOutput.log", "first".getBytes());
        ModFiles.keepLastLog(root);
        put("LogOutput.log", "second".getBytes());
        ModFiles.keepLastLog(root);
        ModFiles.keepLastLog(root);     // a start that failed before it wrote anything
        assertFalse(f("LogOutput.log").exists());
        assertEquals("second", Files.readString(f("LogOutput.previous.log").toPath()));
        assertEquals("the same as with an old log", ModFiles.Start.STOPPED, ModFiles.lastStart(f("LogOutput.log"), 1000).result());
    }

    @Test public void versions() {
        assertEquals(0, ModFiles.compareVersions("2026.12.1", "2026.12.1"));
        assertEquals(-1, ModFiles.compareVersions("2026.9.30", "2026.12.1"));
        assertEquals(1, ModFiles.compareVersions("2026.12.1.1", "2026.12.1"));
        assertEquals(1, ModFiles.compareVersions("2027.1.2s", "2026.12.1"));
        assertEquals(-1, ModFiles.compareVersions("null", "2026.12.1"));
    }

    @Test public void theRealBundle() throws IOException {
        File zip = new File("build/menu-assets/hydralum.zip");
        List<ModFiles.Item> real = ModFiles.read(new FileInputStream(zip));
        assertEquals(new TreeSet<>(List.of("plugins/HydraMenu.dll", "plugins/HydralumMenu.dll", "plugins/MalumMenuPlus.dll", "patchers/HydralumAndroidFixes.dll")),
                new TreeSet<>(real.stream().map(ModFiles.Item::path).toList()));
        ModFiles.place(root, real, false);
        good(real);
    }

    // ---- Moving out of FusionCore's folder ---------------------------------------------------------------

    private File old, now;
    private static final String[] OURS = {"BepInEx/config/Hydralum/HydralumChat.token", "BepInEx/config/Malum/Profiles/a.txt", "BepInEx/config/Hydra/Default.json",
            "BepInEx/config/MalumMenuPlus.cfg", "BepInEx/config/com.mrd.hydramenu.cfg", "BepInEx/config/com.newtabgames.hydralum.androidmenu.cfg"};
    private static final String[] THEIRS = {"BepInEx/config/BepInEx.cfg", "BepInEx/config/Reactor.cfg", "BepInEx/interop/a.dll", "BepInEx/plugins/Reactor.dll", "Assets/.fusion_copied"};

    private void before(boolean placed) throws IOException {
        old = new File(temp.getRoot(), "FusionCore/game");
        now = new File(temp.getRoot(), "Hydralum/game");
        for (String[] all : new String[][]{OURS, THEIRS, {"PersistentData/a/settings.amogus"}}) for (String s : all) write(new File(old, s), s);
        if (placed) ModFiles.place(new File(old, "BepInEx"), one, false);
    }
    private static void write(File f, String s) throws IOException { f.getParentFile().mkdirs(); Files.writeString(f.toPath(), s); }
    private static SortedMap<String, String> all(File folder) throws IOException {
        var found = new TreeMap<String, String>();
        if (folder.exists()) try (var files = Files.walk(folder.toPath())) {
            for (var f : files.filter(Files::isRegularFile).toList()) found.put(folder.toPath().relativize(f).toString().replace('\\', '/'), Arrays.hashCode(Files.readAllBytes(f)) + "@" + f.toFile().lastModified());
        }
        return found;
    }

    @Test public void movesEverythingOnce() throws IOException {
        before(true);
        write(new File(old.getParentFile(), "exit_info_1.txt"), "x");
        now.mkdirs();       // empty, from the check
        var had = all(old);
        ModFiles.moveOld(old, now, one, false);
        assertEquals(had, all(now));
        assertFalse(old.getParentFile().exists());
        assertTrue(new File(now.getParentFile(), "exit_info_1.txt").isFile());
        ModFiles.moveOld(old, now, one, false);
        assertEquals(had, all(now));
        assertTrue(ModFiles.place(new File(now, "BepInEx"), one, false).written.isEmpty());
        assertEquals(List.of("HydraMenu.dll", "HydralumMenu.dll"), ModFiles.place(new File(now, "BepInEx"), two, false).written);
    }

    @Test public void keptSettingsComeBackAfterAReinstall() throws IOException {
        before(true);
        ModFiles.remove(old, one, true);
        var had = all(old);
        assertTrue(had.containsKey(OURS[1]));
        ModFiles.moveOld(old, now, one, false);
        assertEquals(had, all(now));
        assertFalse(old.exists());
    }

    @Test public void otherGamesAndOtherPeoplesFoldersStay() throws IOException {
        before(true);
        File other = new File(old.getParentFile(), "other.game/save");
        write(other, "x");
        ModFiles.moveOld(old, now, one, false);
        assertTrue(other.isFile());
        assertFalse(old.exists());

        // FusionCore's folder from before, without Hydralum in it
        before(false);
        ModFiles.remove(now, one, false);
        for (String s : OURS) assertTrue(new File(old, s).delete());
        assertTrue(new File(old, "BepInEx/config/Hydralum").delete());
        var had = all(old);
        for (boolean shared : new boolean[]{false, true}) ModFiles.moveOld(old, now, one, shared);
        assertEquals(had, all(old));
        assertFalse(now.exists());
    }

    @Test public void aFolderInUseIsLeftAlone() throws IOException {
        before(true);
        write(new File(now, "BepInEx/config/MalumMenuPlus.cfg"), "newer");
        var had = all(old);
        for (boolean shared : new boolean[]{false, true}) ModFiles.moveOld(old, now, one, shared);
        assertEquals(had, all(old));
        assertEquals("newer", Files.readString(new File(now, "BepInEx/config/MalumMenuPlus.cfg").toPath()));
    }

    @Test public void besideTheRealFusionCore() throws IOException {
        before(true);
        write(new File(now.getParentFile(), "game.part/BepInEx/config/half"), "x");      // the app was closed halfway
        ModFiles.moveOld(old, now, one, true);
        var expected = new TreeSet<>(List.of(OURS));
        expected.add("PersistentData/a/settings.amogus");
        assertEquals(expected, all(now).keySet());
        for (String s : OURS) assertEquals(s, Files.readString(new File(now, s).toPath()));
        expected = new TreeSet<>(List.of(THEIRS));
        expected.add("PersistentData/a/settings.amogus");
        assertEquals(expected, all(old).keySet());
        assertEquals(1, now.getParentFile().list().length);
        assertEquals(4, ModFiles.place(new File(now, "BepInEx"), one, false).written.size());

        ModFiles.remove(now, one, false);       // wiped: the old settings may not come back
        ModFiles.moveOld(old, now, one, true);
        assertFalse(now.exists());
    }

    @Test public void installedByHandInFusionCoreStaysThere() throws IOException {
        before(false);
        ModFiles.Item dll = one.get(0);
        write(new File(old, "BepInEx/" + dll.path()), "by hand");
        var had = all(old);
        ModFiles.moveOld(old, now, one, true);
        assertEquals(had, all(old));
        assertFalse(now.exists());
    }

    // ---- Other people's mods

    /** The least a .NET .dll has to have. */
    static byte[] mod(int seed, boolean net) {
        byte[] f = new byte[600];
        f[0] = 'M'; f[1] = 'Z'; f[0x3C] = (byte) 128;
        f[128] = 'P'; f[129] = 'E';
        f[152] = 0x0B; f[153] = 2;
        if (net) f[152 + 112 + 14 * 8] = 8;
        f[599] = (byte) seed;
        return f;
    }
    private static byte[] zipped(Object... files) throws IOException {
        var out = new java.io.ByteArrayOutputStream();
        try (var zip = new java.util.zip.ZipOutputStream(out)) {
            for (int i = 0; i < files.length; i += 2) { zip.putNextEntry(new java.util.zip.ZipEntry((String) files[i])); zip.write((byte[]) files[i + 1]); }
        }
        return out.toByteArray();
    }
    private static List<String> add(File to, String name, byte[] file) throws IOException {
        return ModFiles.addMod(to, List.of(dll("plugins/HydraMenu.dll", 1)), name, new java.io.ByteArrayInputStream(file));
    }
    @Test public void modsAreAddedAndUpdated() throws Exception {
        File to = Files.createTempDirectory("mods").toFile(), plugins = new File(to, "plugins");
        assertEquals(List.of("AuraMenu.dll"), add(to, "AuraMenu.dll", mod(1, true)));
        assertEquals("downloaded again", List.of("AuraMenu.dll"), add(to, "AuraMenu (1).dll", mod(2, true)));
        assertArrayEquals(mod(2, true), Files.readAllBytes(new File(plugins, "AuraMenu.dll").toPath()));
        Files.createDirectories(new File(plugins, "Sub").toPath());
        Files.write(new File(plugins, "Sub/Reactor.dll").toPath(), mod(3, true));
        assertEquals(List.of("Reactor.dll"), add(to, "reactor.dll", mod(4, true)));
        assertArrayEquals("updated where it was", mod(4, true), Files.readAllBytes(new File(plugins, "Sub/Reactor.dll").toPath()));
        assertEquals(List.of("evil.dll"), add(to, "../../evil.dll", mod(5, true)));
        assertEquals(List.of("Mod.dll"), add(to, "...dll", mod(5, true)));
        assertEquals(java.util.Set.of("AuraMenu.dll", "Sub", "evil.dll", "Mod.dll"), java.util.Set.of(plugins.list()));
        assertEquals(1, to.list().length);
    }
    @Test public void onlyTheModIsTakenFromAZip() throws Exception {
        File to = Files.createTempDirectory("mods").toFile();
        assertEquals(List.of("Mod A.dll"), add(to, "x.zip", zipped("BepInEx/core/BepInEx.Core.dll", mod(1, true), "winhttp.dll", mod(2, false), "dotnet/System.dll", mod(3, true), "BepInEx/plugins/Mod A.dll", mod(4, true), "readme.txt", "hi".getBytes())));
        assertEquals(List.of("B.dll"), add(to, "x.zip", zipped("folder/B.dll", mod(4, true), "folder/native.dll", mod(4, false))));
        assertEquals(2, new File(to, "plugins").list().length);
    }
    @Test public void otherFilesAreNotAdded() throws Exception {
        File to = Files.createTempDirectory("mods").toFile();
        for (byte[] bad : new byte[][]{{}, {'M', 'Z'}, "hello, this is only text".repeat(20).getBytes(), mod(1, false), java.util.Arrays.copyOf(mod(1, true), 200), zipped("a.txt", "hi".getBytes())})
            assertTrue(assertThrows(IOException.class, () -> add(to, "x.dll", bad)).getMessage().contains("isn't a mod"));
        for (String ours : new String[]{"HydraMenu.dll", "hydramenu (2).dll"})
            assertTrue(assertThrows(IOException.class, () -> add(to, ours, mod(1, true))).getMessage().contains("already comes with"));
        InputStream endless = new InputStream() { @Override public int read() { return 1; } @Override public int read(byte[] b, int at, int n) { return n; } };
        assertThrows(IOException.class, () -> ModFiles.addMod(to, List.of(), "x.dll", endless));
        assertFalse(new File(to, "plugins").exists());
    }
    @Test public void deletedOnesStayAway() throws Exception {
        File to = Files.createTempDirectory("mods").toFile(), a = new File(to, "plugins/A.dll"), b = new File(to, "patchers/B.dll"), other = new File(to, "plugins/Other.dll");
        List<ModFiles.Item> ours = List.of(dll("plugins/A.dll", 1), dll("patchers/B.dll", 2)), newer = List.of(dll("plugins/A.dll", 3), dll("patchers/B.dll", 4));
        ModFiles.place(to, ours, false);
        Files.write(other.toPath(), mod(1, true));
        ModFiles.removeMod(to, ours, other);
        assertFalse(other.exists());
        assertEquals(List.of(), ModFiles.place(to, ours, false).removed);
        ModFiles.removeMod(to, ours, a);
        ModFiles.removeMod(to, ours, b);
        assertEquals(List.of("A.dll", "B.dll"), ModFiles.place(to, ours, false).removed);
        assertEquals("an update doesn't bring them back", List.of("A.dll", "B.dll"), ModFiles.place(to, newer, false).removed);
        assertFalse(a.exists() || b.exists());
        Files.write(b.toPath(), newer.get(1).bytes());      // put back by hand
        assertEquals(List.of("A.dll"), ModFiles.place(to, newer, false).removed);
        assertEquals(List.of("A.dll"), ModFiles.place(to, newer, true).written);
        assertEquals(List.of(), ModFiles.place(to, newer, false).removed);
        assertTrue(a.isFile());
    }
}
