package dev.allofus.fusioncore.tools;

import static org.junit.Assert.*;

import android.app.Activity;
import android.app.Application;
import android.content.Context;
import android.content.ContextWrapper;
import android.view.Display;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.annotation.Config;

@RunWith(RobolectricTestRunner.class)
@Config(application = Application.class)
public class CustomContextWrapperTest {
    // What Android 8 does with the game's screen when it turns. No display there closes the game.
    @Test @Config(sdk = 29) public void oldAndroidGetsADisplay() throws Exception {
        Application app = RuntimeEnvironment.getApplication();
        Activity game = Robolectric.buildActivity(Activity.class).get();
        var base = ContextWrapper.class.getDeclaredField("mBase");
        base.setAccessible(true);
        base.set(game, new CustomContextWrapper(app, game.getBaseContext(), app));
        Display display = (Display) Context.class.getMethod("getDisplay").invoke(game);
        assertNotNull("the game has no display", display);
        assertEquals(Display.DEFAULT_DISPLAY, display.getDisplayId());
    }
}
