// Saves files without the game waiting for the phone's storage, which can take long enough to see. Hydra and Malum save
// their player lists through this during a match (see rewrite-rules.txt).

using System;
using System.Collections.Generic;
using System.IO;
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
            try
            {
                string next = path + ".new";        // a phone that closes the game halfway leaves the old file whole
                File.WriteAllText(next, text());
                File.Move(next, path, true);
            }
            catch (Exception ex) { AndroidBoot.Log.LogWarning($"Saving {Path.GetFileName(path)}: {ex.Message}"); }
        }
    }
}
