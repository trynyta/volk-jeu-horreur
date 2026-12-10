using System.Collections;
using UnityEngine;

/// <summary>
/// Piège à loup ou mine posé au sol par le joueur (consignes section 5).
/// - Piège à loup : ralentit le monstre (-50 % par défaut) ; si le joueur marche dessus : bloqué 5 s.
/// - Mine : étourdit le monstre (explosion) ; si le joueur marche dessus : plus de course pendant 20 s.
/// Durées selon le nombre de livres brûlés (MonsterProgression). Un seul déclenchement.
/// </summary>
public class PlacedTrap : MonoBehaviour, IHoldInteractable
{
    public enum Kind { PiegeALoup, Mine }

    public Kind kind;
    [SerializeField] private float armDelay = 1.5f;
    [SerializeField] private float monsterRadius = .8f;
    [SerializeField] private float playerRadius = .45f;
    [SerializeField] private float playerTrapDuration = 5f;
    [SerializeField] private float playerMineNoRun = 20f;
    [SerializeField] private float explosionNoise = 30f;
    [SerializeField] private float snapNoise = 10f;
    [Tooltip("Désamorcer (09/12/2026) : maintenir E, de près")]
    [SerializeField] private float disarmDuration = 5f;
    [SerializeField] private float disarmReach = 1.8f;

    /// <summary>Item rendu à qui désamorce le piège (il peut le reposer).</summary>
    public ItemData item;

    private float armTimer;
    private bool triggered;
    private bool sent;   // coop : déclenchement envoyé, en attente de l'action
    private Transform jawL, jawR;
    private Light blink;

    public bool Triggered => triggered;

    /// <summary>Dernier piège / mine posé (utilisé par le test automatique).</summary>
    public static PlacedTrap LastCreated { get; private set; }

    /// <summary>Crée le piège à la position donnée : modèle de l'item ("Modele" de son prefab), sinon formes simples.</summary>
    public static PlacedTrap Create(Kind kind, Vector3 pos, float yaw, GameObject itemPrefab = null)
    {
        var root = new GameObject(kind == Kind.Mine ? "Mine_Posee" : "PiegeALoup_Pose");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var t = root.AddComponent<PlacedTrap>();
        t.kind = kind;
        if (!t.BuildModel(itemPrefab)) t.BuildVisual();
        // visable pour le désamorcer (trigger : on marche dessus sans buter)
        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true; box.center = new Vector3(0, .08f, 0); box.size = new Vector3(.5f, .16f, .5f);
        LastCreated = t;
        return t;
    }

    // Modèle Blender de l'item, posé à plat sur le sol (mâchoires ouvertes, pas d'animation de fermeture)
    private bool BuildModel(GameObject itemPrefab)
    {
        var src = itemPrefab != null ? itemPrefab.transform.Find("Modele") : null;
        if (src == null) return false;
        var m = Instantiate(src.gameObject, transform);
        m.transform.localPosition = Vector3.zero;
        m.transform.localRotation = Quaternion.identity;
        m.transform.localScale = Vector3.one;
        foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
        var rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        m.transform.position += Vector3.up * (transform.position.y - b.min.y);
        if (kind == Kind.Mine)
        {
            blink = new GameObject("Voyant").AddComponent<Light>();
            blink.transform.SetParent(transform, false);
            blink.transform.position = new Vector3(b.center.x, transform.position.y + b.size.y + .05f, b.center.z);
            blink.type = LightType.Point; blink.color = Color.red; blink.range = 1.2f; blink.intensity = .8f;
        }
        return true;
    }

    private void BuildVisual()
    {
        if (kind == Kind.PiegeALoup)
        {
            Part(PrimitiveType.Cylinder, "Base", new Vector3(0, .01f, 0), new Vector3(.45f, .01f, .45f), new Color(.35f, .35f, .38f));
            jawL = Part(PrimitiveType.Cube, "MachoireG", new Vector3(-.12f, .06f, 0), new Vector3(.03f, .1f, .4f), new Color(.5f, .5f, .55f)).transform;
            jawR = Part(PrimitiveType.Cube, "MachoireD", new Vector3(.12f, .06f, 0), new Vector3(.03f, .1f, .4f), new Color(.5f, .5f, .55f)).transform;
            jawL.localRotation = Quaternion.Euler(0, 0, 50f);
            jawR.localRotation = Quaternion.Euler(0, 0, -50f);
        }
        else
        {
            Part(PrimitiveType.Cylinder, "Disque", new Vector3(0, .025f, 0), new Vector3(.32f, .025f, .32f), new Color(.25f, .28f, .18f));
            var led = Part(PrimitiveType.Sphere, "Voyant", new Vector3(0, .06f, 0), Vector3.one * .04f, new Color(1f, .1f, .1f));
            blink = led.AddComponent<Light>();
            blink.type = LightType.Point; blink.color = Color.red; blink.range = 1.2f; blink.intensity = .8f;
        }
    }

    private GameObject Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material = RandomUtil.Lit(color);
        return go;
    }

    // ------------------------------------------------------------------ Désamorçage (E maintenu)

    public float HoldDuration => disarmDuration;

    public string Prompt
    {
        get
        {
            var p = PlayerController.Local;
            if (triggered || item == null || p == null || Flat(p.transform.position - transform.position) > disarmReach) return string.Empty;
            return kind == Kind.Mine ? "[E maintenu] Désamorcer la mine" : "[E maintenu] Désarmer le piège";
        }
    }

    public void OnHoldStart(GameObject interactor) => SoundManager.Play(Sfx.TrapDisarm, transform.position, .5f, 4f, .1f);
    public void OnHoldCancel(GameObject interactor) { }

    /// <summary>Désamorcé : l'item retourne dans l'inventaire (refusé s'il est plein).</summary>
    public void Interact(GameObject interactor)
    {
        if (triggered || item == null || interactor == null || !interactor.TryGetComponent(out Inventory inv)) return;
        if (!inv.TryAdd(item)) { HUD.Message("Inventaire plein : lâche un objet avec G"); return; }
        triggered = true;
        SoundManager.Play(Sfx.TrapDisarm, transform.position, .8f, 6f);
        HUD.Message(kind == Kind.Mine ? "Mine désamorcée" : "Piège désarmé");
        Destroy(gameObject);
    }

    private void Update()
    {
        if (triggered) return;
        if (blink != null) blink.enabled = Mathf.Repeat(Time.time, 1f) < .15f;
        armTimer += Time.deltaTime;
        if (armTimer < armDelay) return;

        if (sent) return;
        // Le monstre : vu par l'hôte seulement (coop). Le joueur : chaque PC vérifie le sien.
        if (!Net.IsClient)
            foreach (Monster m in Monster.All)
            {
                if (m == null || m.IsDead) continue;
                if (Flat(m.transform.position - transform.position) <= monsterRadius)
                {
                    sent = true;
                    NetGame.World(new NetAction { type = NetAction.TrapMonster, id = NetGame.IdOf(this) });
                    return;
                }
            }

        var player = PlayerRef();
        if (player != null && !PlayerHiding.IsHidden && !player.Untargetable && Flat(player.transform.position - transform.position) <= playerRadius
            && Mathf.Abs(player.transform.position.y - transform.position.y) < 1f)
        {
            sent = true;
            NetGame.Act(new NetAction { type = NetAction.TrapStep, id = NetGame.IdOf(this) });
        }
    }

    /// <summary>Action rejouée : le monstre marche dessus.</summary>
    public void NetTriggerMonster()
    {
        var m = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        if (triggered || m == null) return;
        TriggerOnMonster(m);
    }

    /// <summary>Action rejouée : ce joueur marche dessus.</summary>
    public void NetTriggerPlayer(PlayerController p)
    {
        if (triggered || p == null) return;
        TriggerOnPlayer(p);
    }

    private static PlayerController cachedPlayer;
    private static PlayerController PlayerRef()
    {
        if (cachedPlayer == null) cachedPlayer = PlayerController.Local;
        return cachedPlayer;
    }

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    private void TriggerOnMonster(Monster m)
    {
        triggered = true;
        var level = MonsterProgression.Current;
        if (kind == Kind.PiegeALoup)
        {
            float factor = MonsterProgression.Active != null ? MonsterProgression.Active.trapSlowFactor : .5f;
            m.ApplySlow(factor, level.mineStunAndTrapSlow);
            Snap();
            HUD.Message("Un claquement de métal... il est pris au piège !", 2.5f);
        }
        else
        {
            m.Stun(level.mineStunAndTrapSlow);
            Explode();
        }
        Destroy(gameObject, 1.5f);
    }

    private void TriggerOnPlayer(PlayerController p)
    {
        triggered = true;
        if (kind == Kind.PiegeALoup)
        {
            Snap();
            StartCoroutine(HoldPlayer(p));
        }
        else
        {
            Explode();
            p.BlockRun(playerMineNoRun);
            HUD.Message("L'explosion t'a sonné : impossible de courir pendant un moment.", 3f);
            Destroy(gameObject, 1.5f);
        }
    }

    private IEnumerator HoldPlayer(PlayerController p)
    {
        p.CanMove = false;
        p.Rooted = true;   // bloqué sur place, mais la caméra reste libre
        HUD.Message($"Ta jambe est prise dans le piège ! ({playerTrapDuration:0} s pour l'ouvrir)", playerTrapDuration);
        yield return new WaitForSeconds(playerTrapDuration);
        p.Rooted = false;
        if (GameManager.Instance == null || !GameManager.Instance.IsGameOver) p.CanMove = true;
        Destroy(gameObject);
    }

    private void Snap()
    {
        if (jawL != null) jawL.localRotation = Quaternion.Euler(0, 0, 5f);
        if (jawR != null) jawR.localRotation = Quaternion.Euler(0, 0, -5f);
        SoundManager.Play(Sfx.TrapBite, transform.position, 1f, 20f);
        NoiseSystem.MakeNoise(transform.position, snapNoise, gameObject);
    }

    private void Explode()
    {
        SoundManager.Play(Sfx.Explosion, transform.position, 1f, 50f, 0f);
        NoiseSystem.MakeNoise(transform.position, explosionNoise, gameObject);
        foreach (Transform c in transform) c.gameObject.SetActive(false);
        var flash = new GameObject("Explosion").AddComponent<Light>();
        flash.transform.position = transform.position + Vector3.up * .5f;
        flash.type = LightType.Point; flash.color = new Color(1f, .6f, .2f); flash.range = 10f; flash.intensity = 8f;
        Destroy(flash.gameObject, .25f);
    }
}
