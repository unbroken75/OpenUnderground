using UnityEngine;
using System.Collections;

public class Incense : UUObject
{
    public CutscenePlayer[] dreams;

    public void TryBurn()
    {
        // simplification = if you try to combine torch and incense, it just goes straight to the dreams
        // can sleep here reports if can't and why not
        if (Utils.CanSleepHere(notify: true))
        {
            PlayerObject.Player.StartCoroutine(IncenseUpdate());
        }
    }

    private IEnumerator IncenseUpdate()
    {
        yield return PlayerObject.Player.FadeToCutscene();

        Magic.SkipTime(30 * 60); // 30 minutes

        // play one of the three cup dreams
        CutscenePlayer dream = Instantiate(dreams[PlayerData.sData.cupDreamIndex]);
        while (dream != null)
        {
            yield return null;
        }
        ++PlayerData.sData.cupDreamIndex;
        PlayerData.sData.cupDreamIndex %= dreams.Length;
        
        Utils.DestroyItem(this);

        yield return PlayerObject.Player.FadeFromCutscene();
    }
}
