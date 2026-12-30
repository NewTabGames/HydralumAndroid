package dev.allofus.fusioncore.setup;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;
import android.util.Log;
import android.widget.Toast;

import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.ArrayList;
import java.util.List;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;

import dev.allofus.fusioncore.BuildConfig;
import dev.allofus.fusioncore.tools.Utilities;

/** Opened by the menu's Add Font button: picks a font file on the phone and copies it to the menu's Fonts folder. */
public final class AddFontActivity extends Activity {
    private static final int PICK = 1, MOST = 30 << 20, MOST_IN_ZIP = 20;

    /** The menu calls this, from the game's own thread. */
    public static void open(Activity game) {
        game.startActivity(new Intent().setClassName(BuildConfig.APPLICATION_ID, AddFontActivity.class.getName()));
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) return;      // the picker is already open
        try {
            // Phones disagree on what kind of file a font is, so all of them are shown
            startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*"), PICK);
        } catch (ActivityNotFoundException e) {
            say("This phone has no app to pick files with.");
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
            try (InputStream in = getContentResolver().openInputStream(file)) {
                if (in == null) throw new IOException("No file");
                said = said(add(new File(Utilities.getExternalFusionCoreDirectory(SetupActivity.GAME, null), "BepInEx/config/Hydralum/Fonts"), nameOf(this, file, "Font"), in));
            } catch (IOException | RuntimeException e) {
                Log.e("HydralumFont", "Could not add it", e);
                said = "That file couldn't be opened.";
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

    static String said(List<String> added) {
        return added.isEmpty() ? "That isn't a font. Pick a .ttf or .otf file, or a .zip with one in it."
                : added.size() == 1 ? "Added " + added.get(0) + ". Tap it in the list to use it."
                : "Added " + added.size() + " fonts. Tap one in the list to use it.";
    }

    static String nameOf(Context context, Uri file, String otherwise) {
        try (Cursor about = context.getContentResolver().query(file, new String[]{OpenableColumns.DISPLAY_NAME}, null, null, null)) {
            if (about != null && about.moveToFirst() && about.getString(0) != null) return about.getString(0);
        }
        return file.getLastPathSegment() == null ? otherwise : file.getLastPathSegment();
    }

    /** The names of what was added: the font itself, or every font in a zip. */
    static List<String> add(File folder, String name, InputStream in) throws IOException {
        List<String> added = new ArrayList<>();
        byte[] all = read(in);
        if (all.length > 3 && all[0] == 'P' && all[1] == 'K') {
            try (ZipInputStream zip = new ZipInputStream(new ByteArrayInputStream(all))) {
                for (ZipEntry entry; added.size() < MOST_IN_ZIP && (entry = zip.getNextEntry()) != null; ) {
                    if (!entry.isDirectory() && entry.getName().toLowerCase(java.util.Locale.ROOT).matches(".*\\.(ttf|otf)")) one(folder, entry.getName(), read(zip), added);
                }
            }
        } else one(folder, name, all, added);
        return added;
    }

    private static void one(File folder, String name, byte[] font, List<String> added) throws IOException {
        if (font.length < 12) return;
        int kind = (font[0] & 255) << 24 | (font[1] & 255) << 16 | (font[2] & 255) << 8 | font[3] & 255;
        String ending = kind == 0x00010000 || kind == 0x74727565 ? ".ttf" : kind == 0x4F54544F ? ".otf" : null;
        if (ending == null) return;
        File to = save(folder, name, "Font", ending, font);
        added.add(to.getName().substring(0, to.getName().length() - ending.length()));
    }

    /** Saves it under its own name, and never over another one: the menu may be using that. */
    static File save(File folder, String name, String otherwise, String ending, byte[] file) throws IOException {
        String clean = name.substring(Math.max(name.lastIndexOf('/'), name.lastIndexOf('\\')) + 1).replaceFirst("\\.[A-Za-z0-9]{1,5}$", "")
                .replaceAll("[^\\p{L}\\p{N} _-]", " ").replaceAll("\\s+", " ").trim();
        if (clean.isEmpty()) clean = otherwise;
        if (clean.length() > 40) clean = clean.substring(0, 40).trim();
        File to = new File(folder, clean + ending);
        for (int i = 2; to.exists(); i++) to = new File(folder, clean + " " + i + ending);
        if (!folder.isDirectory() && !folder.mkdirs()) throw new IOException("The folder can't be made");
        File part = new File(folder, to.getName() + ".part");
        try (FileOutputStream out = new FileOutputStream(part)) {
            out.write(file);
        }
        if (!part.renameTo(to)) {
            part.delete();
            throw new IOException("It couldn't be saved");
        }
        return to;
    }

    private static byte[] read(InputStream in) throws IOException {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        byte[] part = new byte[16384];
        for (int n; (n = in.read(part)) > 0; ) {
            if (out.size() + n > MOST) throw new IOException("Too big for a font");
            out.write(part, 0, n);
        }
        return out.toByteArray();
    }
}
