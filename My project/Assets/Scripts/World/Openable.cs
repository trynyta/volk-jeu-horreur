using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pièce de meuble qui s'ouvre (09/12/2026) : porte de placard ou d'armoire, tiroir, couvercle, capot du coffre de la voiture.
/// E ouvre / ferme avec une animation amortie (léger rebond en butée). Les réglages (axe, angle, glissement) sont calculés
/// dans l'éditeur par Volk0912.Ouvrants, d'après la forme du meuble exportée de Blender (origine = charnière).
/// Des objets (clés, bougies, items) peuvent être rangés dedans : ils suivent la pièce mobile (Store).
/// </summary>
public class Openable : MonoBehaviour, IInteractable
{
    public enum Kind { Porte, Tiroir, Couvercle }

    public Kind kind;
    [Tooltip("Axe de rotation (repère local du parent) pour une porte ou un couvercle")]
    public Vector3 axis = Vector3.up;
    public float openAngle = 95f;
    [Tooltip("Glissement d'un tiroir (repère local du parent)")]
    public Vector3 slide;
    [Tooltip("Durée de l'ouverture (s)")]
    public float duration = .55f;
    [Tooltip("Clé nécessaire (vide = pas de serrure)")]
    public string requiredKeyId;
    public string lockedMessage = "C'est fermé à clé.";
    [Tooltip("Bruit qui attire le monstre (rayon en m)")]
    public float noiseRadius = 5f;
    [Tooltip("Objets rangés dedans : point de dépôt, dans le repère de storeIn (la pièce elle-même pour un tiroir, le meuble pour une porte)")]
    public Vector3 storeLocalPoint;
    public Transform storeIn;
    public bool canStore = true;
    [Tooltip("Tôle (capot de voiture) : sons de métal au lieu du bois")]
    public bool metal;

    public bool IsOpen { get; private set; }
    public bool HasItem => stored.Count > 0;
    /// <summary>Vrai si cet objet est rangé ici (et pas encore repris).</summary>
    public bool Holds(GameObject item) => stored.Contains(item);
    /// <summary>Objets rangés ici (ceux déjà repris sont détruits ou désactivés).</summary>
    public IReadOnlyList<GameObject> StoredItems => stored;

    private Quaternion closedRot;
    private Vector3 closedPos;
    private float t;   // 0 = fermé, 1 = ouvert
    private readonly List<GameObject> stored = new List<GameObject>();

    /// <summary>Tous les ouvrants de la scène (pour ranger des objets dedans).</summary>
    public static readonly List<Openable> All = new List<Openable>();

    private void Awake()
    {
        closedRot = transform.localRotation;
        closedPos = transform.localPosition;
        All.Add(this);
    }

    private void OnDestroy() => All.Remove(this);

    public string Prompt => IsOpen ? "[E] Fermer" : kind == Kind.Tiroir ? "[E] Ouvrir le tiroir" : "[E] Ouvrir";

    public void Interact(GameObject interactor)
    {
        if (!IsOpen && !string.IsNullOrEmpty(requiredKeyId))
        {
            var ring = interactor != null ? interactor.GetComponent<KeyRing>() : null;
            if (ring == null || !ring.Has(requiredKeyId))
            {
                HUD.Message(lockedMessage, 2.5f);
                SoundManager.Play(Sfx.DoorLocked, transform.position, .8f, 6f, .1f);
                return;
            }
            requiredKeyId = null;   // déverrouillé pour de bon
            SoundManager.Play(Sfx.Unlock, transform.position, .7f, 8f);
        }
        IsOpen = !IsOpen;
        Sfx s = kind == Kind.Tiroir ? Sfx.DrawerSlide : metal ? (IsOpen ? Sfx.CarTrunk : Sfx.CarTrunkClose) : IsOpen ? Sfx.CupboardOpen : Sfx.CupboardClose;
        SoundManager.Play(s, transform.position, .8f, 12f, .08f);
        NoiseSystem.MakeNoise(transform.position, noiseRadius, interactor);
    }

    private void Update()
    {
        float target = IsOpen ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;
        t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(.05f, duration));
        Apply(Ease(t, IsOpen));
    }

    /// <summary>Courbe d'ouverture : départ doux, petit dépassement puis retour en butée (bois qui rebondit).</summary>
    public static float Ease(float x, bool opening)
    {
        x = Mathf.Clamp01(x);
        if (!opening) return x * x * (3f - 2f * x);
        float s = 1.2f;   // dépassement d'environ 4 %
        float y = x - 1f;
        return 1f + y * y * ((s + 1f) * y + s);
    }

    private void Apply(float k)
    {
        if (kind == Kind.Tiroir) transform.localPosition = closedPos + slide * k;
        else transform.localRotation = Quaternion.AngleAxis(openAngle * k, axis) * closedRot;
    }

    /// <summary>Range un objet dans ce meuble : il suit la pièce mobile, sans physique tant qu'on ne l'a pas pris.</summary>
    public void Store(GameObject item)
    {
        if (item == null) return;
        foreach (var rb in item.GetComponentsInChildren<Rigidbody>()) { rb.isKinematic = true; rb.useGravity = false; }
        Transform holder = storeIn != null ? storeIn : transform;
        item.transform.SetParent(holder, true);
        item.transform.position = holder.TransformPoint(storeLocalPoint);
        // posé à plat sur le fond (le pivot des objets n'est pas forcément en bas)
        var rs = item.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            item.transform.position += Vector3.up * (holder.TransformPoint(storeLocalPoint).y - b.min.y + .005f);
        }
        stored.Add(item);
    }
}
