using UnityEngine;

public class FishingPole : UUObject
{
    // one tile; not a field any more, whose value the prefab would keep
    private const float FishingDistance = Tile.xzScale;
    public AudioClip fishFlop;

    private float timeOfLastCatch;

    public override string GetUseText()
    {
        return "Fish";
    }
    
    public override EEquipAction Equip()
    {
        if (PlayerObject.Player.isInWater || !IsWaterAhead())
        {
            Messages.Add(1, 101);
        }
        else
        {
            Skills.ESkillTestResult skillResult = Skills.GetResult(Skills.GetSkill(ESkill.Track), 0);
            if (Magic.sMagic.IsSpellActive(Magic.ESpell.FreezeTime))
            {
                // fish won't bite when time is frozen
                skillResult = Skills.ESkillTestResult.Failure;
            }
            switch (skillResult)
            {
            case Skills.ESkillTestResult.CriticalSuccess:
            case Skills.ESkillTestResult.Success:
                if (Time.time < timeOfLastCatch + 3.0f)
                {
                    Messages.Add(1, 102);
                }
                else
                {
                    UUObject fish = LevelLoader.CreateObjectOfType(EObjectType.Fish);
                    if (fish != null)
                    {
                        // as fresh as food gets, as in the original: UW.EXE 0x37d8e sets quality 63
                        fish.quality = 63;
                        // Initialize name properties so fish has proper name
                        fish.PostLoadInitialize();
                        // Into the hand, as in the original (UW.EXE 0x37d8e (UseMagic, USEITEMS.C)), or the pack when the
                        // hand is full. Ours, the user's choice of 1 January 2027: one too heavy to pick up falls to the
                        // ground, where the original lets it go (UW.EXE 0x73f34 (go_fish, WORLDEV.C)).
                        if (PlayerObject.RefuseTooHeavy(fish.carryWeightWithContents))
                        {
                            DropFish(fish);
                        }
                        else
                        {
                            fish.gameObject.SetActive(false);
                            if (Inventory.sInv.HeldObject != null)
                            {
                                Inventory.Add(fish);
                            }
                            else
                            {
                                Inventory.GrantNewItemToMouseOrInventory(fish);
                            }
                        }
                        Messages.Add(1, 99);

                        Utils.PlayClip(fishFlop, PlayerObject.Player.transform.position);

                        ++PlayerData.sData.numFishCaught;
                    }
                    timeOfLastCatch = Time.time;
                }
                break;
            case Skills.ESkillTestResult.Failure:
            case Skills.ESkillTestResult.CriticalFailure:
                Messages.Add(1, 100);
                break;
            }
        }

        return EEquipAction.Use;
    }

    /// <summary>
    /// The fish falls from half a metre onto the middle of the player's tile, or onto what lies there: made inside
    /// another fish, it was thrown far off and lost in the water.
    /// </summary>
    private static void DropFish(UUObject fish)
    {
        Vector3 pos = LevelLoader.GetTile(PlayerObject.Player.transform.position).GetCenter();
        pos.y = PlayerObject.Player.mainCamera.transform.position.y;
        if (Physics.SphereCast(pos, 0.15f, Vector3.down, out RaycastHit under, FishingDistance,
                LayerMasks.EnvironmentOnly | (1 << LayerMask.NameToLayer("Objects"))))
        {
            pos.y = under.point.y + 0.5f;
        }
        fish.transform.position = pos;
        LevelLoader.AddToWorld(fish);
    }

    /// <summary>
    /// Whether there is water no higher than the player's feet within a tile in front of him, wherever he looks up or
    /// down. The original asks it of one point, 1.375 tiles ahead (UW.EXE 0x73f34 (go_fish, WORLDEV.C)); ours, the user's
    /// choice of 1 January 2027: any point up to a tile counts, so only the distance matters, and a wall stops it.
    /// </summary>
    private bool IsWaterAhead()
    {
        Vector3 eye = PlayerObject.Player.mainCamera.transform.position;
        Vector3 ahead = PlayerObject.Player.transform.forward;
        float reach = Physics.Raycast(eye, ahead, out RaycastHit wall, FishingDistance, LayerMasks.EnvironmentAndCeiling)
            ? wall.distance
            : FishingDistance;
        CharacterController body = PlayerObject.Player.GetComponent<CharacterController>();
        float feet = body.transform.TransformPoint(body.center).y - 0.5f * body.height;
        for (float d = 0.0f; d < reach; d += 0.1f)
        {
            Vector3 p = eye + d * ahead;
            Tile t = LevelLoader.GetTile(p);
            if (t != null && t.type != 0 && t.GetFloorTerrain() == ETerrainType.Water && t.GetStandingFloorY(p.x, p.z) < feet + 0.1f)
            {
                return true;
            }
        }

        return false;
    }
}
