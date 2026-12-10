using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Réceptacle d'une photo de famille (rituel du miroir, consignes section 7). Un par membre.
/// 1) E avec SA photo dans l'inventaire : la photo est posée (une mauvaise photo est refusée) ;
/// 2) E avec une bougie allumée : la photo brûle (bruit très fort, RitualManager) ;
/// 3) le réceptacle s'ouvre : E pour prendre le morceau de miroir.
/// Placeholder : petit autel en bois avec un couvercle. Créé par SpawnManager.
/// </summary>
public class PhotoReceptacle : MonoBehaviour, IInteractable
{
    private enum Step { Vide, PhotoPosee, Brule, MorceauPret, Termine }

    [SerializeField] private FamilyMember member;

    private Step step;
    private Transform photoVisual;
    private Transform shardVisual;
    private Transform lid;
    private static Inventory playerInventory;
    private Action burnDone;
    private Transform fire;
    private Coroutine burning;

    public FamilyMember Member => member;
    public bool IsDone => step == Step.Termine;
    /// <summary>Photo posée, pas encore brûlée (lu par le robot de test).</summary>
    public bool HasPhoto => step == Step.PhotoPosee;
    /// <summary>Photo brûlée : le morceau de miroir attend d'être pris.</summary>
    public bool ShardReady => step == Step.MorceauPret;
    public bool NeedsPhoto => step == Step.Vide;

    public string Prompt
    {
        get
        {
            Inventory inv = PlayerInv();
            string who = FamilyPhoto.Of(member);
            switch (step)
            {
                case Step.Vide:
                    if (inv != null && FindPhoto(inv, member) >= 0) return $"[E] Poser la photo {who}";
                    if (inv != null && inv.IndexOf(ItemType.Photo) >= 0) return $"Réceptacle {who} : ce n'est pas la bonne photo";
                    return $"Réceptacle {who} : il attend sa photo";
                case Step.PhotoPosee:
                    return RitualManager.Instance != null && RitualManager.Instance.HasLitCandle(inv)
                        ? $"[E] Brûler la photo {who}"
                        : $"Photo {who} posée (il faut une bougie allumée)";
                case Step.MorceauPret:
                    return "[E] Prendre le morceau de miroir";
                default:
                    return string.Empty;
            }
        }
    }

    public void Interact(GameObject interactor)
    {
        Inventory inv = interactor.GetComponent<Inventory>();
        if (inv == null) return;

        switch (step)
        {
            case Step.Vide:
                int slot = FindPhoto(inv, member);
                if (slot >= 0)
                {
                    inv.RemoveAt(slot);
                    step = Step.PhotoPosee;
                    if (photoVisual != null) photoVisual.gameObject.SetActive(true);
                    SoundManager.Play(Sfx.PaperPlace, transform.position + Vector3.up, .5f, 6f);
                    HUD.Message($"Photo {FamilyPhoto.Of(member)} posée. Il faut maintenant la brûler.", 3f);
                }
                else if (inv.IndexOf(ItemType.Photo) >= 0)
                {
                    SoundManager.Play(Sfx.AltarFake, transform.position + Vector3.up, .5f, 8f);
                    HUD.Message($"Le réceptacle refuse cette photo. Il attend celle {FamilyPhoto.Of(member)}.", 3f);
                }
                else
                {
                    HUD.Message($"Il faut la photo {FamilyPhoto.Of(member)}.");
                }
                break;

            case Step.PhotoPosee:
                if (RitualManager.Instance != null) RitualManager.Instance.TryBurnPhoto(this, inv, interactor);
                break;

            case Step.MorceauPret:
                step = Step.Termine;
                if (shardVisual != null) shardVisual.gameObject.SetActive(false);
                if (RitualManager.Instance != null) RitualManager.Instance.TakeShard();
                break;
        }
    }

    private static Inventory PlayerInv()
    {
        if (playerInventory == null && PlayerController.Local != null) playerInventory = PlayerController.Local.GetComponent<Inventory>();
        return playerInventory;
    }

    /// <summary>Case d'inventaire qui contient la photo de ce membre (-1 si aucune).</summary>
    public static int FindPhoto(Inventory inv, FamilyMember m)
    {
        for (int i = 0; i < inv.SlotCount; i++)
        {
            ItemData it = inv.GetItem(i);
            if (it != null && !it.isFake && it.type == ItemType.Photo && it.member == m) return i;
        }
        return -1;
    }

    /// <summary>La photo posée brûle ; onDone est appelé quand elle a fini (le réceptacle s'ouvre).</summary>
    public void Burn(float duration, Action onDone)
    {
        if (step != Step.PhotoPosee) return;
        step = Step.Brule;
        burnDone = onDone;
        burning = StartCoroutine(Burning(duration));
    }

    private IEnumerator Burning(float duration)
    {
        // Flammes placeholder : cube orange émissif + lumière qui vacille
        fire = Part(transform, "Flammes", new Vector3(0f, 1.0f, 0f), new Vector3(.2f, .25f, .25f), new Color(1f, .45f, .1f), false);
        var mat = fire.GetComponent<Renderer>().material;
        if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(4f, 1.5f, .3f)); }
        var light = fire.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, .55f, .2f);
        light.range = 6f;

        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float flick = .7f + Mathf.PerlinNoise(Time.time * 12f, 0f) * .6f;
            fire.localScale = new Vector3(.2f, .25f + .2f * flick, .25f) * (1f - .6f * k);
            light.intensity = 3.45f * flick * (1f - k * .5f);
            yield return null;
        }
        burning = null;
        // Fin du rituel : décidée par l'hôte en coop (même moment, même ordre sur les deux PC)
        if (!Net.IsClient) NetGame.World(new NetAction { type = NetAction.BurnDone, id = NetGame.IdOf(this) });
        else { while (true) yield return null; }   // invité : les flammes restent jusqu'à l'action de l'hôte
    }

    /// <summary>La photo a fini de brûler : le réceptacle s'ouvre et donne le morceau de miroir.</summary>
    public void CompleteBurn()
    {
        if (step != Step.Brule) return;
        if (burning != null) StopCoroutine(burning);
        burning = null;
        if (fire != null) Destroy(fire.gameObject);
        if (photoVisual != null) photoVisual.gameObject.SetActive(false);
        SoundManager.Play(Sfx.ChestOpen, transform.position + Vector3.up, .7f, 12f);
        StartCoroutine(OpenLid());
        if (shardVisual != null) shardVisual.gameObject.SetActive(true);
        step = Step.MorceauPret;
        burnDone?.Invoke();
    }

    // Le couvercle s'ouvre et révèle le morceau de miroir
    private IEnumerator OpenLid()
    {
        for (float t = 0; t < .6f; t += Time.deltaTime)
        {
            if (lid != null) lid.localRotation = Quaternion.Euler(-100f * (t / .6f), 0f, 0f);
            yield return null;
        }
        if (lid != null) lid.localRotation = Quaternion.Euler(-100f, 0f, 0f);
    }

    // ------------------------------------------------------------------ Création (placeholder)

    /// <summary>Crée un réceptacle (formes simples) pour ce membre de la famille.</summary>
    public static PhotoReceptacle Create(FamilyMember m, Vector3 groundPos, float yaw)
    {
        var root = new GameObject("Receptacle_" + m);
        root.transform.SetPositionAndRotation(groundPos, Quaternion.Euler(0f, yaw, 0f));
        var wood = new Color(.22f, .13f, .07f);

        var spawn = SpawnManager.Instance;
        var woodMat = spawn != null ? spawn.WoodMaterial : null;
        var foot = Part(root.transform, "Pied", new Vector3(0f, .4f, 0f), new Vector3(.36f, .8f, .34f), wood, true);
        var top = Part(root.transform, "Plateau", new Vector3(0f, .83f, 0f), new Vector3(.6f, .06f, .5f), wood * .8f, true);
        if (woodMat != null) { foot.GetComponent<Renderer>().sharedMaterial = woodMat; top.GetComponent<Renderer>().sharedMaterial = woodMat; }

        // Coffret à couvercle (charnière à l'arrière)
        var hinge = new GameObject("Charniere").transform;
        hinge.SetParent(root.transform, false);
        hinge.localPosition = new Vector3(0f, .985f, -.22f);
        if (spawn != null && spawn.ReceptacleModel != null)
        {
            var box = SpawnManager.PlaceModel(spawn.ReceptacleModel, root.transform, new Vector3(0f, .86f, -.12f));
            var modelLid = box.Find("couvercle");
            if (modelLid != null) { hinge.position = modelLid.position; modelLid.SetParent(hinge, true); }
        }
        else
        {
            Part(root.transform, "Coffret", new Vector3(0f, .92f, -.12f), new Vector3(.3f, .12f, .2f), wood * .6f, false);
            Part(hinge, "Couvercle", new Vector3(0f, 0f, .1f), new Vector3(.3f, .02f, .2f), wood * .5f, false);
        }

        // Photo posée (cachée tant qu'elle n'est pas posée)
        var photoModel = spawn != null ? spawn.PhotoModel(m) : null;
        var photo = photoModel != null ? SpawnManager.PlaceModel(photoModel, root.transform, new Vector3(0f, .86f, .12f))
            : Part(root.transform, "PhotoPosee", new Vector3(0f, .875f, .12f), new Vector3(.17f, .01f, .22f), new Color(.62f, .5f, .33f), false);
        photo.gameObject.SetActive(false);

        // Morceau de miroir (caché tant que la photo n'a pas brûlé)
        Transform shard;
        if (spawn != null && spawn.ShardModel != null) shard = SpawnManager.PlaceModel(spawn.ShardModel, root.transform, new Vector3(0f, .96f, -.12f));
        else
        {
            shard = Part(root.transform, "MorceauDeMiroir", new Vector3(0f, .96f, -.12f), new Vector3(.12f, .01f, .16f), new Color(.75f, .82f, .9f), false);
            var sm = shard.GetComponent<Renderer>().material;
            if (sm.HasProperty("_Metallic")) sm.SetFloat("_Metallic", 1f);
            if (sm.HasProperty("_Smoothness")) sm.SetFloat("_Smoothness", .95f);
            if (sm.HasProperty("_EmissionColor")) { sm.EnableKeyword("_EMISSION"); sm.SetColor("_EmissionColor", new Color(.25f, .3f, .35f)); }
        }
        shard.gameObject.SetActive(false);

        // Zone de visée (toute la hauteur)
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, .55f, 0f);
        col.size = new Vector3(.6f, 1.1f, .5f);

        var r = root.AddComponent<PhotoReceptacle>();
        r.member = m;
        r.photoVisual = photo;
        r.shardVisual = shard;
        r.lid = hinge;
        return r;
    }

    private static Transform Part(Transform parent, string name, Vector3 localPos, Vector3 scale, Color color, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!solid) Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(color.r, color.g, color.b, 1f));
        return go.transform;
    }
}
