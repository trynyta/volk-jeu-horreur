using System.Collections.Generic;
using UnityEngine;

/// <summary>Les 6 membres de la famille (rituel du miroir, consignes section 7).</summary>
public enum FamilyMember { GrandMere, GrandPere, Mere, Pere, Fille1, Fille2 }

/// <summary>
/// Photos de famille (rituel du miroir) :
/// - une fiche d'objet (ItemData) par membre, créée au lancement (pas besoin d'asset) ;
/// - un objet posé dans le monde (placeholder : cadre + image sépia) que l'on ramasse avec E.
/// La photo prend 1 emplacement d'inventaire et se pose sur SON réceptacle (PhotoReceptacle).
/// </summary>
public static class FamilyPhoto
{
    public static readonly FamilyMember[] All =
        { FamilyMember.GrandMere, FamilyMember.GrandPere, FamilyMember.Mere, FamilyMember.Pere, FamilyMember.Fille1, FamilyMember.Fille2 };

    private static readonly Dictionary<FamilyMember, ItemData> Items = new Dictionary<FamilyMember, ItemData>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Items.Clear();

    /// <summary>Nom lisible : « grand-mère », « la mère »...</summary>
    public static string Name(FamilyMember m)
    {
        switch (m)
        {
            case FamilyMember.GrandMere: return "grand-mère";
            case FamilyMember.GrandPere: return "grand-père";
            case FamilyMember.Mere: return "la mère";
            case FamilyMember.Pere: return "le père";
            case FamilyMember.Fille1: return "la grande sœur";
            default: return "la petite sœur";
        }
    }

    /// <summary>« de grand-mère », « de la mère », « du père »...</summary>
    public static string Of(FamilyMember m)
    {
        string n = Name(m);
        if (n.StartsWith("le ")) return "du " + n.Substring(3);
        return "de " + n;
    }

    /// <summary>Fiche d'objet de la photo de ce membre (toujours la même pour un membre).</summary>
    public static ItemData Item(FamilyMember m)
    {
        if (Items.TryGetValue(m, out ItemData item) && item != null) return item;
        item = ScriptableObject.CreateInstance<ItemData>();
        item.name = "Photo_" + m;
        item.type = ItemType.Photo;
        item.member = m;
        item.displayName = "Photo " + Of(m);
        item.description = "À poser sur son réceptacle, puis à brûler avec une bougie allumée.";
        item.hideFlags = HideFlags.DontSave;
        Items[m] = item;
        return item;
    }

    /// <summary>Pose une photo ramassable dans le monde.</summary>
    public static PickupItem CreatePickup(FamilyMember m, Vector3 position, Quaternion rotation)
    {
        var root = new GameObject("Photo_" + m);
        root.transform.SetPositionAndRotation(position, rotation);

        var model = SpawnManager.Instance != null ? SpawnManager.Instance.PhotoModel(m) : null;
        if (model != null) SpawnManager.PlaceModel(model, root.transform, Vector3.zero); // cadre posé debout sur son chevalet
        else
        {
            // Cadre en bois sombre
            Box(root.transform, "Cadre", new Vector3(0f, .01f, 0f), new Vector3(.22f, .02f, .28f), new Color(.18f, .11f, .06f));
            // Image sépia, légèrement lumineuse pour qu'on la repère à la lampe
            var img = Box(root.transform, "Image", new Vector3(0f, .022f, 0f), new Vector3(.17f, .006f, .22f), new Color(.62f, .5f, .33f));
            var mat = img.GetComponent<Renderer>().material;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(.08f, .06f, .03f));
            }
        }

        // Collider assez grand pour viser facilement
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, .08f, 0f);
        col.size = new Vector3(.3f, .18f, .36f);

        var pickup = root.AddComponent<PickupItem>();
        pickup.Data = Item(m);
        return pickup;
    }

    private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material = RandomUtil.Lit(color);
        return go;
    }
}
