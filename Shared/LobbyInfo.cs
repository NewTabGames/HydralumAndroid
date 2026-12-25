// See Lobby Info on Android: Malum's seven small lines are unreadable on a phone, so the host, player count and code
// stay beside the crewmate, and the platform and age go in the empty part of the row, right of the map's logo.
// Used in place of Malum's own text by two lines in rewrite-rules.txt.

using InnerNet;
using TMPro;
using UnityEngine;

internal static class HydralumAndroidLobbyInfo
{
    // Percent of the game's own text size. Malum uses 40 for all of it.
    private const float Small = 40f, HostSize = 65f, Size = 70f, SideSize = 80f;
    // As wide as the text beside the crewmate may get: wider pushes the crewmate into the boxes on the left.
    private const string Widest = "Age: 4:05 (closes ~5:55)";

    // The logo ends before -2.1 and the boxes start at 0.5.
    private const string SideName = "HydralumLobbyInfo";
    private const float SideX = -0.8f;

    internal static void Show(GameContainer row, string platform, string age)
    {
        string players = row.capacity.text, name = row.gameListing.TrueHostName, host = "";
        if (!string.IsNullOrEmpty(name))
        {
            host = $"Host: {name}";
            float room = row.capacity.GetPreferredValues($"<size={Small}%>{Widest}</size>").x;
            float width = row.capacity.GetPreferredValues($"<size={Small}%>{host}</size>").x;
            float size = width > 0f && room > 0f ? Small * room / width : Small * Widest.Length / host.Length;     // by length when it can't be measured yet
            host = $"<size={Mathf.Clamp(Mathf.Floor(size), Small, HostSize):0}%>{host}</size>\n";
        }
        row.capacity.text = $"{host}<size={Size}%>{players}\n<#fb0>{GameCode.IntToGameName(row.gameListing.GameId)}</color></size>";

        TextMeshPro side = Side(row) ?? MakeSide(row);
        side.gameObject.SetActive(true);
        side.text = $"<size={SideSize}%><#c6f>{platform}</color>\n{age}</size>";
    }

    // Rows are used again, so one made while it was on may still have the text.
    internal static void Hide(GameContainer row)
    {
        TextMeshPro side = row != null && row.capacity != null ? Side(row) : null;
        if (side != null) side.gameObject.SetActive(false);
    }

    private static Transform Whole(GameContainer row) => row.capacity.transform.parent.parent;

    private static TextMeshPro Side(GameContainer row)
    {
        Transform side = Whole(row).Find(SideName);
        return side != null ? side.GetComponent<TextMeshPro>() : null;
    }

    private static TextMeshPro MakeSide(GameContainer row)
    {
        TextMeshPro side = Object.Instantiate(row.capacity, Whole(row));
        side.name = SideName;
        side.enableWordWrapping = false;
        side.alignment = TextAlignmentOptions.Center;
        side.transform.localScale = row.capacity.transform.localScale * row.capacity.transform.parent.localScale.x;
        side.transform.localPosition = new Vector3(SideX, 0f, -4.6f);
        return side;
    }
}
