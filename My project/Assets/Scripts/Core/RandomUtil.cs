using System.Collections.Generic;
using UnityEngine;

public static class RandomUtil
{
    /// <summary>Mélange une liste au hasard (Fisher-Yates).</summary>
    public static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = GameRandom.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public static T Pick<T>(IList<T> list)
    {
        return list == null || list.Count == 0 ? default : list[GameRandom.Range(0, list.Count)];
    }

    /// <summary>
    /// Grossit un objet à ramasser (jusqu'à x3,5) pour qu'il soit bien visible, sans dépasser maxSize mètres. Le bas reste posé au même endroit.
    /// </summary>
    public static void Enlarge(Transform t, float factor = 3.5f, float maxSize = .7f)
    {
        var renderers = t.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        float f = Mathf.Clamp(maxSize / Mathf.Max(.001f, Mathf.Max(b.size.x, b.size.y, b.size.z)), 1f, factor);
        t.localScale *= f;
        t.position += Vector3.up * ((t.position.y - b.min.y) * (f - 1f));
        // objet lancé (physique) : il tombe tout seul ; sinon on le pose sur son support (les pivots des modèles ne sont pas au bas)
        var rb = t.GetComponent<Rigidbody>();
        if (rb == null || rb.isKinematic) Ground(t);
    }

    /// <summary>Pose le bas du rendu sur la première surface sous l'objet (sol, meuble), à 1 m au plus. Retire le flottement
    /// et l'enfoncement dus aux pivots des modèles.</summary>
    public static void Ground(Transform t)
    {
        var renderers = t.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        var from = new Vector3(b.center.x, b.max.y + .05f, b.center.z);
        float best = float.MaxValue; Vector3 hitPoint = Vector3.zero;
        foreach (var h in Physics.RaycastAll(from, Vector3.down, b.size.y + 1.05f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(t) && h.distance < best) { best = h.distance; hitPoint = h.point; }
        if (best < float.MaxValue) t.position += Vector3.up * (hitPoint.y + .003f - b.min.y);
    }

    /// <summary>Fait apparaître le prefab d'un item dans le monde, prêt à être ramassé.</summary>
    public static GameObject SpawnItem(ItemData item, Vector3 position, Quaternion rotation)
    {
        if (item == null) return null;
        if (item.worldPrefab == null)
        {
            Debug.LogWarning($"L'item {item.name} n'a pas de World Prefab : impossible de le placer.", item);
            return null;
        }

        GameObject spawned = Object.Instantiate(item.worldPrefab, position, rotation);
        if (spawned.TryGetComponent(out PickupItem pickup)) pickup.Data = item;
        return spawned;
    }

    /// <summary>Matériau URP Lit teinté : le matériau par défaut d'une primitive est rose dans la build (URP).
    /// Lit est déjà dans la build car les matériaux de la scène l'utilisent.</summary>
    public static Material Lit(Color c)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        return sh != null ? new Material(sh) { color = c } : null;
    }
}
