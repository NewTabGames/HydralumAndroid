package dev.allofus.fusioncore;

import android.content.Intent;
import android.os.Bundle;

import dev.allofus.fusioncore.setup.SetupActivity;

/**
 * Stands in for the game's screens, which replace it while the game runs. This one only opens when Android closed the
 * app in the background and the player comes back: the game is gone then, so it starts over at the setup screen.
 */
public class StubActivity extends android.app.Activity {

    @Override
    protected void onCreate(Bundle bundle) {
        super.onCreate(null);
        startActivity(new Intent(this, SetupActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK));
        finish();
    }
}
