using UnityEngine;

public class Fist : WeaponBase
{
    public Material[] skinMaterials;

    public override EEquipAction Equip()
    {
        SetSkin();
        return base.Equip();
    }

    /// <summary>
    /// The hand in the skin of the character's portrait: the second one is dark, a man's and a woman's (HEADS.GR). Initialize()
    /// is never called on the fist, which Inventory makes itself; and a game loaded with the fist out brings another portrait.
    /// </summary>
    public void SetSkin()
    {
        // the model is switched off while the hand is lowered (WeaponBase.ApplyLoweredWeaponVisuals())
        MeshRenderer renderer = GetComponentInChildren<MeshRenderer>(true);
        if (renderer != null)
        {
            renderer.material = skinMaterials[PlayerData.sData.portrait == 1 ? 1 : 0];
        }
    }
}
