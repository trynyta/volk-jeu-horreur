using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Petits objets au sol franchissables (retour joueur du 07/12/2026) : un livre, une pile de journaux, un bibelot ne doivent
/// jamais bloquer le joueur. Autour du joueur, chaque collision basse et petite est ignorée par son CharacterController
/// (on passe dessus). Les objets restent visibles et ciblables (le rayon d'interaction les touche toujours).
/// S'installe tout seul sur le joueur.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerStepOver : MonoBehaviour
{
    [Tooltip("Hauteur max d'un objet franchissable (m)")]
    [SerializeField] private float hauteurMax = .35f;
    [Tooltip("Emprise au sol max d'un objet franchissable (m)")]
    [SerializeField] private float empriseMax = .8f;
    [SerializeField] private float rayon = 5f;
    [SerializeField] private float intervalle = .5f;

    private CharacterController cc;
    private readonly HashSet<Collider> ignores = new HashSet<Collider>();
    private readonly Collider[] buffer = new Collider[256];
    private float timer;

    /// <summary>Nombre de collisions ignorées (tests).</summary>
    public int Ignores => ignores.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Attach();
        Attach();
    }

    private static void Attach()
    {
        var p = FindAnyObjectByType<PlayerController>();
        if (p != null && p.GetComponent<PlayerStepOver>() == null && p.GetComponent<CharacterController>() != null)
            p.gameObject.AddComponent<PlayerStepOver>();
    }

    private void Awake() => cc = GetComponent<CharacterController>();

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = intervalle;
        int n = Physics.OverlapSphereNonAlloc(transform.position, rayon, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = buffer[i];
            if (c == cc || ignores.Contains(c) || !Franchissable(c)) continue;
            Physics.IgnoreCollision(cc, c, true);
            ignores.Add(c);
        }
    }

    /// <summary>Collision basse et petite posée au sol, qui n'est ni la maison (murs, marches, sol), ni le monstre, ni une porte.</summary>
    public bool Franchissable(Collider c)
    {
        if (c.isTrigger || c is TerrainCollider || c is CharacterController) return false;
        var b = c.bounds;
        if (b.size.y > hauteurMax || b.size.x > empriseMax || b.size.z > empriseMax) return false;
        string n = c.name;
        if (n.StartsWith("Mur") || n.StartsWith("Allege") || n.StartsWith("Marche") || n.StartsWith("Sol") || n.StartsWith("Plancher")
            || n.StartsWith("Plafond") || n.StartsWith("Seuil") || n.StartsWith("Rampe") || n.StartsWith("Escalier")) return false;
        if (c.GetComponentInParent<Monster>() != null || c.GetComponentInParent<Door>() != null) return false;
        // posé au sol : il y a un sol (autre collision) juste sous lui
        return Physics.Raycast(new Vector3(b.center.x, b.min.y + .05f, b.center.z), Vector3.down, .4f, ~0, QueryTriggerInteraction.Ignore)
            || b.min.y < transform.position.y + .5f;
    }
}
