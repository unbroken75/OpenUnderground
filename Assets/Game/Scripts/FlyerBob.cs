using UnityEngine;

/// <summary>
/// The rise and fall of a flying creature's model in the air, wherever it is and whatever it does: at rest, in a
/// fight, through its blows and on its way (fix 399).
/// </summary>
/// <remarks>
/// The original's flyers never hang still: UW.EXE 0x197af (crit_attack, AI.C) changes their height about 0.2 m
/// either way every quarter second in a fight, and UW.EXE 0x18cb1 (crit_drunkwalk, AI.C) drifts them at random at
/// rest. Here only the model moves, not the creature: its body, which blows meet and walls stop, stays on its height,
/// so nothing else has to know. Two kinds, the user's choices of 1 January 2027:
/// - the bats, the mongbat and the imp go with their wings, up as they beat down and down as they rise, as their own
///   clips already do by 4 cm. The beat is read from the wings themselves, so it holds for every clip at any speed;
/// - the gazer, the ghosts and the wisp, with no wings to beat, float slowly at random.
/// </remarks>
public class FlyerBob
{
    // How far the model would go, each way, with the wings straight up and down and no lag; it goes about two thirds
    // of it on the bats, which beat 2 or 3 times a second, and half on the imp and the mongbat, which beat once or
    // twice. Sizes set by eye in play (the user, 1 January 2027).
    private const float BatBob = 0.20f;
    private const float ImpBob = 0.50f;

    /// <summary>How late the body answers the wings, in seconds: as in the clips themselves (0.07 s on the bat's).</summary>
    private const float WingLag = 0.07f;

    /// <summary>How far the wingless float, each way: half the original's two units, set by eye with the others.</summary>
    private const float FloatBob = 0.10f;
    private const float FloatPace = 1.2f;

    /// <summary>How fast the model goes back to its place, in metres a second, when the bob ends.</summary>
    private const float SettleSpeed = 1.0f;

    private readonly Transform root;
    private readonly Transform[] parts;
    private readonly Vector3[] home;
    private readonly Vector3[] written;

    private readonly float wingBob;
    private readonly Transform shoulderLeft;
    private readonly Transform shoulderRight;
    private readonly Transform tipLeft;
    private readonly Transform tipRight;

    private readonly float seed;
    private float time;
    private float share;
    private float offset;

    /// <summary>Whether it bobs with its wings, and not at random.</summary>
    public bool Winged => tipRight != null;

    public FlyerBob(Transform creature, EObjectType type)
    {
        root = creature;
        string shoulder = null;
        string tip = null;
        switch (type)
        {
        case EObjectType.CaveBat:
        case EObjectType.VampireBat:
            wingBob = BatBob;
            shoulder = "upperarm_";
            tip = "middle_02_";
            break;
        case EObjectType.Imp:
        case EObjectType.Mongbat:
            wingBob = ImpBob;
            shoulder = "Wing_";
            tip = "Wing4_";
            break;
        }

        if (shoulder != null)
        {
            shoulderLeft = Utils.FindInModel(creature, shoulder + "l");
            shoulderRight = Utils.FindInModel(creature, shoulder + "r");
            tipLeft = Utils.FindInModel(creature, tip + "l");
            tipRight = shoulderLeft != null && shoulderRight != null && tipLeft != null ? Utils.FindInModel(creature, tip + "r") : null;
        }

        if (Winged)
        {
            // the skeleton alone, which carries the whole model: the imp's sparks are put between its hands on
            // every frame, and moved with it they would go twice as far
            Transform skeleton = shoulderLeft;
            while (skeleton.parent != creature)
            {
                skeleton = skeleton.parent;
            }
            parts = new[] { skeleton };
        }
        else
        {
            parts = new Transform[creature.childCount];
            for (int i = 0; i < parts.Length; ++i)
            {
                parts[i] = creature.GetChild(i);
            }
        }

        home = new Vector3[parts.Length];
        written = new Vector3[parts.Length];
        for (int i = 0; i < parts.Length; ++i)
        {
            home[i] = written[i] = parts[i].localPosition;
        }
        seed = Random.Range(0.0f, 1000.0f);
    }

    /// <summary>
    /// Once a frame, after the clip has moved the model. <paramref name="bobs"/> false brings the model back to its
    /// place; <paramref name="onPath"/> leaves the wingless to the bob of their way (Critter.MoveAlongPath()).
    /// The model goes no farther up than <paramref name="roomAbove"/> nor down than <paramref name="roomBelow"/>.
    /// </summary>
    public void Update(float deltaTime, bool bobs, bool onPath, float roomAbove, float roomBelow)
    {
        float wanted = 0.0f;
        if (bobs && Winged)
        {
            wanted = -wingBob * 0.5f * (Lift(shoulderLeft, tipLeft) + Lift(shoulderRight, tipRight));
        }
        else if (!Winged)
        {
            time += deltaTime;
            share = Mathf.MoveTowards(share, bobs && !onPath ? 1.0f : 0.0f, deltaTime);
            wanted = FloatBob * share * Mathf.Clamp(3.0f * Mathf.PerlinNoise(seed, FloatPace * time) - 1.5f, -1.0f, 1.0f);
        }

        wanted = Mathf.Clamp(wanted, -Mathf.Max(0.0f, roomBelow), Mathf.Max(0.0f, roomAbove));
        offset = bobs
            ? Mathf.Lerp(offset, wanted, 1.0f - Mathf.Exp(-deltaTime / WingLag))
            : Mathf.MoveTowards(offset, 0.0f, SettleSpeed * deltaTime);

        Vector3 up = root.InverseTransformVector(offset * Vector3.up);
        for (int i = 0; i < parts.Length; ++i)
        {
            if (parts[i] == null)
            {
                continue;
            }

            // A part the clip moves has been put in its place again since the last frame; the others
            // are still where this left them.
            if (parts[i].localPosition != written[i])
            {
                home[i] = parts[i].localPosition;
            }
            written[i] = home[i] + up;
            parts[i].localPosition = written[i];
        }
    }

    /// <summary>How high a wing is held: 1 straight up, -1 straight down.</summary>
    private static float Lift(Transform shoulder, Transform tip)
    {
        return (tip.position - shoulder.position).normalized.y;
    }
}
