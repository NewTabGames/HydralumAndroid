package dev.allofus.fusioncore;

import static org.junit.Assert.*;

import org.junit.Test;

import java.util.Map;

public class RuntimeSettingsTest {
    @Test public void phonesAndEmulators() {
        Map<String, String> small = BootstrapActivity.runtimeSettings("arm64-v8a", 4L << 30, true), big = BootstrapActivity.runtimeSettings("arm64-v8a", 8L << 30, true), emulator = BootstrapActivity.runtimeSettings("x86_64", 4L << 30, true);
        assertEquals(16 << 20, Integer.parseInt(small.get("DOTNET_GCgen0size"), 16));
        assertEquals(32 << 20, Integer.parseInt(big.get("DOTNET_GCgen0size"), 16));
        assertEquals(64 << 20, Integer.parseInt(emulator.get("DOTNET_GCgen0size"), 16));
        assertEquals("1", small.get("DOTNET_ReadyToRun"));
        assertEquals("0", emulator.get("DOTNET_ReadyToRun"));
        assertEquals("0", BootstrapActivity.runtimeSettings("arm64-v8a", 8L << 30, false).get("DOTNET_ReadyToRun"));
        assertFalse(big.containsKey("DOTNET_gcConcurrent"));
        assertEquals("0", emulator.get("DOTNET_gcConcurrent"));
        for (Map<String, String> one : java.util.List.of(small, big, emulator)) for (String name : one.keySet()) assertFalse(name, name.contains("PerfMap"));
    }
}
