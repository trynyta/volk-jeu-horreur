using NUnit.Framework;
using UnityEngine;

/// <summary>Règles pures ajoutées le 09/12/2026 (fusible, ouvrants, objet du collier).</summary>
public class Regles0912Tests
{
    [Test]
    public void FusibleALaLimite_Saute()
    {
        Assert.IsFalse(FuseBox.Overloaded(4, 5, false));
        Assert.IsTrue(FuseBox.Overloaded(5, 5, false));
    }

    [Test]
    public void FusibleAuRituelFinal_NeSauteJamais()
    {
        Assert.IsFalse(FuseBox.Overloaded(12, 5, true));
    }

    [Test]
    public void OuvrantBornes_ZeroPuisButee()
    {
        Assert.AreEqual(0f, Openable.Ease(0f, true), 1e-4f);
        Assert.AreEqual(1f, Openable.Ease(1f, true), 1e-4f);
        Assert.AreEqual(0f, Openable.Ease(0f, false), 1e-4f);
        Assert.AreEqual(1f, Openable.Ease(1f, false), 1e-4f);
    }

    [Test]
    public void OuvrantOuverture_DepasseUnPeuSeulementEnOuvrant()
    {
        float max = 0f, maxClose = 0f;
        for (int i = 0; i <= 100; i++)
        {
            max = Mathf.Max(max, Openable.Ease(i / 100f, true));
            maxClose = Mathf.Max(maxClose, Openable.Ease(i / 100f, false));
        }
        Assert.Greater(max, 1f);
        Assert.Less(max, 1.1f);
        Assert.AreEqual(1f, maxClose, 1e-4f);
    }

    [Test]
    public void CleSansGestionnaireDeZones_NonUtilisee()
    {
        Assert.IsFalse(KeyRing.IsUsed("Cle_Inexistante"));
    }

    [Test]
    public void CollierEnFinDEnum_NeDecalePasLesAssets()
    {
        Assert.AreEqual((int)ItemType.Photo + 1, (int)ItemType.Collar);
    }
}
