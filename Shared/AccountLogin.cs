// Hydralum Android port: Innersloth account sign-in.
//
// Under FusionCore the game runs inside FusionCore's own app, so Google Play Games can't give it a sign-in
// token (Google only issues those to the genuine Among Us app) and the game falls back to a guest account:
// quick chat only. The game's own login code is:
//
//   EOSManager.OnGoogleAuthenticated -> PlayGamesPlatform.GetIdToken() -> ConnectInterface.Login(GoogleIdToken)
//
// The player signs in with microG (the app's MicroG.java), which renews it by itself. Or, when that doesn't work on their
// phone, they sign in themselves on Innersloth's official site (accounts.innersloth.com), copies the
// page address they land on (it carries their Google ID token, issued through Innersloth's own sign-in),
// and pastes it into the Account panel. A postfix on PlayGamesPlatform.GetIdToken then hands that token to
// the game's normal login, so the player is on their real account with their account's normal permissions.
// Either way the token is the player's own, for their own account.
//
// The token is a short-lived (about 1 hour) Google ID token. It's kept only in the app's private storage
// (the app's setup screen, Account.java, saves it to the same file), never on shared storage, and never logged.

using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using HarmonyLib;
using UnityEngine;

#if HYDRA
namespace HydralumAndroid.Hydra;
#else
namespace HydralumAndroid.Malum;
#endif

internal static class AccountLogin
{
    internal const string SignInUrl = "https://accounts.innersloth.com/";
    // The game's Google OAuth web client ID (in global-metadata.dat). EOS checks the token's audience.
    private const string GameClientId = "229679017402-kjalm0imngijq5q4vhesmsvqqgm2h5t7.apps.googleusercontent.com";

    private static string token;          // raw JWT, or null
    private static long expiresUnix;      // "exp" claim
    private static string audience = "";
    private static string email = "";
    private static bool loaded;
    private static long nextLook;
    private static DateTime seen;         // when the file in use was written
    private static bool used, pasted;      // since the game was started
    private static string usedBy = "";    // the account the game is signed in to
    private static long askedUntil;       // microG's window was opened
    private static bool microG;            // the app renews it

    // The app says where. Older versions of it don't.
    internal static string StorePath =>
        Environment.GetEnvironmentVariable("HYDRALUM_ACCOUNT") is { Length: > 0 } path ? path : OldStorePath;
    private static string OldStorePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hydralum-account.txt");

    // The app writes it while microG is in use (MicroG.java).
    private static string MicroGPath => Path.Combine(Path.GetDirectoryName(StorePath), "hydralum-microg.txt");

    // Owner plugin only (one hook per game).
    internal static void Install()
    {
        try { if (StorePath != OldStorePath) File.Delete(OldStorePath); } catch { }     // from before; long expired
        Load();
        MethodInfo getIdToken = AccessTools.Method(typeof(GooglePlayGames.PlayGamesPlatform), nameof(GooglePlayGames.PlayGamesPlatform.GetIdToken));
        AndroidBoot.Harmony.Patch(getIdToken, postfix: new HarmonyMethod(typeof(AccountLogin), nameof(GetIdTokenPostfix)));
        AndroidBoot.Log.LogInfo(HasUsableToken
            ? $"Innersloth sign-in token loaded (expires in {Remaining.TotalMinutes:0} min)"
            : "No Innersloth sign-in token saved; the game will use its normal (guest) login");
    }

    private static void GetIdTokenPostfix(ref string __result)
    {
        try
        {
            if (!string.IsNullOrEmpty(__result)) return; // a real Google Play token: leave it alone
            Load();
            if (HasUsableToken && !Refused())
            {
                __result = token;
                used = true;
                usedBy = email;
                AndroidBoot.Log.LogInfo("Using the saved Innersloth sign-in for the game's Google login");
            }
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogError($"Sign-in token hook: {ex.Message}");
        }
    }

    // The game asks again right away when its login is refused, and never stops by itself. So after a few times microG gets
    // a new one, and when there's still none that works the game goes on without: a guest, and the sign-in window opens.
    private const int Tries = 3;
    private const long Again = 30_000, RenewalTime = 20_000;
    private static string given, refused;
    private static int times;
    private static long givenAt, renewalEnds;

    private static bool Refused()
    {
        long now = Environment.TickCount64;
        if (now - givenAt > Again) renewalEnds = 0;
        if (token != given || now - givenAt > Again) times = 0;
        given = token;
        givenAt = now;
        if (++times <= Tries) return false;
        if (renewalEnds == 0 && microG && Renew())
        {
            renewalEnds = now + RenewalTime;
            AndroidBoot.Log.LogWarning("The saved sign-in was refused, asking microG for a new one");
        }
        if (now < renewalEnds) return false;       // the game keeps trying meanwhile
        renewalEnds = 0;
        refused = token;
        AndroidBoot.Log.LogWarning("The saved sign-in was refused, so the game goes on without it. Is the phone's clock right?");
        return true;
    }

    // The app does it (MicroG.java) and saves it where Load looks.
    private static bool Renew()
    {
        try
        {
            var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            new AndroidJavaClass("dev.allofus.fusioncore.setup.MicroG").CallStatic("refused", player.GetStatic<AndroidJavaObject>("currentActivity"), AndroidFolders.Text(token));
            return true;
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Asking microG: {ex.Message}");
            return false;
        }
    }

    internal static bool HasUsableToken => HasToken && token != refused && Remaining > TimeSpan.FromSeconds(60);
    internal static TimeSpan Remaining => expiresUnix == 0 ? TimeSpan.Zero : DateTimeOffset.FromUnixTimeSeconds(expiresUnix) - DateTimeOffset.UtcNow;
    internal static bool HasToken { get { Load(); return token != null; } }
    internal static string Email => email;
    internal static bool Used => used;
    // Signed in while the game was open, so it doesn't use it yet
    internal static bool IsNew { get { Load(); return pasted && !used && HasUsableToken; } }
    // The player changes the account now: asking again for the same sign-in isn't the game refusing it
    internal static void Taken()
    {
        pasted = false;
        times = 0;
    }
    internal static void Asked() => askedUntil = Environment.TickCount64 + 300_000;

    // The newest sign-in for the account the game is already on, or null.
    internal static string Renewed()
    {
        Load();
        return HasUsableToken && email.Length > 0 && email == usedBy ? token : null;
    }

    // One line for the touch menu's sign-in row.
    internal static string Note
        => !HasToken ? "Not signed in. Needed for free chat."
            : !HasUsableToken && MicroG ? "microG couldn't renew your sign-in. Sign in again for free chat."
            : !HasUsableToken ? "Your sign-in has expired. Sign in again for free chat."
            : AccountSwitch.SigningIn || pasted && !used ? "Saved. The game uses it at the main menu."
            : AccountSwitch.IsGuest ? "You're playing as a guest. Your sign-in is saved."
            : MicroG ? "Signed in. It renews by itself."
            : $"Signed in. Expires in {(int)Remaining.TotalMinutes} min.";
    internal static bool MicroG { get { Load(); return microG; } }

    internal static bool AudienceMatches => audience == GameClientId;

    // Accepts the page address from accounts.innersloth.com (id_token in the query or fragment) or a raw token.
    // Returns null on success, else an error message.
    internal static string TrySet(string input)
    {
        string text = (input ?? "").Trim();
        if (text.Length == 0) return "Nothing to paste. Copy the page address from your browser first.";

        string jwt = text;
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            Uri uri;
            try { uri = new Uri(text); } catch { return "That isn't a valid link."; }
            string host = uri.Host.ToLowerInvariant();
            if (host != "innersloth.com" && !host.EndsWith(".innersloth.com"))
                return "That link isn't from innersloth.com. Use the address of the Innersloth sign-in page you end up on.";
            // accounts.innersloth.com/account-management?store=google&token=<JWT>&mergeId=...
            foreach (string key in new[] { "id_token", "token", "access_token" })
            {
                jwt = QueryValue(uri.Fragment, key) ?? QueryValue(uri.Query, key);
                if (jwt != null) break;
            }
            if (jwt == null) return "That link has no sign-in token in it. Finish signing in first, then copy the address.";
        }

        if (!TryParse(jwt, DateTime.UtcNow, out long exp, out string aud, out string mail, out string error)) return error;
        if (DateTimeOffset.FromUnixTimeSeconds(exp) <= DateTimeOffset.UtcNow.AddSeconds(60)) return "That sign-in has already expired. Sign in again and paste the new link. If it's new, check your phone's clock.";

        token = jwt; expiresUnix = exp; audience = aud; email = mail; pasted = true; used = false;
        StopMicroG();
        Save();
        return null;
    }

    internal static void SignOut()
    {
        token = null; expiresUnix = 0; audience = ""; email = "";
        seen = default;
        StopMicroG();
        try { if (File.Exists(StorePath)) File.Delete(StorePath); } catch { }
    }

    // Otherwise the app would put its own sign-in back.
    private static void StopMicroG()
    {
        microG = false;
        try { File.Delete(MicroGPath); }
        catch (Exception ex) { AndroidBoot.Log.LogWarning($"Could not turn microG off: {ex.Message}"); }
    }

    private static void Load()
    {
        if (loaded && Environment.TickCount64 < nextLook) return;
        nextLook = Environment.TickCount64 + 1000;
        try
        {
            microG = File.Exists(MicroGPath);
            // The app can save a new one while the game is open (renewed by microG, or shared from the browser)
            DateTime written = File.Exists(StorePath) ? File.GetLastWriteTimeUtc(StorePath) : default;
            if (loaded && written == seen) return;
            bool again = loaded;
            string before = email;
            loaded = true;
            seen = written;
            token = null; expiresUnix = 0; audience = ""; email = "";
            if (written == default) return;
            string jwt = File.ReadAllText(StorePath).Trim();
            if (TryParse(jwt, written, out long exp, out string aud, out string mail, out _))
            {
                token = jwt; expiresUnix = exp; audience = aud; email = mail;
            }
            // Renewing the account the game already uses changes nothing, unless the player just signed in again
            if (again && (Environment.TickCount64 < askedUntil || !(used && microG && email == before))) { pasted = true; used = false; askedUntil = 0; }
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Could not read the saved sign-in: {ex.Message}");
        }
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath));
            File.WriteAllText(StorePath, token ?? "");
            seen = File.GetLastWriteTimeUtc(StorePath);
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Could not save the sign-in: {ex.Message}");
        }
    }

    // Reads exp/aud/email from the JWT payload. The signature is checked by EOS, not here.
    // It can't last longer than it does when it's new, counted from when it was saved, whatever the phone's clock says.
    private static bool TryParse(string jwt, DateTime saved, out long exp, out string aud, out string mail, out string error)
    {
        exp = 0; aud = ""; mail = ""; error = null;
        string[] parts = (jwt ?? "").Split('.');
        if (parts.Length != 3) { error = "That doesn't look like a sign-in token."; return false; }
        try
        {
            string b64 = parts[1].Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            using JsonDocument doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b64)));
            JsonElement root = doc.RootElement;
            if (!root.TryGetProperty("exp", out JsonElement expEl) || !expEl.TryGetInt64(out exp)) { error = "The token has no expiry."; return false; }
            if (root.TryGetProperty("iat", out JsonElement iatEl) && iatEl.TryGetInt64(out long made) && made > 0)
                exp = Math.Min(exp, Math.Min(new DateTimeOffset(saved).ToUnixTimeSeconds(), DateTimeOffset.UtcNow.ToUnixTimeSeconds()) + exp - made);
            if (root.TryGetProperty("aud", out JsonElement audEl))
                aud = audEl.ValueKind == JsonValueKind.Array ? (audEl.EnumerateArray().FirstOrDefaultString() ?? "") : (audEl.GetString() ?? "");
            if (root.TryGetProperty("email", out JsonElement mailEl)) mail = mailEl.GetString() ?? "";
            return true;
        }
        catch
        {
            error = "That token couldn't be read.";
            return false;
        }
    }

    private static string FirstOrDefaultString(this JsonElement.ArrayEnumerator items)
    {
        foreach (JsonElement item in items) return item.GetString();
        return null;
    }

    private static string QueryValue(string part, string key)
    {
        if (string.IsNullOrEmpty(part)) return null;
        foreach (string pair in part.TrimStart('?', '#').Split('&'))
        {
            int eq = pair.IndexOf('=');
            if (eq > 0 && pair.Substring(0, eq) == key) return Uri.UnescapeDataString(pair.Substring(eq + 1));
        }
        return null;
    }
}

// The Account panel: shown from the touch overlay's "Account" button. Drawn as a solid window (Unity's
// default IMGUI box is see-through, so game popups behind it showed through the text).
internal static class AccountPanel
{
    internal static bool Visible;
    private static string status = "";

    internal static void Open(string message)
    {
        status = message;
        Visible = true;
    }

    private static readonly Color Background = new Color(0.07f, 0.07f, 0.09f, 1f);
    private static readonly Color TitleBar = new Color(0.12f, 0.12f, 0.16f, 1f);
    private static readonly Color Accent = new Color(0.55f, 0.25f, 0.95f, 1f);
    private static readonly Color ButtonNormal = new Color(0.20f, 0.20f, 0.26f, 1f);
    private static readonly Color ButtonActive = new Color(0.36f, 0.22f, 0.62f, 1f);
    private static readonly Color Muted = new Color(0.78f, 0.78f, 0.84f, 1f);
    private static readonly Color Good = new Color(0.35f, 0.95f, 0.55f, 1f);
    private static readonly Color Warn = new Color(1f, 0.75f, 0.3f, 1f);

    private static Texture2D bgTex, barTex, accentTex, btnTex, btnActiveTex;

    private static Texture2D Solid(ref Texture2D cache, Color color)
    {
        if (cache != null) return cache; // Unity null check: textures can be unloaded on scene change
        cache = new Texture2D(1, 1);
        cache.SetPixel(0, 0, color);
        cache.Apply();
        cache.hideFlags = HideFlags.HideAndDontSave;
        return cache;
    }

    // GUI.DrawTexture and the string overloads of Box/Button(…, GUIStyle) are stripped from the Android
    // game build; Box/Button(Rect, GUIContent, GUIStyle) and Label(Rect, string, GUIStyle) are native.
    private static GUIStyle fillStyle;
    private static readonly GUIContent Empty = new GUIContent("");

    private static void Fill(Rect rect, Texture2D texture)
    {
        fillStyle ??= new GUIStyle();
        fillStyle.normal.background = texture;
        GUI.Box(rect, Empty, fillStyle);
    }

    private static bool Button(Rect rect, string text, GUIStyle style) => GUI.Button(rect, new GUIContent(text), style);

    private static GUIStyle LabelStyle(int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = true, alignment = anchor };
        style.normal.textColor = color;
        if (bold) style.fontStyle = FontStyle.Bold;
        return style;
    }

    private static GUIStyle ButtonStyle(int size)
    {
        var style = new GUIStyle(GUI.skin.button) { fontSize = size, alignment = TextAnchor.MiddleCenter };
        style.normal.background = Solid(ref btnTex, ButtonNormal);
        style.hover.background = Solid(ref btnTex, ButtonNormal);
        style.active.background = Solid(ref btnActiveTex, ButtonActive);
        style.normal.textColor = Color.white;
        style.hover.textColor = Color.white;
        style.active.textColor = Color.white;
        return style;
    }

    private const string Steps =
        "1. Tap Sign In with microG and pick your Google account. It renews by itself.\n" +
        "2. The game signs in by itself at the main menu.\n\n" +
        "If microG doesn't work, use a link. It lasts an hour: tap Open Sign-In and sign in. Then copy the page's URL and tap Paste & Save, or tap Share in the browser's menu, then Hydralum.";

    // The app's own window (MicroGActivity.java), over the game.
    private static string OpenMicroG()
    {
        try
        {
            var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            new AndroidJavaClass("dev.allofus.fusioncore.setup.MicroGActivity").CallStatic("open", player.GetStatic<AndroidJavaObject>("currentActivity"));
            AccountLogin.Asked();
            return "After you pick your account, the game signs in at the main menu.";
        }
        catch (Exception ex)
        {
            AndroidBoot.Log.LogWarning($"Opening microG: {ex.Message}");
            return "microG couldn't be opened. Use a link instead.";
        }
    }

    internal static void Draw(float u)
    {
        if (!Visible) return;

        // Status line.
        string state; Color stateColor;
        if (!AccountLogin.HasToken) { state = "Not signed in. The game is using a guest account (quick chat only)."; stateColor = Warn; }
        else if (!AccountLogin.HasUsableToken && AccountLogin.MicroG) { state = "microG couldn't renew your sign-in. Try it again, or use a link."; stateColor = Warn; }
        else if (!AccountLogin.HasUsableToken) { state = "Your sign-in has expired. Sign in again and paste the new link."; stateColor = Warn; }
        else if (AccountSwitch.IsGuest) { state = "You're playing as a guest. Your sign-in is saved."; stateColor = Warn; }
        else
        {
            state = $"Signed in{(AccountLogin.Email.Length > 0 ? " as " + AccountLogin.Email : "")}. {(AccountLogin.MicroG ? "It renews by itself." : $"Expires in {Math.Max(0, (int)AccountLogin.Remaining.TotalMinutes)} min.")}";
            stateColor = Good;
            if (!AccountLogin.AudienceMatches) { state += " This token wasn't issued for Among Us, so the game may reject it."; stateColor = Warn; }
        }
        // As tall as its text needs. If that's taller than the screen, everything gets a bit smaller.
        GUIStyle stateStyle, body;
        float w, h, stateHeight, stepsHeight, statusHeight;
        while (true)
        {
            stateStyle = LabelStyle((int)(u * 0.31f), stateColor, bold: true);
            body = LabelStyle((int)(u * 0.29f), Muted);
            w = Mathf.Min(Screen.width * 0.72f, u * 14f);
            float room = w - u * 0.8f;
            stateHeight = stateStyle.CalcHeight(new GUIContent(state), room);
            stepsHeight = body.CalcHeight(new GUIContent(Steps), room);
            statusHeight = Mathf.Max(u * 0.8f, body.CalcHeight(new GUIContent(status), room));
            h = u * 5.9f + stateHeight + stepsHeight + statusHeight;
            if (h <= Screen.height * 0.96f || u < 20f) break;
            u *= 0.94f;
        }
        var area = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
        float border = Mathf.Max(2f, u * 0.05f), barH = u * 1.0f;

        // Frame: accent border, solid body, title bar.
        Fill(new Rect(area.x - border, area.y - border, area.width + border * 2, area.height + border * 2), Solid(ref accentTex, Accent));
        Fill(area, Solid(ref bgTex, Background));
        Fill(new Rect(area.x, area.y, area.width, barH), Solid(ref barTex, TitleBar));
        Fill(new Rect(area.x, area.y + barH, area.width, border), Solid(ref accentTex, Accent));

        GUIStyle title = LabelStyle((int)(u * 0.40f), Color.white, bold: true, anchor: TextAnchor.MiddleLeft);
        GUIStyle button = ButtonStyle((int)(u * 0.31f));

        float pad = u * 0.4f;
        GUI.Label(new Rect(area.x + pad, area.y, area.width - pad * 2, barH), "Innersloth Account", title);
        if (Button(new Rect(area.xMax - u * 1.9f, area.y + u * 0.15f, u * 1.6f, barH - u * 0.3f), "Close", button)) Visible = false;

        float x = area.x + pad, cw = area.width - pad * 2, y = area.y + barH + u * 0.35f;

        GUI.Label(new Rect(x, y, cw, stateHeight), state, stateStyle);
        y += stateHeight + u * 0.2f;

        GUI.Label(new Rect(x, y, cw, stepsHeight), Steps, body);
        y += stepsHeight + u * 0.25f;

        float gap = u * 0.3f, bw = (cw - gap) / 2f, bh = u * 1.0f;
        var main = new GUIStyle(button);
        main.normal.background = main.hover.background = Solid(ref btnActiveTex, ButtonActive);
        if (Button(new Rect(x, y, cw, bh), "Sign In with microG", main)) status = OpenMicroG();
        y += bh + gap;
        if (Button(new Rect(x, y, bw, bh), "Open Sign-In", button))
        {
            Application.OpenURL(AccountLogin.SignInUrl);
            status = "Sign in, then copy the page's URL and tap Paste & Save, or share the page to Hydralum.";
        }
        if (Button(new Rect(x + bw + gap, y, bw, bh), "Paste & Save", button))
        {
            string error = AccountLogin.TrySet(GUIUtility.systemCopyBuffer);
            GUIUtility.systemCopyBuffer = ""; // don't leave the sign-in on the clipboard
            status = error ?? AccountSwitch.ToAccount();
        }
        y += bh + gap;

        bool back = AccountSwitch.IsGuest && AccountLogin.HasUsableToken;
        bw = (cw - gap * 2) / 3f;
        if (Button(new Rect(x, y, bw, bh), back ? "Use My Account" : "Play as Guest", button))
        {
            status = back ? AccountSwitch.ToAccount()
                : AccountSwitch.IsGuest ? "You're already playing as a guest."
                : AccountSwitch.ToGuest();
        }
        if (Button(new Rect(x + bw + gap, y, bw, bh), "Sign Out", button))
        {
            AccountLogin.SignOut();
            status = AccountSwitch.IsGuest ? "Signed out." : "Signed out. " + AccountSwitch.ToGuest();
        }
        if (Button(new Rect(x + (bw + gap) * 2, y, bw, bh), "Close Game", button)) Application.Quit();
        y += bh + gap;

        if (status.Length > 0) GUI.Label(new Rect(x, y, cw, statusHeight), status, body);
    }
}
