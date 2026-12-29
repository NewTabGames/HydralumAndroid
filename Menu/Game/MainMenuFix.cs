// The pages in the main menu's big panel (Play, Online, Enter Code, My Account, Redeem) are far off to one side on phones
// with a camera in the screen: the game moves them for the camera's strip and then again, eight times as far, because they
// sit in a stretched panel. They belong in its middle. The game places them every frame, so this does too, after it.

using System.Collections.Generic;
using UnityEngine;

namespace HydralumMobile;

internal static class MainMenuFix
{
    private static readonly List<Transform> pages = new();
    private static MainMenuManager menu;
    private static float nextLook;

    internal static void Tick()
    {
        if (menu == null)
        {
            pages.Clear();
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.5f;
            if (LobbyBehaviour.Instance != null || ShipStatus.Instance != null) return;
            menu = Object.FindObjectOfType<MainMenuManager>();
            if (menu == null || menu.gameModeButtons == null) return;
            Transform panel = menu.gameModeButtons.transform.parent;
            for (int i = 0; i < panel.childCount; i++)
            {
                Transform page = panel.GetChild(i);
                AspectPosition place = page.GetComponent<AspectPosition>();
                if (place != null && place.Alignment == AspectPosition.EdgeAlignments.Center) pages.Add(page);
            }
            Platform.LogInfo($"Main menu: {pages.Count} pages, camera strip {Screen.width - Screen.safeArea.width:0} of {Screen.width}");
        }
        foreach (Transform page in pages)
        {
            if (page == null || !page.gameObject.activeInHierarchy) continue;
            Vector3 at = page.localPosition;
            if (at.x != 0f) page.localPosition = new Vector3(0f, at.y, at.z);
        }
    }
}
