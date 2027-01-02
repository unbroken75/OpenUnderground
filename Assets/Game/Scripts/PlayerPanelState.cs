/// <summary>
/// Which full-screen player panel is active (magic vs inventory). Mutually exclusive.
/// </summary>
public enum EPlayerPanel
{
    None,
    Magic,
    Inventory
}

/// <summary>
/// Single source of truth for magic/inventory panel toggles (keyboard + gamepad).
/// </summary>
public static class PlayerPanelState
{
    public static EPlayerPanel ActivePanel { get; private set; }

    /// <summary>
    /// Gap between a panel (inventory, magic, stats) and the screen's top and side edges: the
    /// same as between the compass and the bottom edge, so the frame is even all round.
    /// </summary>
    public const int PanelMargin = 12;

    // A panel slides in from the side of the screen it stands at, and from the top where the interface is kept to the
    // middle of a wide screen (UiScale.SideGap): the way from the side is long there (the user's choice, 2 January 2027).

    /// <summary>How much of its way from the side a panel has made when it is open by lerpIn, 0 to 1.</summary>
    public static float SlideAcross(float lerpIn) => UiScale.SideGap > 0f ? 1f : lerpIn;

    /// <summary>The top of a panel this tall when it is open by lerpIn, 0 to 1, in reference pixels.</summary>
    public static float SlideTop(float lerpIn, float height) =>
        UiScale.SideGap > 0f ? PanelMargin - (1f - lerpIn) * (PanelMargin + height) : PanelMargin;

    public static bool IsExploringMagic => ActivePanel == EPlayerPanel.Magic;
    public static bool IsExploringInventory => ActivePanel == EPlayerPanel.Inventory;

    /// <summary>Magic/inventory/stats panels are disabled on level 9 (ethereal void).</summary>
    public static bool ArePanelsAvailable =>
        LevelLoader.sLevelLoader != null && LevelLoader.sLevelLoader.loadedLevel != 9;

    public static bool IsEffectivelyExploringMagic =>
        ArePanelsAvailable && IsExploringMagic;

    public static bool IsEffectivelyExploringInventory =>
        ArePanelsAvailable && IsExploringInventory;

    public static void SetPanel(EPlayerPanel panel, bool fromUserToggle = true)
    {
        EPlayerPanel previous = ActivePanel;
        if (panel != EPlayerPanel.None && panel != ActivePanel)
        {
            PlayerPanelInput.ResetWalkDismissTimer();
        }

        ActivePanel = panel;
        TutorialManager.NotifyPanelChanged(previous, panel, fromUserToggle);
    }
}
