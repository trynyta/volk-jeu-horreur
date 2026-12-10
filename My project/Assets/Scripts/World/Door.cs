using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Porte : s'ouvre et se ferme avec E. Si la zone qu'elle ferme est verrouillée :
/// - clé : il faut avoir la clé dans le trousseau, sinon "Verrouillée" ;
/// - code : ouvre le pavé à code.
/// Déverrouiller une porte ouvre toute sa zone (toutes les portes de la zone se déverrouillent).
/// Ouvrir/fermer fait du bruit (consignes section 10 : moyen).
/// </summary>
public class Door : MonoBehaviour, IInteractable
{
    [Tooltip("Zone que cette porte ferme. Vide = porte jamais verrouillée")]
    public Zone zone;
    [Tooltip("Zone de l'autre côté (d'où l'on arrive). Sert à savoir si la porte est atteignable")]
    public Zone fromZone;
    [Tooltip("Pivot qui tourne (enfant 'Charniere' par défaut)")]
    [SerializeField] private Transform hinge;
    [SerializeField] private float openAngle = -90f;
    [Tooltip("Vitesse d'ouverture en degrés par seconde")]
    [SerializeField] private float swingSpeed = 220f;
    [Tooltip("Rayon du bruit à l'ouverture / fermeture")]
    [SerializeField] private float noiseRadius = 8f;
    [SerializeField] private bool startOpen;

    [Header("Mouvements réalistes (profils simulés dans Blender, Resources/profils_mouvements.json)")]
    [Tooltip("Tirées au hasard quand le joueur ouvre (répéter un nom = plus fréquent)")]
    [SerializeField] private string[] variantesJoueur = { "normale", "normale", "normale", "normale", "lente_grincante", "lente_grincante", "rapide", "coincee_forcee" };
    [SerializeField] private string varianteMonstre = "rapide";
    [SerializeField] private string[] variantesFermeture = { "fermeture_douce", "fermeture_douce", "fermeture_claquee" };
    private string profil;          // variante en cours (null = immobile)
    private float tProfil;
    private float angleDepart;      // angle réel au lancement (évite tout saut si la porte n'était pas à fond)

    [Tooltip("Largeur de l'ouverture (pour l'obstacle de navigation du monstre)")]
    [SerializeField] private float width = 1.1f;

    private bool isOpen;
    private float angle;
    private static KeyRing playerKeys;
    private NavMeshObstacle obstacle;

    public bool IsOpen => isOpen;
    public Transform Hinge => hinge;
    public float OpenAngle => openAngle;
    public bool IsLocked => zone != null && !zone.IsOpen;

    private void Awake()
    {
        if (hinge == null) hinge = transform.Find("Charniere");
        isOpen = startOpen;
        angle = isOpen ? openAngle : 0f;
        ApplyAngle();

        // Porte verrouillée = mur pour le monstre (il ne va pas dans les zones fermées)
        obstacle = gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, 1.1f, 0f);
        obstacle.size = new Vector3(width, 2.2f, .4f);
        obstacle.carving = true;
        obstacle.enabled = IsLocked;
    }

    /// <summary>Le monstre ouvre une porte non verrouillée (bruit émis en son nom : il ne s'entend pas lui-même).</summary>
    public bool OpenBy(GameObject who)
    {
        if (IsLocked || isOpen) return false;
        isOpen = true;
        Lancer(varianteMonstre);
        SoundManager.Play(Sfx.DoorOpen, transform.position + Vector3.up, .8f, 15f);
        NoiseSystem.MakeNoise(transform.position, noiseRadius, who);
        return true;
    }

    public string Prompt
    {
        get
        {
            if (!IsLocked) return isOpen ? "[E] Fermer" : "[E] Ouvrir";
            switch (zone.lockType)
            {
                case LockType.Cle: return HasKey() ? "[E] Déverrouiller" : "Verrouillée";
                case LockType.Code: return ZoneManager.Instance != null && ZoneManager.Instance.DebugShowCodes ? $"[E] Entrer le code  (test : {zone.code})" : "[E] Entrer le code";
                default: return "[E] Ouvrir";
            }
        }
    }

    public void Interact(GameObject interactor)
    {
        if (!IsLocked) { Toggle(); return; }

        switch (zone.lockType)
        {
            case LockType.Cle:
                if (HasKey(interactor))
                {
                    SoundManager.Play(Sfx.Unlock, transform.position, .7f, 8f);
                    Unlock();
                }
                else
                {
                    HUD.Message($"Verrouillée. Il faut {zone.keyName}.");
                    SoundManager.Play(Sfx.DoorLocked, transform.position, .8f, 6f, .1f);
                    NoiseSystem.MakeNoise(transform.position, 2f, interactor); // la poignée qui force
                }
                break;

            case LockType.Code:
                if (CodePanel.Instance == null) { Debug.LogWarning("Door : aucun CodePanel dans le HUD.", this); return; }
                CodePanel.Instance.Show(zone.displayName, zone.code, ok => { if (ok) NetGame.Act(new NetAction { type = NetAction.Unlock, id = NetGame.IdOf(this) }); }, interactor.GetComponent<PlayerController>());
                break;

            default:
                Unlock();
                break;
        }
    }

    public void Unlock()
    {
        if (!IsLocked) return;   // coop : déjà ouverte par l'autre joueur
        if (ZoneManager.Instance != null) ZoneManager.Instance.Open(zone);
        else zone.SetOpen(true);
        if (!isOpen) Toggle();
    }

    public void Toggle()
    {
        isOpen = !isOpen;
        Lancer(isOpen ? variantesJoueur[Random.Range(0, variantesJoueur.Length)]
                      : variantesFermeture[Random.Range(0, variantesFermeture.Length)]);
        SoundManager.Play(isOpen ? Sfx.DoorOpen : Sfx.DoorClose, transform.position + Vector3.up, .8f, 15f);
        NoiseSystem.MakeNoise(transform.position, noiseRadius, gameObject);
    }

    private bool HasKey(GameObject interactor = null)
    {
        KeyRing r = interactor != null ? interactor.GetComponent<KeyRing>() : null;   // celui qui ouvre (le double de l'autre joueur en coop)
        if (r == null)
        {
            if (playerKeys == null && PlayerController.Local != null) playerKeys = PlayerController.Local.GetComponent<KeyRing>();
            r = playerKeys;
        }
        return r != null && r.Has(zone.keyId);
    }

    private void Update()
    {
        if (obstacle != null && obstacle.enabled != IsLocked) obstacle.enabled = IsLocked;
        if (profil != null)
        {   // ouverture / fermeture réaliste : décollement, à-coups, rebond en butée, loquet
            tProfil += Time.deltaTime;
            float u = MouvementsPieces.Echantillon("porte", profil, tProfil);
            angle = isOpen ? angleDepart + (openAngle - angleDepart) * u   // ouverture : de l'angle actuel vers l'ouvert
                           : angleDepart * u;                              // fermeture : u va de 1 à 0
            ApplyAngle();
            if (tProfil >= MouvementsPieces.Duree("porte", profil)) profil = null;
            return;
        }
        float target = isOpen ? openAngle : 0f;
        if (Mathf.Approximately(angle, target)) return;
        angle = Mathf.MoveTowards(angle, target, swingSpeed * Time.deltaTime);
        ApplyAngle();
    }

    private void Lancer(string variante)
    {
        // pas de profil chargé (fichier absent) : on retombe sur l'ancienne rotation à vitesse constante
        if (MouvementsPieces.Duree("porte", variante) <= 0f) { profil = null; return; }
        profil = variante;
        tProfil = 0f;
        angleDepart = angle;
    }

    private void ApplyAngle()
    {
        if (hinge != null) hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
    }
}
