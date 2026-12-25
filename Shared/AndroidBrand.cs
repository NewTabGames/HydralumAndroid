// Hydralum Android port: the Android build's own name and version, shown in the menu titles, the Info tabs
// and the presence list. Change it here only. (Global namespace so rewrite-rules.txt can name it from PC files.)
// The PC Hydralum version (PresenceTracker.CurrentHydralumVersion) still drives the required-version check.

internal static class HydralumAndroidBrand
{
    internal const string Name = "Hydralum Android Beta";
    internal const string Version = "1.0.0";

    // Sent as the presence "hydralum" version. The backend keeps at most 32 characters of it.
    // The presence list already labels this column "Hydralum", so the name is left out here.
    internal const string Presence = "Android v" + Version;

    // Opened by the "UPDATE REQUIRED" screen when the backend's required_version_android is newer than Version.
    internal const string ReleasesUrl = "https://github.com/NewTabGames/HydralumAndroid/releases";

    // Set once the touch menu shows its own "Update Required" screen, so Hydra and Malum don't dim the picture over it.
    internal const string UpdateShownKey = "HydralumAndroidUpdateShown";
    internal static bool UpdateShown => System.AppDomain.CurrentDomain.GetData(UpdateShownKey) is true;
}
