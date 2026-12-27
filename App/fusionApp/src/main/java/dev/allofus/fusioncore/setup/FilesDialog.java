package dev.allofus.fusioncore.setup;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.Dialog;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.os.Build;
import android.os.Bundle;
import android.text.InputType;
import android.text.format.DateUtils;
import android.text.format.Formatter;
import android.util.Log;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.widget.EditText;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.widget.Toast;

import java.io.File;
import java.io.IOException;
import java.util.List;

import dev.allofus.fusioncore.R;
import dev.allofus.fusioncore.tools.Utilities;

/**
 * Reads and edits the menu's files. A dialog and not a screen of its own, because the menu also opens it over the running
 * game: another screen would pause the game and drop you from the lobby.
 */
public final class FilesDialog extends Dialog {
    private static final String TAG = "HydralumFiles";
    private static final int BACK = 0xFF17191C, CARD = 0xFF101214, CONTROL = 0xFF34393F, TEXT = 0xFFECEDEE, MUTED = 0xFF9AA0A6, RED = 0xFFC42B34, WARN = 0xFFE3A63C;
    private static FilesDialog open;

    private final Activity activity;
    private final File bepInEx;
    private final SetupActivity setup;  // null over the game, where mods can't be changed
    private boolean mods;               // that tab is open, instead of a group
    private LinearLayout root;
    private MenuFiles.Group group = MenuFiles.Group.SHAPES;
    private File file;                  // the one that's open
    private MenuFiles.Text before;
    private EditText box;               // null while it's only shown
    private String saved;

    /** The menu calls this by name. `path` is a file or folder inside BepInEx, or empty for the first tab with something in it. */
    public static void open(Activity activity, String path) {
        activity.runOnUiThread(() -> {
            if (open != null && open.isShowing() && open.activity == activity) return;     // not one Android closed the screen of
            try {
                open = new FilesDialog(activity, path == null ? "" : path);
                open.show();
            } catch (RuntimeException e) {
                Log.e(TAG, "Could not open", e);
                Toast.makeText(activity, "The files couldn't be opened.", Toast.LENGTH_LONG).show();
            }
        });
    }

    /** Shows the mods again after a change, when they're open. */
    static void showMods() {
        if (open != null && open.isShowing() && open.mods && open.file == null) open.list();
    }

    private FilesDialog(Activity activity, String path) {
        super(activity, android.R.style.Theme_Material_NoActionBar);
        this.activity = activity;
        setup = activity instanceof SetupActivity one ? one : null;
        mods = setup != null && path.isEmpty();
        bepInEx = new File(Utilities.getExternalFusionCoreDirectory(SetupActivity.GAME, null), "BepInEx");
        for (MenuFiles.Group one : MenuFiles.groups()) {
            if (!one.files(bepInEx).isEmpty()) {
                group = one;
                break;
            }
        }
        String clean = path.replace('\\', '/');
        int at = clean.indexOf("/BepInEx/");
        String inside = at < 0 ? "" : clean.substring(at + "/BepInEx/".length());
        for (MenuFiles.Group one : MenuFiles.groups()) {
            if (one.holds(inside)) {
                group = one;
                File wanted = new File(bepInEx, inside);
                if (wanted.isFile()) file = wanted;
                break;
            }
            if (!inside.equals("config") && one.isIn(inside)) {
                group = one;
                break;
            }
        }
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        root = new LinearLayout(getContext());
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(BACK);
        setContentView(root, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));

        Window window = getWindow();
        window.setBackgroundDrawable(new ColorDrawable(BACK));
        window.setLayout(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT);
        window.addFlags(WindowManager.LayoutParams.FLAG_DRAWS_SYSTEM_BAR_BACKGROUNDS);
        window.setStatusBarColor(BACK);
        window.setNavigationBarColor(BACK);
        window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE | WindowManager.LayoutParams.SOFT_INPUT_STATE_HIDDEN);
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {        // otherwise the game shows next to a notch
            window.getAttributes().layoutInDisplayCutoutMode = Build.VERSION.SDK_INT >= Build.VERSION_CODES.R
                    ? WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS : WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) window.setDecorFitsSystemWindows(false);
        keepClear();

        if (file == null || !edit(file)) list();
    }

    // Clear of the notch, the phone's own bars and the keyboard
    private void keepClear() {
        int edge = dp(12);
        root.setPadding(edge, edge, edge, edge);
        root.setOnApplyWindowInsetsListener((v, insets) -> {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                android.graphics.Insets taken = insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout() | WindowInsets.Type.ime());
                v.setPadding(edge + taken.left, edge + taken.top, edge + taken.right, edge + taken.bottom);
            } else {
                v.setPadding(edge + insets.getSystemWindowInsetLeft(), edge + insets.getSystemWindowInsetTop(),
                        edge + insets.getSystemWindowInsetRight(), edge + insets.getSystemWindowInsetBottom());
            }
            return insets;
        });
    }

    // Back goes from a file to the list, and from there out.
    @Override
    public void onBackPressed() {
        if (file == null) dismiss();
        else leave(this::list);
    }

    // ---- The list ------------------------------------------------------------------------------------

    private void list() {
        file = null;
        box = null;
        root.removeAllViews();

        LinearLayout head = new LinearLayout(getContext());
        head.setGravity(Gravity.CENTER_VERTICAL);
        head.addView(text("Files", 20, TEXT, true), new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1));
        head.addView(button("Close", CONTROL, this::dismiss));
        root.addView(head);

        Flow tabs = new Flow(getContext(), dp(6));
        tabs.setPadding(0, dp(10), 0, dp(4));
        if (setup != null) tabs.addView(button("Mods", mods ? RED : CONTROL, () -> {
            mods = true;
            list();
        }));
        for (MenuFiles.Group one : MenuFiles.groups()) {
            tabs.addView(button(one.label, one == group && !mods ? RED : CONTROL, () -> {
                mods = false;
                group = one;
                list();
            }));
        }
        root.addView(tabs);

        LinearLayout rows = new LinearLayout(getContext());
        rows.setOrientation(LinearLayout.VERTICAL);
        if (mods) addMods(rows);
        List<File> files = mods ? List.of() : group.files(bepInEx);
        if (files.isEmpty() && !mods) {
            TextView none = text("Nothing here yet.", 14, MUTED, false);
            none.setPadding(dp(4), dp(14), dp(4), dp(14));
            rows.addView(none);
        }
        for (File one : files) {
            LinearLayout card = new LinearLayout(getContext());
            card.setOrientation(LinearLayout.VERTICAL);
            card.setPadding(dp(14), dp(10), dp(14), dp(10));
            card.setBackground(pressable(CARD));
            card.addView(text(MenuFiles.name(one), 15, TEXT, true));
            card.addView(text(one.getName() + ", " + Formatter.formatShortFileSize(getContext(), one.length()) + ", "
                    + DateUtils.getRelativeTimeSpanString(one.lastModified(), System.currentTimeMillis(), DateUtils.MINUTE_IN_MILLIS), 12, MUTED, false));
            card.setOnClickListener(v -> edit(one));
            rows.addView(card, gap());
        }
        GrabScrollView scroll = new GrabScrollView(getContext());
        scroll.addView(rows);
        root.addView(scroll, rest());
    }

    // ---- Mods ----------------------------------------------------------------------------------------

    private void addMods(LinearLayout rows) {
        rows.addView(button("+ Add Mod", CONTROL, setup::pickMod), gap());
        TextView note = text("Only add mods you trust. They can use your account.", 13, MUTED, false);
        note.setPadding(dp(4), dp(8), dp(4), 0);
        rows.addView(note);
        if (!setup.modsSaid().isEmpty()) {
            TextView said = text(setup.modsSaid(), 14, WARN, false);
            said.setPadding(dp(4), dp(8), dp(4), 0);
            rows.addView(said);
        }
        for (File one : setup.mods(false)) rows.addView(mod(one, false), gap());
        for (File one : setup.mods(true)) rows.addView(mod(one, true), gap());
    }

    private View mod(File one, boolean ours) {
        LinearLayout card = new LinearLayout(getContext());
        card.setGravity(Gravity.CENTER_VERTICAL);
        card.setPadding(dp(14), dp(10), dp(24), dp(10));      // clear of the scroll bar
        card.setBackground(shape(CARD));
        LinearLayout words = new LinearLayout(getContext());
        words.setOrientation(LinearLayout.VERTICAL);
        words.addView(text(one.getName(), 15, TEXT, true));
        words.addView(text(Formatter.formatShortFileSize(getContext(), one.length()) + (ours ? ", part of Hydralum" : ""), 12, MUTED, false));
        card.addView(words, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1));
        ImageView trash = new ImageView(getContext());
        trash.setImageResource(R.drawable.ic_trash);
        trash.setScaleType(ImageView.ScaleType.CENTER);
        trash.setBackground(pressable(CONTROL));
        trash.setContentDescription("Delete " + one.getName());
        trash.setFocusable(true);
        trash.setOnClickListener(v -> ask().setMessage("Delete " + one.getName() + "?" + (ours
                        ? " The menu may not work without it. To get it back, tap Restore Hydralum Files on the first screen." : ""))
                .setNegativeButton("Cancel", null).setPositiveButton("Delete", (d, w) -> setup.removeMod(one)).show());
        card.addView(trash, new LinearLayout.LayoutParams(dp(44), dp(44)));
        return card;
    }

    private LinearLayout.LayoutParams gap() {
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        gap.topMargin = dp(8);
        return gap;
    }

    // ---- One file ------------------------------------------------------------------------------------

    private boolean edit(File one) {
        try {
            before = MenuFiles.read(one);
        } catch (IOException e) {
            Log.e(TAG, "Could not read " + one, e);
            say("It couldn't be read.");
            return false;
        }
        file = one;
        saved = before.text();
        boolean canEdit = group.canEdit() && before.whole();
        root.removeAllViews();

        Flow head = new Flow(getContext(), dp(6));
        head.setPadding(0, 0, 0, dp(8));
        head.addView(button("< Back", CONTROL, this::onBackPressed));
        TextView title = text(MenuFiles.name(one), 17, TEXT, true);
        title.setPadding(dp(6), dp(9), dp(10), dp(9));
        head.addView(title);
        head.addView(button("Copy", CONTROL, this::copy));
        if (group.rename) head.addView(button("Rename", CONTROL, () -> leave(this::rename)));
        if (group.remove) head.addView(button("Delete", CONTROL, this::remove));
        if (canEdit) head.addView(button("Save", RED, () -> save(null)));
        root.addView(head);
        if (!before.whole()) root.addView(text("This file is too long to edit here. You're seeing the end of it.", 13, MUTED, false));

        TextView view;
        if (canEdit) {
            box = new EditText(getContext());
            box.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_FLAG_MULTI_LINE | InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
            box.setImeOptions(EditorInfo.IME_FLAG_NO_EXTRACT_UI | EditorInfo.IME_FLAG_NO_FULLSCREEN);
            box.setHorizontallyScrolling(group == MenuFiles.Group.SHAPES);        // a drawing falls apart when its lines wrap
            view = box;
        } else {
            box = null;
            view = new TextView(getContext());
            view.setTextIsSelectable(true);
        }
        view.setText(canEdit ? saved : MenuFiles.hideTokens(saved));
        view.setTypeface(Typeface.MONOSPACE);
        view.setTextSize(13);
        view.setTextColor(TEXT);
        view.setGravity(Gravity.TOP | Gravity.START);
        view.setPadding(dp(12), dp(10), dp(24), dp(10));      // clear of the scroll bar
        view.setBackground(shape(CARD));
        GrabScrollView scroll = new GrabScrollView(getContext());
        scroll.setFillViewport(true);
        scroll.addView(view);
        root.addView(scroll, rest());
        if (!canEdit) scroll.post(() -> scroll.fullScroll(View.FOCUS_DOWN));      // a log's newest lines are at the end
        return true;
    }

    private boolean changed() {
        return box != null && !box.getText().toString().equals(saved);
    }

    private void leave(Runnable then) {
        if (!changed()) {
            then.run();
            return;
        }
        ask().setMessage("Save your changes?").setPositiveButton("Save", (d, w) -> save(then))
                .setNegativeButton("Don't Save", (d, w) -> then.run()).setNeutralButton("Cancel", null).show();
    }

    private void save(Runnable then) {
        String text = box.getText().toString();
        int line = MenuFiles.mistake(file, text);
        if (line == 0) {
            write(text, then);
            return;
        }
        ask().setTitle("There's a mistake in it").setMessage("Look around line " + line + ". The menu can't read the file like this.")
                .setPositiveButton("Fix It", (d, w) -> goTo(line)).setNegativeButton("Save Anyway", (d, w) -> write(text, then)).show();
    }

    private void write(String text, Runnable then) {
        try {
            MenuFiles.write(file, text, before);
        } catch (IOException e) {
            Log.e(TAG, "Could not save " + file, e);
            say("It couldn't be saved: " + e.getMessage());
            return;
        }
        saved = text;
        MenuFiles.tellGame(bepInEx, file);
        say(file.getName().equals("BepInEx.cfg") ? "Saved. Restart the game to use it." : "Saved.");
        if (then != null) then.run();
    }

    private void goTo(int line) {
        String text = box.getText().toString();
        int at = 0;
        for (int i = 1; i < line && text.indexOf('\n', at) >= 0; i++) at = text.indexOf('\n', at) + 1;
        box.requestFocus();
        box.setSelection(at);
    }

    private void copy() {
        String text = box != null ? box.getText().toString() : MenuFiles.hideTokens(saved);
        ClipboardManager board = (ClipboardManager) activity.getSystemService(Context.CLIPBOARD_SERVICE);
        try {
            board.setPrimaryClip(ClipData.newPlainText(file.getName(), text));
            say("Copied.");
        } catch (RuntimeException e) {
            say("It's too long to copy.");
        }
    }

    private void remove() {
        ask().setMessage("Delete \"" + MenuFiles.name(file) + "\"? You can't get it back.").setNegativeButton("Cancel", null)
                .setPositiveButton("Delete", (d, w) -> {
                    if (!file.delete()) {
                        say("It couldn't be deleted.");
                        return;
                    }
                    MenuFiles.tellGame(bepInEx, file);
                    list();
                }).show();
    }

    private void rename() {
        EditText name = new EditText(getContext());
        name.setSingleLine(true);
        name.setImeOptions(EditorInfo.IME_FLAG_NO_EXTRACT_UI | EditorInfo.IME_FLAG_NO_FULLSCREEN);
        name.setText(MenuFiles.name(file));
        name.selectAll();
        ask().setTitle("Rename").setView(name).setNegativeButton("Cancel", null).setPositiveButton("Rename", (d, w) -> {
            String clean = MenuFiles.cleanName(name.getText().toString());
            File to = clean == null ? null : new File(file.getParentFile(), clean + file.getName().substring(file.getName().lastIndexOf('.')));
            if (to == null) say("That name can't be used.");
            else if (to.equals(file)) edit(file);
            else if (to.exists()) say("There's already one with that name.");
            else if (!file.renameTo(to)) say("It couldn't be renamed.");
            else {
                MenuFiles.tellGame(bepInEx, to);
                edit(to);
            }
        }).show();
    }

    // ---- Views ---------------------------------------------------------------------------------------

    private AlertDialog.Builder ask() {
        return new AlertDialog.Builder(getContext(), android.R.style.Theme_Material_Dialog_Alert) {
            @Override
            public AlertDialog show() {
                AlertDialog dialog = super.show();
                // The app's own color for these is too dark to read here
                for (int which : new int[]{BUTTON_POSITIVE, BUTTON_NEGATIVE, BUTTON_NEUTRAL}) {
                    if (dialog.getButton(which) != null) dialog.getButton(which).setTextColor(TEXT);
                }
                return dialog;
            }
        };
    }

    private void say(String message) {
        Toast.makeText(activity, message, Toast.LENGTH_SHORT).show();
    }

    private TextView button(String label, int color, Runnable click) {
        TextView view = text(label, 14, Color.WHITE, true);
        view.setGravity(Gravity.CENTER);
        view.setPadding(dp(14), dp(10), dp(14), dp(10));
        view.setBackground(pressable(color));
        view.setOnClickListener(v -> click.run());
        return view;
    }

    private TextView text(String value, int size, int color, boolean bold) {
        TextView view = new TextView(getContext());
        view.setText(value);
        view.setTextSize(size);
        view.setTextColor(color);
        if (bold) view.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        return view;
    }

    private RippleDrawable pressable(int color) {
        return new RippleDrawable(ColorStateList.valueOf(0x33FFFFFF), shape(color), null);
    }

    private GradientDrawable shape(int color) {
        GradientDrawable shape = new GradientDrawable();
        shape.setColor(color);
        shape.setCornerRadius(dp(8));
        return shape;
    }

    private static LinearLayout.LayoutParams rest() {
        return new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 0, 1);
    }

    private int dp(float value) {
        return Math.round(value * getContext().getResources().getDisplayMetrics().density);
    }

    /** Puts its views next to each other, on as many lines as they need. */
    private static final class Flow extends ViewGroup {
        private final int gap;

        Flow(Context context, int gap) {
            super(context);
            this.gap = gap;
        }

        @Override
        protected void onMeasure(int widthSpec, int heightSpec) {
            int width = MeasureSpec.getSize(widthSpec);
            for (int i = 0; i < getChildCount(); i++) {
                getChildAt(i).measure(MeasureSpec.makeMeasureSpec(width - getPaddingLeft() - getPaddingRight(), MeasureSpec.AT_MOST),
                        MeasureSpec.makeMeasureSpec(0, MeasureSpec.UNSPECIFIED));
            }
            setMeasuredDimension(width, place(width, false));
        }

        @Override
        protected void onLayout(boolean changed, int left, int top, int right, int bottom) {
            place(right - left, true);
        }

        private int place(int width, boolean lay) {
            int x = getPaddingLeft(), y = getPaddingTop(), line = 0;
            for (int i = 0; i < getChildCount(); i++) {
                View child = getChildAt(i);
                int w = child.getMeasuredWidth(), h = child.getMeasuredHeight();
                if (x > getPaddingLeft() && x + w > width - getPaddingRight()) {
                    x = getPaddingLeft();
                    y += line + gap;
                    line = 0;
                }
                if (lay) child.layout(x, y, x + w, y + h);
                x += w + gap;
                line = Math.max(line, h);
            }
            return y + line + getPaddingBottom();
        }
    }
}
