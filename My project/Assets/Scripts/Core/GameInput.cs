using UnityEngine;

/// <summary>
/// Dit si les actions de jeu (regarder, interagir, inventaire, lampe...) sont permises :
/// souris capturée et pas de pavé à code ouvert.
/// En test automatique sans fenêtre (build -batchmode), la souris ne peut pas être capturée :
/// TestMode remplace la capture.
/// </summary>
public static class GameInput
{
    public static bool TestMode;

    public static bool Allowed =>
        (Cursor.lockState == CursorLockMode.Locked || TestMode) && !CodePanel.IsOpen
        && (PlayerController.Local == null || !PlayerController.Local.Downed);   // coop : à terre, on ne fait plus rien
}
