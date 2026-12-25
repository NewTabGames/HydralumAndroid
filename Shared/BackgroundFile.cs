// Saves files without the game waiting for the phone's storage, which can take long enough to see. Hydra and Malum save
// their settings, and their player lists during a match, through this (see rewrite-rules.txt).

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

#if HYDRA
namespace HydralumAndroid.Hydra;
#else
namespace HydralumAndroid.Malum;
#endif

internal static class BackgroundFile
{
    private static readonly Dictionary<string, Func<string>> waiting = new();
    private static bool running;

    // `text` runs on another thread: it may only use data nothing else changes.
    internal static void Write(string path, Func<string> text)
    {
        lock (waiting)
        {
            waiting[path] = text;       // only the newest is worth saving
            if (running) return;
            running = true;
        }
        Task.Run(Work);
    }

    private static void Work()
    {
        while (true)
        {
            string path = null;
            Func<string> text = null;
            lock (waiting)
            {
                foreach (var one in waiting) { path = one.Key; text = one.Value; break; }
                if (path == null) { running = false; return; }
                waiting.Remove(path);
            }
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    string next = path + ".new";        // a phone that closes the game halfway leaves the old file whole
                    File.WriteAllText(next, text());
                    File.Move(next, path, true);
                    break;
                }
                catch (Exception ex)
                {
                    if (attempt == 3) AndroidBoot.Log.LogWarning($"Saving {Path.GetFileName(path)}: {ex.Message}");
                    else Thread.Sleep(20 * attempt);        // something else may be reading it
                }
            }
        }
    }

    // Before a file is read again, or the phone puts the game away. Half a second at most.
    internal static void Finish()
    {
        for (int i = 0; i < 100; i++)
        {
            lock (waiting) if (!running) return;
            Thread.Sleep(5);
        }
    }

    // In place of a StreamWriter: saves once everything is written. A new file is there at once, because the lists of
    // configs and profiles are read from the folder right after one is made.
    internal sealed class Writer : StringWriter
    {
        private readonly string path;
        private bool done;

        internal Writer(string path) => this.path = path;

        protected override void Dispose(bool disposing)
        {
            if (!done)
            {
                done = true;
                string text = ToString();
                if (File.Exists(path)) BackgroundFile.Write(path, () => text);
                else File.WriteAllText(path, text);
            }
            base.Dispose(disposing);
        }
    }
}
