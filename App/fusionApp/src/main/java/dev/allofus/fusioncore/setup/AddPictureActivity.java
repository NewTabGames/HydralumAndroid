package dev.allofus.fusioncore.setup;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Bundle;
import android.util.Log;
import android.widget.Toast;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.IOException;
import java.io.InputStream;

import dev.allofus.fusioncore.BuildConfig;
import dev.allofus.fusioncore.tools.Utilities;

/** Opened by the menu's main menu pictures: picks one on the phone and puts it in the menu's Images folder. */
public final class AddPictureActivity extends Activity {
    private static final int PICK = 1;
    /** As wide or tall as a picture may get. The game keeps it in memory whole. */
    private static final int MOST = 2048;

    /** The menu calls this, from the game's own thread. */
    public static void open(Activity game) {
        game.startActivity(new Intent().setClassName(BuildConfig.APPLICATION_ID, AddPictureActivity.class.getName()));
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) return;      // the picker is already open
        try {
            startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("image/*"), PICK);
        } catch (ActivityNotFoundException e) {
            say("This phone has no app to pick pictures with.");
            finish();
        }
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        Uri file = data == null ? null : data.getData();
        if (result != RESULT_OK || file == null) {
            finish();
            return;
        }
        new Thread(() -> {
            String said;
            try {
                said = "Added " + add(file) + ". Tap it in the list to use it.";
            } catch (IOException | RuntimeException | OutOfMemoryError e) {
                Log.e("HydralumPicture", "Could not add it", e);
                said = "That picture couldn't be opened.";
            }
            String message = said;
            runOnUiThread(() -> {
                say(message);
                finish();
            });
        }).start();
    }

    private void say(String message) {
        Toast.makeText(this, message, Toast.LENGTH_LONG).show();
    }

    /** Phones have kinds of pictures the game can't read, so it's saved again as one that it can. */
    private String add(Uri file) throws IOException {
        BitmapFactory.Options how = new BitmapFactory.Options();
        how.inJustDecodeBounds = true;
        try (InputStream in = opened(file)) {
            BitmapFactory.decodeStream(in, null, how);
        }
        how.inJustDecodeBounds = false;
        how.inSampleSize = skip(how.outWidth, how.outHeight);
        Bitmap picture;
        try (InputStream in = opened(file)) {
            picture = BitmapFactory.decodeStream(in, null, how);
        }
        if (picture == null) throw new IOException("Not a picture");

        int turned = 0;
        try (InputStream in = opened(file)) {
            turned = degrees(new ExifInterface(in).getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL));
        } catch (IOException | RuntimeException e) {
            Log.i("HydralumPicture", "It doesn't say which way is up");
        }
        float smaller = Math.min(1f, (float) MOST / Math.max(picture.getWidth(), picture.getHeight()));
        if (turned != 0 || smaller < 1f) {
            Matrix change = new Matrix();
            change.postScale(smaller, smaller);
            change.postRotate(turned);
            picture = Bitmap.createBitmap(picture, 0, 0, picture.getWidth(), picture.getHeight(), change, true);
        }

        boolean clear = picture.hasAlpha();
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        if (!picture.compress(clear ? Bitmap.CompressFormat.PNG : Bitmap.CompressFormat.JPEG, 92, out)) throw new IOException("It couldn't be made smaller");
        String ending = clear ? ".png" : ".jpg";
        File folder = new File(Utilities.getExternalFusionCoreDirectory(SetupActivity.GAME, null), "BepInEx/config/Hydralum/Images");
        String name = AddFontActivity.save(folder, AddFontActivity.nameOf(this, file, "Picture"), "Picture", ending, out.toByteArray()).getName();
        return name.substring(0, name.length() - ending.length());
    }

    private InputStream opened(Uri file) throws IOException {
        InputStream in = getContentResolver().openInputStream(file);
        if (in == null) throw new IOException("No file");
        return in;
    }

    /** Reads only every second, fourth... dot of a big one, but never ends up under MOST by that. */
    static int skip(int width, int height) {
        int every = 1;
        while (Math.max(width, height) / (every * 2) >= MOST) every *= 2;
        return every;
    }

    static int degrees(int orientation) {
        return orientation == ExifInterface.ORIENTATION_ROTATE_90 ? 90 : orientation == ExifInterface.ORIENTATION_ROTATE_180 ? 180
                : orientation == ExifInterface.ORIENTATION_ROTATE_270 ? 270 : 0;
    }
}
