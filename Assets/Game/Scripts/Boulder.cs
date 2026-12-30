using UnityEngine;

public class Boulder : UUObject
{
    public AudioClip breakSound;

    // The unseen wall of a boulder that closes the way back (ClosesTheWayBack()): not a child, or it would weigh
    // on the boulder's body and turn with it as it falls.
    private GameObject barrier;

    public override void Update()
    {
        base.Update();
        bool closes = ClosesTheWayBack();
        if (closes && barrier == null)
        {
            // Among the boulders, from the wall on the north to the diagonal one on the south, up to the ceiling.
            Tile tile = LevelLoader.GetTile(transform.position);
            barrier = new GameObject("BoulderBarrier");
            barrier.layer = LayerMask.NameToLayer("PlayerOnlyBlocker");
            barrier.transform.position = new Vector3((tile.x + 0.83f) * Tile.xzScale,
                tile.floorHeight * Tile.yScale + 3.0f, (tile.y + 0.33f) * Tile.xzScale);
            barrier.AddComponent<BoxCollider>().size = new Vector3(1.0f, 6.0f, 4.0f);
        }
        else if (!closes)
        {
            RemoveBarrier();
        }
    }

    // Broken, or the level left: the wall goes with the boulder, and comes back with it.
    private void OnDisable()
    {
        RemoveBarrier();
    }

    private void RemoveBarrier()
    {
        if (barrier != null)
        {
            Destroy(barrier);
            barrier = null;
        }
    }

    /// <summary>
    /// The large boulders that fall on tile 49,16 of level 2 close the way back: with no rock hammer the player
    /// has to go on into the water. In the original the boulder looks small there and still cannot be passed nor
    /// jumped over (the user under DOSBox, 30 December 2026); here the jump rises higher than the boulder is
    /// tall. So from the moment the first one falls an unseen wall stands in the mouth of the passage, for the
    /// player alone, for as long as a large boulder is there. Not saved: made again after a load.
    /// </summary>
    private bool ClosesTheWayBack()
    {
        if (type != EObjectType.MediumBoulder || levelIndex != 2)
        {
            return false;
        }
        Tile tile = LevelLoader.GetTile(transform.position);
        return tile != null && tile.x == 49 && tile.y == 16;
    }

    /// <summary>
    /// A boulder that lay still for good when the game was saved had no body any more (UUObject.FixOnceAtRest()):
    /// given one again by the load, it moved, and with it the heap that lay on it.
    /// </summary>
    protected override void RestoreFromSaveData(LevelObjectSaveData data)
    {
        base.RestoreFromSaveData(data);
        if (data is UUObjectSaveData { hasRigidbody: false } && TryGetComponent(out Rigidbody rb))
        {
            rb.isKinematic = true;
            Destroy(rb);
        }
    }

    /// <summary>A boulder at rest for good on this one, broken now, gets its body back and falls.</summary>
    private void LetFallWhatLayOnIt(Bounds broken)
    {
        foreach (Collider c in Physics.OverlapBox(broken.center + 0.3f * Vector3.up, broken.extents, Quaternion.identity,
                     (1 << LayerMask.NameToLayer("Environment")) | (1 << LayerMask.NameToLayer("Objects"))))
        {
            Boulder above = c.GetComponentInParent<Boulder>();
            if (above == null || above == this || above.isStatic || above.GetComponent<Rigidbody>() != null
                || above.transform.position.y < broken.min.y + 0.5f)
            {
                continue;
            }
            above.gameObject.AddComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            above.RefreshBodyMass();
            above.fixWhenAtRest = true;
        }
    }

    /// <summary>
    /// Breaks the boulder as the original's rock hammer does (UW.EXE 0x3797e (UseRockHammerOn, USEITEMS.C)):
    /// into 0x155 - type + 1 + rand() % 2 pieces - 3-4 from a large boulder of type 339, 2-3 from one of 340,
    /// 1-2 from a boulder, 0-1 from a small one - each one or two sizes smaller, and below the small boulder a
    /// pile of 3 to 8 sling stones.
    /// </summary>
    public void Break()
    {
        Utils.PlayClip(breakSound, transform.position);

        // out of the way of its own pieces at once; destroyed below, when they are placed around it
        this.gameObject.SetActive(false);
        ParticleSpawner.SpawnParticle(EParticleType.RockBreak, cachedRenderer.bounds.center);
        LetFallWhatLayOnIt(cachedRenderer.bounds);

        float radius = type is EObjectType.LargeBoulder or EObjectType.MediumBoulder ? 0.5f : 0.2f;
        int count = (int)EObjectType.Boulder - (int)type + 1 + Random.Range(0, 2);
        for (int i = 0; i < count; ++i)
        {
            int piece = (int)type + 1 + Random.Range(0, 2);
            EObjectType pieceType = piece > (int)EObjectType.SmallBoulder ? EObjectType.SlingStone : (EObjectType)piece;
            UUObject obj = LevelLoader.CreateObjectOfType(pieceType);
            if (obj == null)
            {
                continue;
            }

            if (pieceType == EObjectType.SlingStone)
            {
                obj.quantity = Random.Range(3, 9);
            }

            PositionPossessedObject(obj, radius);
        }

        // gone for good: switched off alone it stayed in the scene, out of every list, and one of the level's
        // data kept its place in the level's index
        Utils.DestroyItem(this);
    }
}
