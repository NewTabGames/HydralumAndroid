package dev.allofus.fusioncore.tools;

import static org.junit.Assert.*;

import org.junit.Test;

import dev.allofus.fusioncore.proto.TombstoneProtos.BacktraceFrame;
import dev.allofus.fusioncore.proto.TombstoneProtos.Signal;
import dev.allofus.fusioncore.proto.TombstoneProtos.Thread;
import dev.allofus.fusioncore.proto.TombstoneProtos.Tombstone;

public class CrashDetectorTest {
    @Test public void onlyLinesOfThatStart() {
        assertTrue(CrashDetector.isFrom("12-28 22:19:36.454 29626  5499 F DOTNET  : Stack overflow.", 29626));
        assertTrue(CrashDetector.isFrom("12-28 22:19:36.454   962  5499 F DOTNET  :    at A.B()", 962));
        assertFalse(CrashDetector.isFrom("12-28 22:19:36.454 29626  5499 F DOTNET  : Stack overflow.", 5499));
        assertFalse(CrashDetector.isFrom("--------- beginning of main", 29626));
        assertFalse(CrashDetector.isFrom("", 0));
    }

    @Test public void theCrashedThreadComesFirst() {
        Tombstone crash = Tombstone.newBuilder().setTid(5499).setAbortMessage("Aborting process.").setSignalInfo(Signal.newBuilder().setName("SIGABRT"))
                .putThreads(1, Thread.newBuilder().setName("main").build())
                .putThreads(5499, Thread.newBuilder().setName("UnityMain")
                        .addCurrentBacktrace(BacktraceFrame.newBuilder().setRelPc(0x277a8).setFileMapOffset(0x1b8c000).setFileName("/data/app/x/libil2cpp.so")).build()).build();
        String text = CrashDetector.crashedThread(crash);
        assertTrue(text, text.startsWith("Crashed thread: UnityMain, SIGABRT Aborting process.\n  000277a8  libil2cpp.so   (file offset 1b8c000)\n"));
        assertEquals("", CrashDetector.crashedThread(Tombstone.getDefaultInstance()));
    }
}
