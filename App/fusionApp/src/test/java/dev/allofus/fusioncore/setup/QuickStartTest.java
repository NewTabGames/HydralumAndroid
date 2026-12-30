package dev.allofus.fusioncore.setup;

import static org.junit.Assert.*;

import android.content.Context;
import android.content.SharedPreferences;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;

import dev.allofus.fusioncore.setup.ModFiles.Start;

@RunWith(RobolectricTestRunner.class)
public class QuickStartTest {
    private final SharedPreferences saved = RuntimeEnvironment.getApplication().getSharedPreferences("quick", Context.MODE_PRIVATE);

    private boolean next(Start last) {
        return QuickStart.next(saved, last, 1);
    }

    @Test public void staysOnWhileItWorks() {
        // What an older version of the app did says nothing about this one
        assertTrue(next(Start.STOPPED));
        for (int i = 0; i < 3; i++) assertTrue(next(Start.LOADED));
        assertTrue(next(Start.NONE));
    }

    @Test public void oneBadStartIsTriedTheOtherWay() {
        next(Start.NONE);
        assertFalse(next(Start.STOPPED));
        assertTrue(next(Start.LOADED));
        assertTrue(next(Start.LOADED));
        assertFalse(next(Start.PLUGIN_FAILED));
        assertTrue("the other way didn't help either", next(Start.STOPPED));
    }

    @Test public void twoBadStartsTurnItOffUntilAnUpdate() {
        next(Start.NONE);
        assertFalse(next(Start.STOPPED));
        assertTrue(next(Start.LOADED));
        assertFalse(next(Start.STOPPED));
        assertFalse(next(Start.LOADED));
        assertFalse(next(Start.LOADED));
        assertTrue(QuickStart.next(saved, Start.LOADED, 2));
        assertTrue(QuickStart.next(saved, Start.LOADED, 2));
    }
}
