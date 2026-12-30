package dev.allofus.fusioncore.setup;

import android.content.Context;
import android.net.Uri;
import android.util.Base64;

import org.json.JSONException;
import org.json.JSONObject;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.Locale;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * The player's own Innersloth sign-in, saved before the game starts. The game reads the same file: see Shared/AccountLogin.cs,
 * which has the same rules. It lasts about an hour. It stays in the app's private storage, out of Android's backups, and
 * is never logged.
 */
public final class Account {
    static final String SIGN_IN = "https://accounts.innersloth.com/";
    /** Tells the menu where the file is. */
    public static final String VARIABLE = "HYDRALUM_ACCOUNT";
    private static final long SPARE = 60;       // seconds it must still last

    /** ends: when it stops working, in seconds since 1970. */
    record Saved(long ends, String email) {
        boolean works() {
            return minutes() >= 0 && ends - now() > SPARE;
        }

        long minutes() {
            return (ends - now()) / 60;
        }
    }

    static final class Refused extends Exception {
        Refused(String why) {
            super(why);
        }
    }

    private Account() {
    }

    public static File file(Context context) {
        return new File(context.getNoBackupFilesDir(), "hydralum-account.txt");
    }

    private static long now() {
        return System.currentTimeMillis() / 1000;
    }

    /** null when not signed in. */
    static Saved read(File file) {
        try {
            return file.isFile() ? parse(text(file), Math.min(now(), file.lastModified() / 1000)) : null;
        } catch (IOException | Refused e) {
            return null;
        }
    }

    static String text(File file) throws IOException {
        return new String(Files.readAllBytes(file.toPath()), StandardCharsets.UTF_8).trim();
    }

    /** Takes the address of the page the player ends up on, or the sign-in itself. */
    static Saved save(File file, String pasted) throws Refused, IOException {
        String text = pasted == null ? "" : pasted.trim();
        if (text.isEmpty()) throw new Refused("Nothing to paste. Copy the page address from your browser first.");
        text = find(text);
        Saved saved = check(text);

        File part = new File(file.getPath() + ".part");
        try (FileOutputStream out = new FileOutputStream(part)) {
            out.write(text.getBytes(StandardCharsets.UTF_8));
            out.getFD().sync();
        } catch (IOException e) {
            part.delete();
            throw e;
        }
        if (!part.renameTo(file)) {
            part.delete();
            throw new IOException("The sign-in could not be saved");
        }
        return saved;
    }

    /** The sign-in in what was pasted or shared. Some browsers put the page's title in front of the address. */
    static String find(String text) throws Refused {
        Matcher addresses = Pattern.compile("https?://\\S+", Pattern.CASE_INSENSITIVE).matcher(text);
        Refused why = null;
        while (addresses.find()) {
            try {
                return fromAddress(Uri.parse(addresses.group()));
            } catch (Refused e) {
                if (why == null) why = e;
            }
        }
        if (why != null) throw why;
        return text.trim();
    }

    static Saved check(String signIn) throws Refused {
        Saved saved = parse(signIn, now());
        if (!saved.works()) throw new Refused("That sign-in has already expired. Sign in again and use the new page. If it's new, check your phone's clock.");
        return saved;
    }

    static void signOut(File file) throws IOException {
        if (!file.delete() && file.exists()) throw new IOException("The sign-in could not be removed");
    }

    private static String fromAddress(Uri page) throws Refused {
        String host = page.getHost() == null ? "" : page.getHost().toLowerCase(Locale.ROOT);
        if (!host.equals("innersloth.com") && !host.endsWith(".innersloth.com")) {
            throw new Refused("That address isn't from innersloth.com. Use the page you end up on after signing in.");
        }
        for (String name : new String[]{"id_token", "token", "access_token"}) {
            for (String part : new String[]{page.getEncodedFragment(), page.getEncodedQuery()}) {
                if (part == null) continue;
                for (String pair : part.split("&")) if (pair.startsWith(name + "=")) return Uri.decode(pair.substring(name.length() + 1));
            }
        }
        throw new Refused("That address has no sign-in in it. Finish signing in first, then use the page you end up on.");
    }

    // Only what is needed to show it. Innersloth's servers check if it's real.
    // since: when it was saved. It can't last longer than it does when it's new, whatever the phone's clock says.
    private static Saved parse(String token, long since) throws Refused {
        String[] parts = token.split("\\.", -1);
        if (parts.length != 3) throw new Refused("That isn't a sign-in. Copy the whole address of the page you end up on.");
        try {
            JSONObject about = new JSONObject(new String(Base64.decode(parts[1], Base64.URL_SAFE | Base64.NO_WRAP), StandardCharsets.UTF_8));
            long ends = about.getLong("exp"), made = about.optLong("iat");
            if (made > 0) ends = Math.min(ends, since + ends - made);
            return new Saved(ends, about.optString("email"));
        } catch (JSONException | IllegalArgumentException e) {
            throw new Refused("That sign-in couldn't be read. Copy the whole address and try again.");
        }
    }
}
