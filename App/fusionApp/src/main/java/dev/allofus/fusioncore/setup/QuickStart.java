package dev.allofus.fusioncore.setup;

import android.content.SharedPreferences;

/**
 * Hydralum: whether the next start uses the code that was compiled ahead (tools/precompile.ps1). If such a start stopped
 * before the menu loaded, the next one lets the phone compile everything. If it happens again, that stays until the app is updated.
 */
final class QuickStart {
    private static final String QUICK = "quick", STOPPED = "quick_stopped", VERSION = "quick_version";

    private QuickStart() {
    }

    static boolean next(SharedPreferences saved, ModFiles.Start last, long version) {
        boolean same = saved.getLong(VERSION, 0) == version, was = same && saved.getBoolean(QUICK, false);
        int stopped = same ? saved.getInt(STOPPED, 0) : 0;
        if (was && last == ModFiles.Start.LOADED) stopped = 0;
        else if (was && last != ModFiles.Start.NONE) stopped++;
        boolean quick = stopped == 0 || stopped == 1 && !was;
        saved.edit().putBoolean(QUICK, quick).putInt(STOPPED, stopped).putLong(VERSION, version).apply();
        return quick;
    }
}
