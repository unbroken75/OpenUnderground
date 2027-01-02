using UnityEngine;

/// <summary>
/// Contextual control tutorials shown as a top-center IMGUI overlay; progress persists per save slot.
/// </summary>
[DefaultExecutionOrder(-150)]
public class TutorialManager : MonoBehaviour
{
    private const float MovementFirstDisplaySeconds = 10f;
    private const float MovementReshowDisplaySeconds = 5f;
    private const float DefaultStepDisplaySeconds = 30f;
    private const float WeaponChargeDelaySeconds = 1f;
    // A hint that can wait, as the map's, comes no sooner than this after the one before it (the user, 2 January 2027):
    // the first bag alone brings five.
    private const float PauseSeconds = 30f;

    // Four hints have their place on level 1 (the user's choice, 2 January 2027): walking quietly in the corridor that
    // leads north to the bridge, with a goblin beyond it, Track before the door of the first giant rat, the owned items
    // in its room, and talking where Bragit is in view.
    private const int CorridorX = 37;
    private const int CorridorSouth = 13;
    private const int CorridorNorth = 21;
    private const int BridgeGoblinIndex = 225;
    private const int GoblinType = 77;
    private const int RatDoorX = 24;
    private const int RatDoorFrontY = 6;
    private const int RatDoorIndex = 1013;
    private const int RatIndex = 254;
    private const int GiantRatType = 67;
    // the cheese and the meat in its room, the first items with an owner
    private const int RatCheeseIndex = 945;
    private const int RatMeatIndex = 946;
    // how many tiles away from its place such a hint still holds: to the far end of the bridge's hall, and a few steps
    private const int CorridorReach = 9;
    private const int PlaceReach = 3;

    // Bragit, the first who will talk on the way from the entrance
    private const int BragitIndex = 240;
    private const int OutcastType = 90;
    private const int TalkReach = 5;
    // a fight shorter than this leaves its hint for the next one
    private const float FightReadSeconds = 5f;
    // the hint on how to turn the hints off comes after this many others (the user, 2 January 2027)
    private const int HintsBeforeTurnOff = 5;
    private const float TurnOffSeconds = 10f;

    [SerializeField] private float inventoryTutorialDelay = 20f;
    [SerializeField] private float statsTutorialDelay = 120f;
    public GUIStyle textStyle;

    private static TutorialManager sInstance;

    private ETutorialStep activeStep = ETutorialStep.Count;
    private float activeSessionDisplayTime;
    private float[] stepSessionDisplayTimes = new float[(int)ETutorialStep.Count];

    private float weaponEquipRealTime = -1f;
    private bool weaponEquippedPending;
    private bool attackPerformedThisSession;
    private bool interactableUsedThisSession;
    private bool pickupOccurredThisSession;
    private bool castAttemptedThisSession;
    private bool movementHintReshowPending;
    private bool foughtThisSession;
    private float lastHintTime;
    private bool movedForward;
    private bool movedBack;
    private bool movedLeft;
    private bool movedRight;
    private bool jumped;
    private float quietSeconds;
    private int begunMask;
    private Vector2Int anvilTile;
    private int anvilLevel;

    private static Texture2D backgroundTex;
    private GUIStyle narrowStyle;

    private void Awake()
    {
        sInstance = this;
    }

    /// <summary>
    /// Forgets what was seen and done in this run, as a new TutorialManager would. Called when a game
    /// is loaded over another: the attack, cast, use and pickup of the game left would otherwise
    /// dismiss the loaded game's hints the frame they first show.
    /// </summary>
    public static void ResetSession()
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.activeStep = ETutorialStep.Count;
        sInstance.activeSessionDisplayTime = 0f;
        System.Array.Clear(sInstance.stepSessionDisplayTimes, 0, sInstance.stepSessionDisplayTimes.Length);
        sInstance.weaponEquipRealTime = -1f;
        sInstance.weaponEquippedPending = false;
        sInstance.attackPerformedThisSession = false;
        sInstance.interactableUsedThisSession = false;
        sInstance.pickupOccurredThisSession = false;
        sInstance.castAttemptedThisSession = false;
        sInstance.movementHintReshowPending = false;
        sInstance.foughtThisSession = false;
        sInstance.lastHintTime = Time.time;
        sInstance.movedForward = false;
        sInstance.movedBack = false;
        sInstance.movedLeft = false;
        sInstance.movedRight = false;
        sInstance.jumped = false;
        sInstance.quietSeconds = 0f;
        sInstance.begunMask = 0;
    }

    private void OnDestroy()
    {
        if (sInstance == this)
        {
            sInstance = null;
        }
    }

    private TutorialSaveData SaveData
    {
        get
        {
            if (PlayerData.sData == null)
            {
                return null;
            }

            if (PlayerData.sData.tutorialData == null)
            {
                PlayerData.sData.tutorialData = new TutorialSaveData();
            }

            TutorialSaveData data = PlayerData.sData.tutorialData;
            if (data.version < TutorialSaveData.CurrentVersion && data.completedMask == 0)
            {
                data.version = TutorialSaveData.CurrentVersion;
            }

            return data;
        }
    }

    /// <summary>Pre-tutorial saves: skip all hints and persist as fully complete.</summary>
    public static void MarkAllStepsCompleteForLegacySave(TutorialSaveData data)
    {
        if (data == null)
        {
            return;
        }

        data.completedMask = (1 << (int)ETutorialStep.Count) - 1;
        data.version = TutorialSaveData.CurrentVersion;
    }

    public static void NotifyPickup()
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.HandlePickup();
    }

    public static void NotifyRunestoneStowed()
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.HandleRunestoneStowed();
    }

    public static void NotifyWeaponEquipped(WeaponBase weapon)
    {
        if (sInstance == null || weapon == null || weapon.type == EObjectType.Fist)
        {
            return;
        }

        sInstance.HandleWeaponEquipped();
        NotifyDone(ETutorialStep.EquipWeapon);
    }

    /// <summary>The player has done what a hint asks: it goes at once, and does not come if it had not yet.</summary>
    public static void NotifyDone(ETutorialStep step)
    {
        TutorialSaveData data = sInstance != null ? sInstance.SaveData : null;
        if (data != null)
        {
            sInstance.MarkDone(data, step);
        }
    }

    public static void NotifyArmourWorn(Armour armour)
    {
        if (IsPieceOfArmour(armour))
        {
            NotifyDone(ETutorialStep.WearArmour);
        }
    }

    public static void NotifyAttack()
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.attackPerformedThisSession = true;
        sInstance.TryDismissActiveStep(ETutorialStep.WeaponCharge);
    }

    public static void NotifyPanelChanged(EPlayerPanel previous, EPlayerPanel panel, bool fromUserToggle)
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.HandlePanelChanged(previous, panel, fromUserToggle);
    }

    public static void NotifyMouseInventoryItemPlaced()
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.HandleMouseInventoryItemPlaced();
    }

    public static void NotifyCastAttempt()
    {
        if (sInstance == null)
        {
            return;
        }

        sInstance.castAttemptedThisSession = true;
        sInstance.TryDismissActiveStep(ETutorialStep.MagicCast);
    }

    public static void NotifyStatsToggled(bool opening)
    {
        if (sInstance == null || !opening)
        {
            return;
        }

        sInstance.TryDismissActiveStep(ETutorialStep.StatsPanel);
    }

    public static void NotifyInteractableUsed(UUObject target)
    {
        if (sInstance == null || target == null)
        {
            return;
        }

        if (target is Door || target is SwitchBase || target is Decal)
        {
            sInstance.interactableUsedThisSession = true;
            sInstance.TryDismissActiveStep(ETutorialStep.Interactable);
        }
    }

    private void HandlePickup()
    {
        TutorialSaveData data = SaveData;
        if (data == null)
        {
            return;
        }

        pickupOccurredThisSession = true;
        if (data.firstPickupTime < 0.0 && PlayerData.sData != null)
        {
            data.firstPickupTime = PlayerData.sData.gameTime;
        }

        TryDismissActiveStep(ETutorialStep.PortablePickup);
    }

    private void HandleRunestoneStowed()
    {
        TutorialSaveData data = SaveData;
        if (data == null)
        {
            return;
        }

        data.runesStowedCount++;
    }

    private void HandleWeaponEquipped()
    {
        TutorialSaveData data = SaveData;
        if (data == null || IsStepComplete(data, ETutorialStep.WeaponCharge))
        {
            return;
        }

        weaponEquipRealTime = Time.time;
        weaponEquippedPending = true;
    }

    private void HandleMouseInventoryItemPlaced()
    {
        TutorialSaveData data = SaveData;
        if (data == null)
        {
            return;
        }

        if (GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard)
        {
            return;
        }

        if (!PlayerPanelState.IsEffectivelyExploringInventory)
        {
            return;
        }

        TryDismissActiveStep(ETutorialStep.PortableDropInInventory);
    }

    private void HandlePanelChanged(EPlayerPanel previous, EPlayerPanel panel, bool fromUserToggle)
    {
        TutorialSaveData data = SaveData;
        if (data == null)
        {
            return;
        }

        if (!fromUserToggle)
        {
            return;
        }

        if (panel == EPlayerPanel.Inventory)
        {
            data.hasOpenedInventory = true;
        }
        else if (previous == EPlayerPanel.Inventory && panel == EPlayerPanel.None)
        {
            // the hint tells how to open it and, once open, how to close it: done with both
            data.hasOpenedInventory = true;
            MarkDone(data, ETutorialStep.Inventory);
        }
        else if (panel == EPlayerPanel.Magic)
        {
            MarkDone(data, ETutorialStep.MagicPanelOpen);
        }
    }

    private void Update()
    {
        TutorialSaveData data = SaveData;
        if (data == null || PlayerObject.Player == null)
        {
            return;
        }

        if (LevelLoader.sLevelLoader == null || LevelLoader.sLevelLoader.loadedLevel == 0)
        {
            return;
        }

        if (data.gameplayStartTime <= 0.0)
        {
            data.gameplayStartTime = PlayerData.sData.gameTime;
        }

        WatchPlayer(data);

        if (!PlayerInput.TutorialHints)
        {
            // found already
            SetStepComplete(data, ETutorialStep.TurnOffHints);
            if (activeStep != ETutorialStep.Count)
            {
                EndShowingStep(data, activeStep);
                activeStep = ETutorialStep.Count;
                activeSessionDisplayTime = 0f;
            }

            return;
        }

        TryAutoCompleteTimedSteps(data);

        ETutorialStep desiredStep = EvaluateDesiredStep(data);

        if (desiredStep != ETutorialStep.Count)
        {
            if (activeStep != desiredStep)
            {
                BeginShowingStep(data, desiredStep);
            }
        }
        else if (activeStep != ETutorialStep.Count && !StepStillWantsShow(data, activeStep))
        {
            EndShowingStep(data, activeStep);
            activeStep = ETutorialStep.Count;
            activeSessionDisplayTime = 0f;
        }

        if (activeStep == ETutorialStep.Count || PlayerObject.HudHidden || IsSuppressed(activeStep))
        {
            return;
        }

        lastHintTime = Time.time;
        // the clock stands still in a conversation
        activeSessionDisplayTime += activeStep == ETutorialStep.Barter ? Time.unscaledDeltaTime : Time.deltaTime;
        stepSessionDisplayTimes[(int)activeStep] = activeSessionDisplayTime;

        if (ShouldDismissStep(data, activeStep))
        {
            CompleteStep(data, activeStep);
            activeStep = ETutorialStep.Count;
            activeSessionDisplayTime = 0f;
        }
    }

    /// <summary>What the new hints need to know of the player, and the hints of things already done.</summary>
    private void WatchPlayer(TutorialSaveData data)
    {
        if (Music.IsInCombat())
        {
            foughtThisSession = true;
        }
        else if (activeStep == ETutorialStep.Fight && activeSessionDisplayTime >= FightReadSeconds)
        {
            MarkDone(data, ETutorialStep.Fight);
        }

        if (!IsStepComplete(data, ETutorialStep.Movement) && IsMovementTutorialContext())
        {
            WatchMovement(data);
        }

        if ((PlayerObject.Player.controlsDisabled & EControlMask.Resting) != 0)
        {
            MarkDone(data, ETutorialStep.Sleep);
        }

        if (MapScreen.IsMapScreenVisible())
        {
            MarkDone(data, ETutorialStep.Map);
        }

        if (Conversations.runningConversation != null)
        {
            MarkDone(data, ETutorialStep.Talk);
        }

        if (PlayerObject.Player.isInWater)
        {
            MarkDone(data, ETutorialStep.Water);
        }

        if (RepairDialog.IsActive())
        {
            MarkDone(data, ETutorialStep.Repair);
        }

        if (!IsStepComplete(data, ETutorialStep.RuneBag) && HasStowedRunes())
        {
            MarkDone(data, ETutorialStep.RuneBag);
        }

        if (!IsStepComplete(data, ETutorialStep.Light) && WearsLitLight())
        {
            MarkDone(data, ETutorialStep.Light);
        }
    }

    /// <summary>The movement hint is over once the player has walked all four ways and jumped.</summary>
    private void WatchMovement(TutorialSaveData data)
    {
        const float pushed = 0.5f;
        bool mouseUi = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard;
        Vector2 move = PlayerInput.ReadMoveVector();
        movedForward |= move.y > pushed;
        movedBack |= move.y < -pushed;
        movedLeft |= move.x < -pushed;
        movedRight |= move.x > pushed;
        jumped |= mouseUi ? GameActions.KeysWorld.Jump.WasPressedThisFrame() : GameActions.PadWorld.Jump.WasPressedThisFrame();
        if (movedForward && movedBack && movedLeft && movedRight && jumped)
        {
            MarkDone(data, ETutorialStep.Movement);
        }
    }

    /// <summary>
    /// Whether the player walks quietly: the key held, or the pad's stick pushed partway for a second, since it passes
    /// there on its way at every push.
    /// </summary>
    private bool IsWalkingQuietly()
    {
        const float partway = 0.6f;
        const float seconds = 1f;
        if (!PlayerObject.Player.IsMoving)
        {
            quietSeconds = 0f;
            return false;
        }

        if (GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard)
        {
            return GameActions.KeysWorld.WalkQuietly.IsPressed();
        }

        quietSeconds = GameActions.PadWorld.Move.ReadValue<Vector2>().magnitude < partway ? quietSeconds + Time.deltaTime : 0f;
        return quietSeconds >= seconds;
    }

    private void MarkDone(TutorialSaveData data, ETutorialStep step)
    {
        TryDismissActiveStep(step);
        SetStepComplete(data, step);
    }

    private void BeginShowingStep(TutorialSaveData data, ETutorialStep step)
    {
        if (activeStep != ETutorialStep.Count)
        {
            EndShowingStep(data, activeStep);
        }

        activeStep = step;
        begunMask |= 1 << (int)step;
        // the last of all gives way often: its seconds go on from where they were (the user, 2 January 2027)
        activeSessionDisplayTime = step == ETutorialStep.TurnOffHints ? stepSessionDisplayTimes[(int)step] : 0f;
        stepSessionDisplayTimes[(int)step] = activeSessionDisplayTime;

        if (step == ETutorialStep.Movement)
        {
            data.movementAccumulatedDisplayTime = 0f;
        }
    }

    private void EndShowingStep(TutorialSaveData data, ETutorialStep step)
    {
        if (step != ETutorialStep.TurnOffHints)
        {
            stepSessionDisplayTimes[(int)step] = 0f;
        }

        if (step == ETutorialStep.Movement)
        {
            data.movementAccumulatedDisplayTime = 0f;
            if (!IsStepComplete(data, ETutorialStep.Movement))
            {
                movementHintReshowPending = true;
            }
        }
    }

    private ETutorialStep EvaluateDesiredStep(TutorialSaveData data)
    {
        ETutorialStep best = ETutorialStep.Count;

        for (int i = 0; i < (int)ETutorialStep.Count; i++)
        {
            ETutorialStep step = (ETutorialStep)i;
            if (!StepStillWantsShow(data, step) || MustWait(step))
            {
                continue;
            }

            if (best == ETutorialStep.Count || GetStepShowPriority(step) > GetStepShowPriority(best))
            {
                best = step;
            }
        }

        return best;
    }

    /// <summary>
    /// Whether a hint that is not about what the player is doing at this moment has to wait: for the pause after the
    /// one before it, and for the end of a fight.
    /// </summary>
    private bool MustWait(ETutorialStep step)
    {
        if (step == activeStep)
        {
            return false;
        }

        switch (step)
        {
        case ETutorialStep.Inventory:
            // how to close the inventory is told while it is open
            return !PlayerPanelState.IsEffectivelyExploringInventory && PauseOrFight();
        case ETutorialStep.Bag:
        case ETutorialStep.EquipWeapon:
        case ETutorialStep.WearArmour:
        case ETutorialStep.RuneBag:
        case ETutorialStep.Light:
        case ETutorialStep.Food:
        case ETutorialStep.Sleep:
        case ETutorialStep.TurnOffHints:
            // these come with what the player has just found or left undone in the inventory, or has just felt: no pause
            return Music.IsInCombat();
        case ETutorialStep.StatsPanel:
        case ETutorialStep.Sprint:
        case ETutorialStep.Map:
            // one that gave way to another comes back without the pause
            return HasBegun(step) ? Music.IsInCombat() : PauseOrFight();
        default:
            return false;
        }
    }

    private bool PauseOrFight()
    {
        return Time.time - lastHintTime < PauseSeconds || Music.IsInCombat();
    }

    /// <summary>
    /// The hint of the greater number is shown. One that waits for an action stays until it is done, so what belongs to
    /// this moment or this place comes before what can be done at any time, which takes its turn again after it.
    /// </summary>
    private static int GetStepShowPriority(ETutorialStep step)
    {
        switch (step)
        {
        case ETutorialStep.TurnOffHints:
            return -1;
        case ETutorialStep.StatsPanel:
            return 0;
        case ETutorialStep.Sprint:
            return 5;
        case ETutorialStep.Movement:
            return 10;
        case ETutorialStep.Map:
            return 19;
        case ETutorialStep.Inventory:
            return 28;
        case ETutorialStep.WearArmour:
            return 29;
        case ETutorialStep.EquipWeapon:
            return 31;
        case ETutorialStep.Bag:
            return 32;
        case ETutorialStep.Light:
            // before the map's and the weapon's (the user, 2 January 2027)
            return 33;
        case ETutorialStep.MagicPanelOpen:
            return 35;
        case ETutorialStep.WeaponCharge:
            return 37;
        case ETutorialStep.Sleep:
            return 38;
        case ETutorialStep.Food:
            return 39;
        case ETutorialStep.PortablePickup:
            return 41;
        case ETutorialStep.Interactable:
            return 42;
        case ETutorialStep.Water:
            return 43;
        case ETutorialStep.Quicksave:
            return 44;
        case ETutorialStep.Talk:
            return 45;
        case ETutorialStep.Repair:
            return 46;
        case ETutorialStep.Track:
            return 47;
        case ETutorialStep.WalkQuietly:
        case ETutorialStep.OwnedItem:
            return 48;
        case ETutorialStep.Fight:
            return 49;
        case ETutorialStep.PortableDropInInventory:
            return 50;
        case ETutorialStep.MagicCast:
            return 55;
        case ETutorialStep.RuneBag:
            // over the spell's too: a right click one place off opens the magic panel with runes still loose
            return 56;
        case ETutorialStep.Barter:
            return 60;
        default:
            return 0;
        }
    }

    private bool StepStillWantsShow(TutorialSaveData data, ETutorialStep step)
    {
        if (IsStepComplete(data, step))
        {
            return false;
        }

        switch (step)
        {
        case ETutorialStep.Movement:
            return WantsMovementTutorial(data);
        case ETutorialStep.PortablePickup:
            return IsPortableHovered();
        case ETutorialStep.PortableDropInInventory:
            return WantsPortableDropInInventoryTutorial(data);
        case ETutorialStep.Inventory:
            return WantsInventoryTutorial(data);
        case ETutorialStep.WeaponCharge:
            return WantsWeaponChargeTutorial(data);
        case ETutorialStep.MagicPanelOpen:
            return WantsMagicPanelOpenTutorial(data);
        case ETutorialStep.MagicCast:
            return WantsMagicCastTutorial(data);
        case ETutorialStep.Interactable:
            return IsInteractableHovered();
        case ETutorialStep.StatsPanel:
            return WantsStatsTutorial(data);
        case ETutorialStep.Barter:
            return IsBartering();
        case ETutorialStep.WalkQuietly:
            return HasKey(step) && IsCreatureAlive(BridgeGoblinIndex, GoblinType)
                && (IsInCorridorToBridge() || (HasBegun(step) && IsNear(new Vector2Int(CorridorX, CorridorNorth), CorridorReach)));
        case ETutorialStep.Track:
            return HasKey(step) && IsCreatureAlive(RatIndex, GiantRatType)
                && (IsBeforeRatDoor() || (HasBegun(step) && IsNear(new Vector2Int(RatDoorX, RatDoorFrontY), PlaceReach)));
        case ETutorialStep.Talk:
            return IsCreatureAlive(BragitIndex, OutcastType) && SeesBragit(HasBegun(step));
        case ETutorialStep.Repair:
            if (Interaction.sInt?.centeredObject is Anvil)
            {
                anvilTile = PlayerTile();
                anvilLevel = LevelLoader.sLevelLoader.loadedLevel;
                return true;
            }

            // the player looks away, to the inventory, to take the item
            return HasBegun(step) && anvilLevel == LevelLoader.sLevelLoader.loadedLevel && IsNear(anvilTile, PlaceReach);
        default:
            return HasKey(step) && IsMomentFor(data, step);
        }
    }

    private bool IsMomentFor(TutorialSaveData data, ETutorialStep step)
    {
        switch (step)
        {
        case ETutorialStep.TurnOffHints:
            return CountBegun() >= HintsBeforeTurnOff;
        case ETutorialStep.Fight:
            return Music.IsInCombat();
        case ETutorialStep.Quicksave:
            return foughtThisSession && !Music.IsInCombat();
        case ETutorialStep.OwnedItem:
            return activeStep == step || IsInRatRoomWithItsFood();
        case ETutorialStep.Water:
            return activeStep == step || IsBesideWaterOrLava();
        case ETutorialStep.Sprint:
            return PlayerInput.Sprint && IsStepComplete(data, ETutorialStep.Movement);
        case ETutorialStep.Map:
            return !HasBagToOpen(data) && Inventory.sInv != null && Inventory.Contains(EObjectType.Map);
        case ETutorialStep.Bag:
            return Inventory.sInv != null && CarriesFullBag();
        case ETutorialStep.EquipWeapon:
            // a weapon in a bag not opened yet is for the player to find
            return !HasBagToOpen(data) && CarriesWeaponNotInHand();
        case ETutorialStep.RuneBag:
            return Inventory.sInv != null && (HasBegun(step) ? Carries(IsRuneToStow) : SeesRuneToStow());
        case ETutorialStep.WearArmour:
            return !HasBagToOpen(data) && Inventory.sInv != null && Carries(IsPieceOfArmour);
        case ETutorialStep.Light:
            return !HasBagToOpen(data) && Inventory.sInv != null
                && (Inventory.Contains(EObjectType.Torch) || Inventory.Contains(EObjectType.Candle));
        case ETutorialStep.Food:
            return Needs.HungerLevel <= Needs.Hungry && !HasBagToOpen(data) && Inventory.sInv != null && Carries(IsSolidFood);
        case ETutorialStep.Sleep:
            return Needs.FatigueLevel <= Needs.Drowsy;
        default:
            return false;
        }
    }

    /// <summary>The key or button a hint is about, on the device in use; null for the hints about none.</summary>
    private static UnityEngine.InputSystem.InputAction HintAction(ETutorialStep step)
    {
        bool mouseUi = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard;
        GameActions.KeysWorldActions keys = GameActions.KeysWorld;
        GameActions.PadWorldActions pad = GameActions.PadWorld;
        switch (step)
        {
        case ETutorialStep.Bag:
        case ETutorialStep.EquipWeapon:
            // the Classic keys open the inventory with the character panel's
            return !mouseUi ? pad.Inventory : GameBindings.IsBound(keys.Inventory) ? keys.Inventory : keys.CharacterPanel;
        case ETutorialStep.Sprint:
            return mouseUi ? keys.Sprint : pad.Sprint;
        case ETutorialStep.Map:
            return mouseUi ? keys.Map : pad.Map;
        case ETutorialStep.Sleep:
            return mouseUi ? keys.Sleep : pad.Sleep;
        case ETutorialStep.WalkQuietly:
            return mouseUi ? keys.WalkQuietly : pad.Move;
        case ETutorialStep.Quicksave:
            return mouseUi ? keys.Quicksave : pad.Quicksave;
        case ETutorialStep.Track:
            return mouseUi ? keys.Track : pad.Track;
        default:
            return null;
        }
    }

    /// <summary>False for a hint about a key the player has taken away: there is nothing to tell.</summary>
    private static bool HasKey(ETutorialStep step)
    {
        UnityEngine.InputSystem.InputAction action = HintAction(step);
        return action == null || GameBindings.IsBound(action);
    }

    private static bool IsBartering()
    {
        if (Conversations.runningConversation == null || Inventory.sInv == null)
        {
            return false;
        }

        foreach (int i in Inventory.npcTradeIndices)
        {
            if (Inventory.sInv.tradeSlots[i] != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a bag with something in it is in the pack or worn; the rune bag opens the magic panel instead.</summary>
    private static bool CarriesFullBag()
    {
        static bool IsFullBag(UUObject item) => item is Container && item.type != EObjectType.RuneBag && item.contents is { Count: > 0 };

        return Inventory.sInv != null
            && (Inventory.sInv.inventory.Exists(IsFullBag) || System.Array.Exists(Inventory.sInv.invSlotContents, IsFullBag));
    }

    /// <summary>Whether the weapon hand is without a weapon and the pack, bags included, has one.</summary>
    private static bool CarriesWeaponNotInHand()
    {
        if (Inventory.sInv == null || PlayerData.sData == null)
        {
            return false;
        }

        EInvSlot hand = PlayerData.sData.leftHanded ? EInvSlot.LeftHand : EInvSlot.RightHand;
        return Inventory.sInv.invSlotContents[(int)hand] is not WeaponBase && Carries(item => item is WeaponBase);
    }

    /// <summary>Whether the pack has such an object, or a bag in it or worn.</summary>
    private static bool Carries(System.Predicate<UUObject> such)
    {
        return Holds(Inventory.sInv.inventory, such)
            || System.Array.Exists(Inventory.sInv.invSlotContents, worn => worn != null && Holds(worn.contents, such));
    }

    /// <summary>Whether the list, or a bag in it, has such an object.</summary>
    private static bool Holds(System.Collections.Generic.List<UUObject> items, System.Predicate<UUObject> such)
    {
        return items != null && items.Exists(item => item != null && (such(item) || Holds(item.contents, such)));
    }

    /// <summary>A runestone that the rune bag carried has not got; one it has stays out.</summary>
    private static bool IsRuneToStow(UUObject item)
    {
        if (item is not RuneStone)
        {
            return false;
        }

        return Inventory.Contains(EObjectType.RuneBag) && !HasInRuneBag(item.type);
    }

    private static bool HasInRuneBag(EObjectType rune)
    {
        return Inventory.sInv != null
            && (Inventory.sInv.FindObjectInInventory(EObjectType.RuneBag)?.contents?.Exists(item => item != null && item.type == rune) ?? false);
    }

    /// <summary>
    /// Whether the runes that matter are in the rune bag: In and Lor, if the player has them, since they make the first
    /// spell and the others can wait (the user, 2 January 2027); without them, any. Not while one is on its way there.
    /// </summary>
    private static bool HasStowedRunes()
    {
        Inventory inventory = Inventory.sInv;
        return inventory != null
            && inventory.mouseCursorCarriedPortable is not RuneStone && inventory.usingItem is not RuneStone
            && (inventory.FindObjectInInventory(EObjectType.RuneBag)?.contents?.Exists(item => item is RuneStone) ?? false)
            && !Carries(item => item.type is EObjectType.RunestoneIn or EObjectType.RunestoneLor && IsRuneToStow(item));
    }

    /// <summary>Whether such a runestone lies loose in the pack or in the bag open now: one in a shut bag is not seen yet.</summary>
    private static bool SeesRuneToStow()
    {
        System.Predicate<UUObject> toStow = item => item != null && IsRuneToStow(item);
        return Inventory.sInv.inventory.Exists(toStow)
            || (PlayerPanelState.IsEffectivelyExploringInventory
                && (Inventory.sInv.GetCurrentContainerInternal()?.contents?.Exists(toStow) ?? false));
    }

    /// <summary>Rings and crowns are worn too, and protect nothing.</summary>
    private static bool IsPieceOfArmour(UUObject item)
    {
        return item is Armour && DataLoader.sDataLoader.objectsData.armourStats[(int)item.type & 31].protection > 0;
    }

    /// <summary>Food, and not a drink, which leaves the player as hungry.</summary>
    private static bool IsSolidFood(UUObject item)
    {
        return item is Food && item.type is not (EObjectType.BottleOfWater or EObjectType.FlaskOfPort or EObjectType.BottleOfAle
            or EObjectType.BottleOfWine);
    }

    /// <summary>Whether Bragit is near and no enemy, and in view if the hint has still to come.</summary>
    private static bool SeesBragit(bool already)
    {
        if (LevelLoader.GetObj(BragitIndex) is not Critter bragit || bragit.attitude == Critter.EAttitude.Hostile)
        {
            return false;
        }

        Transform eye = PlayerObject.Player.mainCamera.transform;
        Vector3 to = bragit.transform.position + Vector3.up - eye.position;
        return to.magnitude <= TalkReach * Tile.xzScale
            && (already || (Vector3.Angle(eye.forward, to) < 40f && SecretDoorSearch.HasLineOfSight(bragit.transform.position + Vector3.up)));
    }

    /// <summary>What lies in a bag not opened yet is for the player to find.</summary>
    private static bool HasBagToOpen(TutorialSaveData data)
    {
        return !IsStepComplete(data, ETutorialStep.Bag) && CarriesFullBag();
    }

    /// <summary>How many different hints were shown since the game was started or loaded.</summary>
    private int CountBegun()
    {
        int count = 0;
        for (int i = 0; i < (int)ETutorialStep.Count; i++)
        {
            count += (begunMask >> i) & 1;
        }

        return count;
    }

    private bool HasBegun(ETutorialStep step)
    {
        return (begunMask & (1 << (int)step)) != 0;
    }

    private static bool IsNear(Vector2Int place, int tiles)
    {
        Vector2Int from = PlayerTile() - place;
        return Mathf.Max(Mathf.Abs(from.x), Mathf.Abs(from.y)) <= tiles;
    }

    private static bool WearsLitLight()
    {
        if (Inventory.sInv == null)
        {
            return false;
        }

        foreach (EInvSlot slot in LightSource.WornSlots)
        {
            if (Inventory.sInv.invSlotContents[(int)slot] is LightSource worn && worn.IsLit())
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2Int PlayerTile()
    {
        Vector3 position = PlayerObject.Player.transform.position;
        return new Vector2Int((int)(position.x / Tile.xzScale), (int)(position.z / Tile.xzScale));
    }

    private static bool IsBesideWaterOrLava()
    {
        Vector2Int at = PlayerTile();
        // not the corners: water there may be behind a wall
        return IsWaterOrLava(at.x, at.y) || IsWaterOrLava(at.x - 1, at.y) || IsWaterOrLava(at.x + 1, at.y)
            || IsWaterOrLava(at.x, at.y - 1) || IsWaterOrLava(at.x, at.y + 1);
    }

    private static bool IsWaterOrLava(int x, int y)
    {
        Tile tile = LevelLoader.GetTile(x, y);
        return tile != null && tile.type != 0 && tile.GetFloorTerrain() is ETerrainType.Water or ETerrainType.Lava;
    }

    private static bool IsInCorridorToBridge()
    {
        Vector2Int at = PlayerTile();
        return at.x == CorridorX && at.y >= CorridorSouth && at.y <= CorridorNorth;
    }

    private static bool IsBeforeRatDoor()
    {
        Vector2Int at = PlayerTile();
        return Mathf.Abs(at.x - RatDoorX) <= 1 && at.y is RatDoorFrontY or RatDoorFrontY - 1
            && IsCreatureAlive(RatIndex, GiantRatType)
            && LevelLoader.GetObj(RatDoorIndex) is Door { isOpen: false };
    }

    private static bool IsInRatRoomWithItsFood()
    {
        Vector2Int at = PlayerTile();
        return LevelLoader.sLevelLoader.loadedLevel == 1
            && at.x >= 22 && at.x <= 25 && at.y >= 8 && at.y <= 10
            && (LevelLoader.GetObj(RatCheeseIndex) != null || LevelLoader.GetObj(RatMeatIndex) != null);
    }

    /// <summary>Whether this creature of level 1 lives, and the player is on that level.</summary>
    private static bool IsCreatureAlive(int index, int typeNum)
    {
        return LevelLoader.sLevelLoader.loadedLevel == 1
            && LevelLoader.GetObj(index) is Critter creature && creature != null && creature.typeNum == typeNum
            && creature.state is not (Critter.EState.Die or Critter.EState.Dead or Critter.EState.Cleanup);
    }

    private bool WantsMovementTutorial(TutorialSaveData data)
    {
        if (PlayerData.sData == null)
        {
            return false;
        }

        if (!IsMovementTutorialContext())
        {
            return false;
        }

        return GetTotalDisplayTime(data, ETutorialStep.Movement) < GetMovementDisplaySeconds();
    }

    private float GetMovementDisplaySeconds()
    {
        return movementHintReshowPending ? MovementReshowDisplaySeconds : MovementFirstDisplaySeconds;
    }

    private static bool IsMovementTutorialContext()
    {
        if (IsAnyPlayerPanelOpen())
        {
            return false;
        }

        if (GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard)
        {
            return true;
        }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            return true;
        }

        if (Inventory.sInv != null && Inventory.sInv.mouseCursorCarriedPortable != null)
        {
            return false;
        }

        if (SoftwareCursorOverlay.DefaultTextureOverride != null)
        {
            return false;
        }

        if (Magic.sMagic != null && Magic.sMagic.HasMousePrimedSpellAwaitingAim)
        {
            return false;
        }

        PlayerObject player = PlayerObject.Player;
        if (player != null && (player.controlsDisabled & GameplayCursorPolicy.CursorFreeUiMask) != 0)
        {
            return false;
        }

        return true;
    }

    private static bool IsAnyPlayerPanelOpen()
    {
        if (PlayerPanelState.IsEffectivelyExploringInventory)
        {
            return true;
        }

        if (PlayerPanelState.IsEffectivelyExploringMagic)
        {
            return true;
        }

        if (StatsPanel.sStatsPanel != null && StatsPanel.sStatsPanel.ShouldDismissWithEscape())
        {
            return true;
        }

        if (MapScreen.IsMapScreenVisible())
        {
            return true;
        }

        if (Conversations.runningConversation != null)
        {
            return true;
        }

        return false;
    }

    private bool WantsPortableDropInInventoryTutorial(TutorialSaveData data)
    {
        if (GameInput.LastActiveDevice != GameInputDevice.MouseKeyboard)
        {
            return false;
        }

        if (!IsStepComplete(data, ETutorialStep.PortablePickup))
        {
            return false;
        }

        if (!PlayerPanelState.IsEffectivelyExploringInventory)
        {
            return false;
        }

        return Inventory.sInv != null && Inventory.sInv.mouseCursorCarriedPortable != null;
    }

    private bool WantsInventoryTutorial(TutorialSaveData data)
    {
        if (!IsStepComplete(data, ETutorialStep.PortablePickup))
        {
            return false;
        }

        if (!pickupOccurredThisSession && data.firstPickupTime < 0.0)
        {
            return false;
        }

        if (PlayerPanelState.IsEffectivelyExploringInventory)
        {
            return true;
        }

        if (data.hasOpenedInventory || PlayerData.sData == null || data.firstPickupTime < 0.0)
        {
            return false;
        }

        return PlayerData.sData.gameTime >= data.firstPickupTime + inventoryTutorialDelay;
    }

    private bool WantsWeaponChargeTutorial(TutorialSaveData data)
    {
        if (!weaponEquippedPending)
        {
            return false;
        }

        return Time.time >= weaponEquipRealTime + WeaponChargeDelaySeconds;
    }

    private bool WantsMagicPanelOpenTutorial(TutorialSaveData data)
    {
        if (data.runesStowedCount < 2 && !(HasInRuneBag(EObjectType.RunestoneIn) && HasInRuneBag(EObjectType.RunestoneLor)))
        {
            return false;
        }

        if (PlayerPanelState.IsEffectivelyExploringMagic)
        {
            return false;
        }

        return true;
    }

    private bool WantsMagicCastTutorial(TutorialSaveData data)
    {
        return PlayerPanelState.IsEffectivelyExploringMagic;
    }

    private bool WantsStatsTutorial(TutorialSaveData data)
    {
        if (PlayerData.sData == null)
        {
            return false;
        }

        return PlayerData.sData.playTime >= statsTutorialDelay;
    }

    private bool ShouldDismissStep(TutorialSaveData data, ETutorialStep step)
    {
        float totalDisplay = GetTotalDisplayTime(data, step);

        // a hint that asks for something stays until it is done (the user, 2 January 2027), the movement's apart
        switch (step)
        {
        case ETutorialStep.Movement:
            return totalDisplay >= GetMovementDisplaySeconds();
        case ETutorialStep.Water:
        case ETutorialStep.OwnedItem:
            return totalDisplay >= DefaultStepDisplaySeconds;
        case ETutorialStep.TurnOffHints:
            return totalDisplay >= TurnOffSeconds;
        case ETutorialStep.PortablePickup:
            return pickupOccurredThisSession;
        case ETutorialStep.WeaponCharge:
            return attackPerformedThisSession;
        case ETutorialStep.MagicCast:
            return castAttemptedThisSession;
        case ETutorialStep.Interactable:
            return interactableUsedThisSession;
        case ETutorialStep.StatsPanel:
            return IsStatsPanelPinnedOpen();
        case ETutorialStep.Sprint:
            return HintAction(step).IsPressed() && PlayerObject.Player.IsMoving && !IsAnyPlayerPanelOpen();
        case ETutorialStep.WalkQuietly:
            return IsWalkingQuietly();
        case ETutorialStep.Track:
            return HintAction(step).WasPressedThisFrame();
        default:
            // the others are told by NotifyDone() and WatchPlayer()
            return false;
        }
    }

    private float GetTotalDisplayTime(TutorialSaveData data, ETutorialStep step)
    {
        if (activeStep == step)
        {
            return activeSessionDisplayTime;
        }

        return stepSessionDisplayTimes[(int)step];
    }

    private void TryDismissActiveStep(ETutorialStep step)
    {
        TutorialSaveData data = SaveData;
        if (data == null || activeStep != step)
        {
            if (data != null && (step == ETutorialStep.PortablePickup || step == ETutorialStep.PortableDropInInventory))
            {
                SetStepComplete(data, step);
            }

            return;
        }

        CompleteStep(data, step);
        activeStep = ETutorialStep.Count;
        activeSessionDisplayTime = 0f;
    }

    private void CompleteStep(TutorialSaveData data, ETutorialStep step)
    {
        SetStepComplete(data, step);
        EndShowingStep(data, step);

        if (step == ETutorialStep.WeaponCharge)
        {
            weaponEquippedPending = false;
        }
    }

    private void TryAutoCompleteTimedSteps(TutorialSaveData data)
    {
        if (!IsStepComplete(data, ETutorialStep.Movement)
            && activeStep == ETutorialStep.Movement
            && GetTotalDisplayTime(data, ETutorialStep.Movement) >= GetMovementDisplaySeconds())
        {
            CompleteStep(data, ETutorialStep.Movement);
            activeStep = ETutorialStep.Count;
            activeSessionDisplayTime = 0f;
        }
    }

    private static bool IsStepComplete(TutorialSaveData data, ETutorialStep step)
    {
        return (data.completedMask & (1 << (int)step)) != 0;
    }

    private static void SetStepComplete(TutorialSaveData data, ETutorialStep step)
    {
        data.completedMask |= 1 << (int)step;
    }

    private static bool IsPortableHovered()
    {
        UUObject centered = Interaction.sInt?.centeredObject;
        return centered != null && centered.isPortable;
    }

    private static bool IsInteractableHovered()
    {
        UUObject centered = Interaction.sInt?.centeredObject;
        if (centered == null)
        {
            return false;
        }

        return centered is Door || centered is SwitchBase || centered is Decal;
    }

    private static bool IsStatsPanelPinnedOpen()
    {
        return StatsPanel.sStatsPanel != null && StatsPanel.sStatsPanel.IsPinnedOpen();
    }

    private static bool IsSuppressed(ETutorialStep step)
    {
        // the one hint that belongs in a conversation
        bool talking = step == ETutorialStep.Barter;

        if (PlayerData.sData == null || PlayerData.sData.dead)
        {
            return true;
        }

        if (!PlayerPanelState.ArePanelsAvailable && LevelLoader.sLevelLoader != null
            && LevelLoader.sLevelLoader.loadedLevel == 9)
        {
            return true;
        }

        if (Conversations.runningConversation != null && !talking)
        {
            return true;
        }

        if (MapScreen.IsMapScreenVisible())
        {
            return true;
        }

        if (HowMany.IsActive())
        {
            return true;
        }

        if (RepairDialog.IsActive())
        {
            return true;
        }

        PlayerObject player = PlayerObject.Player;
        if (player == null)
        {
            return true;
        }

        EControlMask blocking = EControlMask.Cutscene | EControlMask.SaveLoad;
        if (!talking)
        {
            blocking |= EControlMask.Conversation;
        }

        if ((player.controlsDisabled & blocking) != 0)
        {
            return true;
        }

        return false;
    }

    private void OnGUI()
    {
        if (activeStep == ETutorialStep.Count || !PlayerInput.TutorialHints || IsSuppressed(activeStep))
        {
            return;
        }

        string text = BuildStepText(activeStep);
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        GUI.depth = (int)EGUIDepth.Tutorial;

        if (PlayerObject.HudHidden)
        {
            return;
        }

        // laid out in reference pixels (UiScale) and measured with the style at its reference size
        const float maxTextWidthFraction = 0.55f;
        float textWidth = (UiScale.Width - 2f * UiScale.SideGap) * maxTextWidthFraction;
        const float padX = 16f;
        GUIStyle style = textStyle;
        if (activeStep == ETutorialStep.Barter)
        {
            // the conversation has the top and the middle of the screen: the column left of it, in smaller letters
            // where that is narrow
            const float gap = 8f;
            const float narrow = 400f;
            textWidth = Mathf.Min(textWidth, Conversations.PanelLeft - (gap + padX) * 2f);
            if (textWidth < narrow)
            {
                style = narrowStyle ??= new GUIStyle(textStyle) { fontSize = 20 };
            }
        }

        GUIContent content = new GUIContent(text);
        float textHeight = style.CalcHeight(content, textWidth);

        const float padY = 10f;
        float boxW = textWidth + padX * 2f;
        float boxH = textHeight + padY * 2f;
        float boxX = (UiScale.Width - boxW) * 0.5f;
        float boxY = UiScale.Height * 0.1f;
        if (activeStep == ETutorialStep.Barter)
        {
            boxX = Mathf.Max(0f, (Conversations.PanelLeft - boxW) * 0.5f);
        }

        if (backgroundTex == null)
        {
            backgroundTex = new Texture2D(1, 1);
            backgroundTex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
            backgroundTex.Apply();
        }

        UiScale.DrawTexture(UiScale.R(boxX, boxY, boxW, boxH), backgroundTex);
        Utils.DropShadowText(text, boxX + padX, boxY + padY, textWidth, textHeight, style);
    }

    private string BuildStepText(ETutorialStep step)
    {
        bool mouseUi = GameInput.LastActiveDevice == GameInputDevice.MouseKeyboard;
        GameActions.KeysWorldActions keys = GameActions.KeysWorld;
        GameActions.PadWorldActions pad = GameActions.PadWorld;
        // the keys and buttons the player has bound now (mod 320), never the defaults written in
        string K(UnityEngine.InputSystem.InputAction a) => GameBindings.KeyText(a);
        string P(UnityEngine.InputSystem.InputAction a) => GameBindings.PadText(a);
        // a key the player took away, or the Classic keys leave without one (mod 1080): another way, or none
        bool B(UnityEngine.InputSystem.InputAction a) => GameBindings.IsBound(a);
        const string NoKey = "the game menu's CONTROLS tab";

        switch (step)
        {
        case ETutorialStep.Movement:
            if (mouseUi)
            {
                return $"Use {WalkKeys()} or the arrow keys to move. Press {K(keys.Jump)} to jump.";
            }

            return $"Use {P(pad.Move)} to move. Press {P(pad.Jump)} to jump.";
        case ETutorialStep.PortablePickup:
            if (mouseUi)
            {
                return "Click the left mouse button to examine things. "
                       + $"Move ({WalkKeys()}) close enough that an item name turns yellow, then hold or drag the left mouse button to pick it up, "
                       + $"or press {K(keys.Use)} to put it straight into your pack.";
            }

            return $"Press {P(pad.LookAt)} to examine things. "
                   + $"Move close enough that an item name turns yellow, then press {P(pad.Use)} to pick it up. Open the inventory with {P(pad.Inventory)}.";
        case ETutorialStep.PortableDropInInventory:
            return "Click an inventory slot to drop the item from your cursor into your inventory.";
        case ETutorialStep.Inventory:
            if (mouseUi)
            {
                if (!B(keys.Inventory))
                {
                    if (PlayerPanelState.IsEffectivelyExploringInventory)
                    {
                        return "Press Esc to close your inventory.";
                    }

                    return B(keys.CharacterPanel)
                        ? $"Press {K(keys.CharacterPanel)} to open your inventory; press it again for your stats, and again to close them."
                        : $"Give the inventory a key on {NoKey}.";
                }

                if (PlayerPanelState.IsEffectivelyExploringInventory)
                {
                    return $"Press {K(keys.Inventory)} or Esc to close your inventory.";
                }

                return $"Press {K(keys.Inventory)} to open and close your inventory.";
            }

            return PlayerPanelState.IsEffectivelyExploringInventory
                ? $"Press {P(pad.Inventory)} to close your inventory."
                : $"Press {P(pad.Inventory)} to open and close your inventory.";
        case ETutorialStep.WeaponCharge:
            if (mouseUi)
            {
                return "Hold the right mouse button to charge an attack, then release to swing."
                    + (B(keys.AttackModifier1) && B(keys.AttackModifier2)
                        ? $" Hold {K(keys.AttackModifier1)} or {K(keys.AttackModifier2)} together with it for a different blow."
                        : "")
                    + (B(keys.CancelCharge) ? $" Press {K(keys.CancelCharge)} to cancel a charge." : "");
            }

            return $"Hold {P(pad.Attack)} to charge an attack, then release to swing. Press {P(pad.Cancel)} to cancel a charge.";
        case ETutorialStep.MagicPanelOpen:
            if (mouseUi)
            {
                return B(keys.MagicPanel)
                    ? $"Press {K(keys.MagicPanel)} to open the magic panel."
                    : "Right-click the rune bag in your inventory to open the magic panel.";
            }

            return $"Press {P(pad.MagicPanel)} to open the magic panel.";
        case ETutorialStep.MagicCast:
            {
                bool canBuildFirstCircleSpell = Magic.sMagic != null && Magic.sMagic.CanBuildFirstCircleSpell();
                // whatever the mana: it is how the runes of the first pack are used
                bool hasRunesOfLight = Magic.sMagic != null && Magic.sMagic.HasRunesOfLight();
                string closeKey = B(keys.MagicPanel) ? K(keys.MagicPanel) : "Esc";
                string spellExamplesText = "Cast In Lor for Light, Ort Jux for Magic Arrow, or Bet In Sanct for Resist Blows. ";
                if (mouseUi)
                {
                    if (hasRunesOfLight)
                    {
                        string castKey = B(keys.Cast) ? $"press {K(keys.Cast)} or " : "";
                        return $"Click In and Lor to select them, then {castKey}left-click the spell to cast Light. Press {closeKey} to close the magic panel.";
                    }

                    if (canBuildFirstCircleSpell)
                    {
                        return "Click runes in the magic panel to build a spell, then click the spell runes to cast. " + spellExamplesText + $"Press {closeKey} to close the magic panel.";
                    }

                    return $"Press {closeKey} to close the magic panel.";
                }

                GameActions.PadMagicActions magic = GameActions.PadMagic;
                if (hasRunesOfLight)
                {
                    return $"Use {P(magic.Select)} to select In and Lor, then {P(magic.Cast)} to cast Light; {P(magic.Clear)} clears the runes. Press {P(pad.MagicPanel)} to close the magic panel.";
                }

                if (canBuildFirstCircleSpell)
                {
                    return $"Use {P(magic.Select)} to select runes, {P(magic.Cast)} to cast, and {P(magic.Clear)} to clear. " + spellExamplesText + $"Press {P(pad.MagicPanel)} to close the magic panel.";
                }

                return $"Press {P(pad.MagicPanel)} to close the magic panel.";
            }
        case ETutorialStep.Interactable:
            if (mouseUi)
            {
                return $"Hold the left mouse button, or press {K(keys.Use)}, to use switches, doors, and other interactables when you are close enough.";
            }

            return $"Press {P(pad.Use)} to use switches, doors, and other interactables when you are close enough.";
        case ETutorialStep.StatsPanel:
            if (mouseUi)
            {
                if (!B(keys.Stats))
                {
                    return B(keys.CharacterPanel)
                        ? $"Press {K(keys.CharacterPanel)} with your inventory open to show your character stats, and again to hide them."
                        : $"Give the stats a key on {NoKey}.";
                }

                return $"Press {K(keys.Stats)} to show and hide your character stats.";
            }

            return $"Press {P(pad.Stats)} to show and hide your character stats.";
        case ETutorialStep.Bag:
            if (PlayerPanelState.IsEffectivelyExploringInventory)
            {
                return mouseUi
                    ? "There is something in the bag you carry. Click it to open it."
                    : $"There is something in the bag you carry. Press {P(GameActions.PadInventory.Select)} on it to open it.";
            }

            return mouseUi
                ? $"There is something in the bag you carry. Press {K(HintAction(step))} to open your inventory, then click the bag to open it."
                : $"There is something in the bag you carry. Press {P(pad.Inventory)} to open your inventory, then press {P(GameActions.PadInventory.Select)} on the bag to open it.";
        case ETutorialStep.EquipWeapon:
            if (PlayerPanelState.IsEffectivelyExploringInventory)
            {
                return mouseUi
                    ? "You carry a weapon, but not in your hand. Right-click it to equip it."
                    : $"You carry a weapon, but not in your hand. Hold {P(GameActions.PadInventory.SecondaryUse)} on it to equip it.";
            }

            return mouseUi
                ? $"You carry a weapon, but not in your hand. Press {K(HintAction(step))} to open your inventory, then right-click the weapon to equip it."
                : $"You carry a weapon, but not in your hand. Press {P(pad.Inventory)} to open your inventory, then hold {P(GameActions.PadInventory.SecondaryUse)} on the weapon to equip it.";
        case ETutorialStep.Talk:
            return "Not everyone here is an enemy. "
                   + (mouseUi
                       ? $"Hold the left mouse button on someone, or press {K(keys.Use)}, to talk when you are close enough."
                       : $"Press {P(pad.Use)} on someone to talk when you are close enough.");
        case ETutorialStep.RuneBag:
            return "Spells are cast with runestones. "
                   + (mouseUi
                       ? "Right-click each one in your inventory to put it in the rune bag."
                       : $"Hold {P(GameActions.PadInventory.SecondaryUse)} on each one in your inventory to put it in the rune bag.");
        case ETutorialStep.WearArmour:
            return (mouseUi
                       ? "Right-click a piece of armor in your inventory to wear it"
                       : $"Hold {P(GameActions.PadInventory.SecondaryUse)} on a piece of armor in your inventory to wear it")
                   + ": it protects the part of the body it covers.";
        case ETutorialStep.TurnOffHints:
            return $"You can turn these hints off: press {(mouseUi ? "Esc" : PadGlyphs.Name("Start"))} for the game menu, then OPTIONS, GENERAL, Tutorial hints.";
        case ETutorialStep.OwnedItem:
            return "An item whose name is orange belongs to someone: taking it is a hostile act, if its owner sees you.";
        case ETutorialStep.Fight:
            return "In a fight you cannot sprint, and you move at half speed while you charge a blow, while you swing and for a moment after.";
        case ETutorialStep.Barter:
            {
                string offer = mouseUi
                    ? "Right-click items in your inventory to offer them, and click the trader's items you want"
                    : $"Hold {P(GameActions.PadInventory.SecondaryUse)} on items in your inventory to offer them, and press {P(GameActions.PadInventory.Select)} on the trader's items you want";
                return offer + ": a lit dot means the item is part of the deal. Then choose the reply that makes the offer. "
                    + "To avoid a bad deal, first say that you must think about it: the accuracy depends on your Appraise skill. "
                    + "To demand items is a very hostile act.";
            }
        case ETutorialStep.Water:
            return "All characters can swim, but only for a limited time: it depends on your Swimming skill and on how much you carry. "
                   + "If you drop an item into the water or onto lava, it will probably sink out of sight.";
        case ETutorialStep.Sprint:
            return (mouseUi
                       ? $"Hold {K(keys.Sprint)} while moving forward to sprint. "
                       : $"Hold {P(pad.Sprint)} while moving forward to sprint. ")
                   + "The gauge at the bottom of the screen shows how much is left.";
        case ETutorialStep.Map:
            return "This map is automatically updated as you move about the Abyss. "
                   + $"Press {(mouseUi ? K(keys.Map) : P(pad.Map))} to open and close it.";
        case ETutorialStep.Light:
            return (mouseUi
                       ? "Right-click a torch or a candle in your inventory to light it. "
                       : $"Hold {P(GameActions.PadInventory.SecondaryUse)} on a torch or a candle in your inventory to light it. ")
                   + "It won't last forever.";
        case ETutorialStep.Food:
            return "You feel hungry, eat something. "
                   + (mouseUi
                       ? "Right-click food in your inventory to eat it. "
                       : $"Hold {P(GameActions.PadInventory.SecondaryUse)} on food in your inventory to eat it. ")
                   + "If you sleep on an empty stomach, you will recover fewer points.";
        case ETutorialStep.Sleep:
            return "You feel tired, sleep to rest. When you sleep, you regain lost Vitality and Mana points. "
                   + (mouseUi ? $"To sleep, press {K(keys.Sleep)}. " : $"To sleep, hold {P(pad.Sleep)}. ")
                   + "With a bedroll in your pack your sleep will be more restful.";
        case ETutorialStep.WalkQuietly:
            return (mouseUi
                       ? $"Hold {K(keys.WalkQuietly)} to walk slowly and quietly"
                       : $"Push {P(pad.Move)} only partway to walk slowly and quietly")
                   + ": creatures are less likely to notice you.";
        case ETutorialStep.Quicksave:
            return (mouseUi ? $"Press {K(keys.Quicksave)} to quicksave. " : $"Hold {P(pad.Quicksave)} to quicksave. ")
                   + "The last five are kept.";
        case ETutorialStep.Track:
            return $"Press {(mouseUi ? K(keys.Track) : P(pad.Track))} to use your Track skill: it senses the creatures nearby, and in which direction. "
                   + "It can miss them, so try several times: the higher the skill, the more it tells.";
        case ETutorialStep.Repair:
            return (mouseUi
                       ? "To repair a weapon or a piece of armor, take it from your inventory onto the cursor and click the anvil. "
                       : $"To repair a weapon or a piece of armor, face the anvil, select the item in your inventory, then hold and release {P(GameActions.PadInventory.Throw)}. ")
                   + "Success depends upon your Repair skill, and it is possible to ruin the item. Repairs also take time, and the noise attracts attention.";
        default:
            return "";
        }
    }

    /// <summary>The four walking keys as one word when each is a letter, as WASD; otherwise one by one.</summary>
    private static string WalkKeys()
    {
        UnityEngine.InputSystem.InputAction move = GameActions.KeysWorld.Move;
        string[] parts = { GameBindings.KeyText(move, "Up"), GameBindings.KeyText(move, "Left"), GameBindings.KeyText(move, "Down"), GameBindings.KeyText(move, "Right") };
        bool letters = System.Array.TrueForAll(parts, x => x.Length == 1);
        return letters ? string.Concat(parts) : string.Join(", ", parts);
    }
}
