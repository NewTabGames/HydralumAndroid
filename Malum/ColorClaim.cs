// How Color Sniper asks for its color. As host the game answers at once, inside the same call, and that answer makes Color
// Sniper look again. When the game counts a color as taken and Color Sniper doesn't (someone who dropped out while joining has
// their data here, but no character), it gave another color and was asked again without end, which closed the game.

namespace HydralumAndroid.Malum;

internal static class ColorClaim
{
    private static bool asking;

    internal static void Take(byte color)
    {
        if (asking || Taken(color)) return;
        asking = true;
        try { PlayerControl.LocalPlayer.CmdCheckColor(color); }
        finally { asking = false; }
    }

    // The way PlayerControl.CheckColor decides it
    private static bool Taken(byte color)
    {
        GameData data = GameData.Instance;
        if (data == null || data.AllPlayers == null) return false;
        byte me = PlayerControl.LocalPlayer.PlayerId;
        foreach (NetworkedPlayerInfo p in data.AllPlayers)
            if (p != null && !p.Disconnected && p.PlayerId != me && p.DefaultOutfit != null && p.DefaultOutfit.ColorId == color) return true;
        return false;
    }
}
