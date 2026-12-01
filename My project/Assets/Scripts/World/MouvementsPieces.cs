using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Profils de mouvement réalistes des pièces mobiles (portes, tiroirs, couvercles, frigo), simulés dans Blender
// (Blender/scene_unity/animations/profils.py) et lus ici depuis profils_mouvements.json (TextAsset, dossier Resources).
// Usage : StartCoroutine(MouvementsPieces.Jouer(charniere, Famille.Porte, "lente_grincante", angleMax, axe, surSon));
// Le jeu choisit la variante : portes du joueur ~ normale 55 %, lente_grincante 20 %, rapide 15 %, coincee_forcee 10 % ;
// le monstre : rapide ; événement de peur : entrouverte_seule.
public static class MouvementsPieces
{
    [Serializable] class Son { public string type; public float t; }
    [Serializable] class Profil { public string famille; public string variante; public float[] u; public Son[] sons; }
    [Serializable] class Fichier { public int fps; public Profil[] profils; }

    static Dictionary<string, Profil> cache;
    static int fps = 60;

    static void Charger()
    {
        if (cache != null) return;
        cache = new Dictionary<string, Profil>();
        var ta = Resources.Load<TextAsset>("profils_mouvements");
        if (ta == null) { Debug.LogError("[Mouvements] Resources/profils_mouvements.json introuvable"); return; }
        var f = JsonUtility.FromJson<Fichier>(ta.text);
        fps = f.fps;
        foreach (var p in f.profils) cache[p.famille + "/" + p.variante] = p;
    }

    public static string[] Variantes(string famille)
    {
        Charger();
        var l = new List<string>();
        foreach (var k in cache.Keys) if (k.StartsWith(famille + "/")) l.Add(k.Substring(famille.Length + 1));
        return l.ToArray();
    }

    /// <summary>Durée du profil en secondes.</summary>
    public static float Duree(string famille, string variante)
    {
        Charger();
        return cache.TryGetValue(famille + "/" + variante, out var p) ? (p.u.Length - 1) / (float)fps : 0f;
    }

    /// <summary>Ouverture normalisée (0 fermé, 1 ouvert) au temps t, interpolée.</summary>
    public static float Echantillon(string famille, string variante, float t)
    {
        Charger();
        if (!cache.TryGetValue(famille + "/" + variante, out var p)) return Mathf.Clamp01(t);
        float i = Mathf.Clamp(t * fps, 0, p.u.Length - 1);
        int a = (int)i;
        int b = Mathf.Min(a + 1, p.u.Length - 1);
        return Mathf.Lerp(p.u[a], p.u[b], i - a);
    }

    /// <summary>Anime une pièce. Rotation (angle en degrés autour d'un axe local) ou translation (distance en m).
    /// surSon(type) est appelé au bon instant : "grincement", "choc", "loquet".</summary>
    public static IEnumerator Jouer(Transform piece, string famille, string variante, float amplitude, Vector3 axeLocal,
                                    bool translation = false, Action<string> surSon = null)
    {
        Charger();
        if (!cache.TryGetValue(famille + "/" + variante, out var p)) yield break;
        // pose fermée de référence : une fermeture part de l'état ouvert (u = 1), une ouverture de l'état fermé (u = 0)
        float u0 = p.u[0];
        var rot0 = piece.localRotation * Quaternion.AngleAxis(-amplitude * u0, axeLocal);
        var pos0 = piece.localPosition - axeLocal.normalized * (amplitude * u0);
        int prochainSon = 0;
        float duree = (p.u.Length - 1) / (float)fps;
        for (float t = 0; t <= duree; t += Time.deltaTime)
        {
            float u = Echantillon(famille, variante, t);
            if (translation) piece.localPosition = pos0 + axeLocal.normalized * (amplitude * u);
            else piece.localRotation = rot0 * Quaternion.AngleAxis(amplitude * u, axeLocal);
            while (p.sons != null && prochainSon < p.sons.Length && p.sons[prochainSon].t <= t)
                surSon?.Invoke(p.sons[prochainSon++].type);
            yield return null;
        }
    }
}
