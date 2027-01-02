[System.Serializable]
public class TutorialSaveData
{
    public const int CurrentVersion = 1;

    public int version;
    public int completedMask;
    public double gameplayStartTime;
    public double firstPickupTime = -1.0;
    public bool hasOpenedInventory;
    public int runesStowedCount;
    public float movementAccumulatedDisplayTime;
}

public enum ETutorialStep
{
    Movement = 0,
    PortablePickup = 1,
    PortableDropInInventory = 2,
    Inventory = 3,
    WeaponCharge = 4,
    MagicPanelOpen = 5,
    MagicCast = 6,
    Interactable = 7,
    StatsPanel = 8,
    Fight = 9,
    Barter = 10,
    Water = 11,
    Sprint = 12,
    Map = 13,
    Light = 14,
    Food = 15,
    Sleep = 16,
    WalkQuietly = 17,
    Quicksave = 18,
    Track = 19,
    Repair = 20,
    Bag = 21,
    EquipWeapon = 22,
    WearArmour = 23,
    Talk = 24,
    RuneBag = 25,
    OwnedItem = 26,
    TurnOffHints = 27,
    Count = 28
}
