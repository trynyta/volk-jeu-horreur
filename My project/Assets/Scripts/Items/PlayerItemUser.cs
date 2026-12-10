using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Utilise l'objet sélectionné avec le clic gauche.
/// </summary>
[RequireComponent(typeof(Inventory))]
public class PlayerItemUser : MonoBehaviour
{
    [SerializeField] private Flashlight flashlight;
    [SerializeField] private PlayerController player;
    [Tooltip("Point devant la caméra d'où partent les objets lancés")]
    [SerializeField] private Transform throwPoint;
    [Tooltip("Distance max pour passer le collier au loup étourdi (m)")]
    [SerializeField] private float collarReach = 2.5f;
    [SerializeField] private float throwForce = 12f;

    private Inventory inventory;

    private void Awake()
    {
        inventory = GetComponent<Inventory>();
        if (player == null) player = GetComponent<PlayerController>();
        if (flashlight == null) flashlight = GetComponentInChildren<Flashlight>();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !GameInput.Allowed) return;
        if (mouse.leftButton.wasPressedThisFrame) Prepare();
    }

    /// <summary>
    /// Clic du joueur de ce PC : ce qui dépend de sa vue (où poser, où lancer, croix face au monstre)
    /// est décidé ici, puis l'action est rejouée à l'identique sur chaque PC (Use).
    /// </summary>
    private void Prepare()
    {
        ItemData item = inventory.SelectedItem;
        if (item == null) return;
        var a = new NetAction { type = NetAction.Use };
        if (!item.isFake)
            switch (item.type)
            {
                case ItemType.WolfTrap:
                case ItemType.Mine:
                    if (!FindTrapSpot(out a.a)) { HUD.Message("Pas de place pour le poser ici."); return; }
                    a.f = transform.eulerAngles.y;
                    break;
                case ItemType.Distraction:
                    Transform point = throwPoint != null ? throwPoint : transform;
                    a.a = point.position;
                    a.q = point.rotation;
                    break;
                case ItemType.Cross:
                    a.ok = FindCrossTarget() != null;
                    break;
                case ItemType.Collar:
                    a.ok = FindCollarTarget() != null;
                    break;
            }
        NetGame.Act(a);
    }

    /// <summary>Utilise l'objet sélectionné (action rejouée, voir Prepare).</summary>
    public void Use(NetAction a)
    {
        ItemData item = inventory.SelectedItem;
        if (item == null) return;

        if (item.isFake)
        {
            TriggerFake(item);
            return;
        }

        switch (item.type)
        {
            case ItemType.SpeedBoost:
                if (player == null) return;
                player.ApplySpeedBoost(item.value, item.duration);
                HUD.Message("Boost de vitesse !");
                SoundManager.Play2D(Sfx.Drink, 0.6f);
                Consume();
                break;

            case ItemType.Distraction:
                if (Throw(item, a.a, a.q)) Consume();
                break;

            case ItemType.SlowMonster:
                SlowNearbyMonsters(item);
                Consume(); // consommé même si raté : il faut bien choisir son moment
                break;

            case ItemType.Candle:
                // Plus d'allumettes (25/11/2026) : la bougie s'allume au feu de camp du jardin
                HUD.Message("Allume-la au feu de camp du jardin, ou à la vieille chaudière du sous-sol (E devant le feu).");
                break;

            case ItemType.Match:
                HUD.Message("Les allumettes ne servent plus : allume la bougie au feu de camp.");
                break;

            case ItemType.LitCandle:
                HUD.Message("Approche-toi d'une photo posée sur son réceptacle et appuie sur E pour la brûler.");
                break;

            case ItemType.Photo:
                HUD.Message($"Pose-la sur le réceptacle {FamilyPhoto.Of(item.member)} (E).");
                break;

            case ItemType.WolfTrap:
                PlaceTrap(PlacedTrap.Kind.PiegeALoup, item, a.a, a.f);
                HUD.Message("Piège à loup posé.");
                Consume();
                break;

            case ItemType.Mine:
                PlaceTrap(PlacedTrap.Kind.Mine, item, a.a, a.f);
                HUD.Message("Mine posée. Ne marche pas dessus.");
                Consume();
                break;

            case ItemType.Cross:
                UseCross(a.ok);
                break;

            case ItemType.Collar:
                Monster dog = a.ok ? FindCollarTarget(true) : null;
                if (dog == null) { HUD.Message("Il faut d'abord l'étourdir (croix, mine), puis t'approcher pour lui passer le collier.", 4f); break; }
                Consume();
                if (GameManager.Instance != null) GameManager.Instance.CollarEnding(dog);
                break;

            default:
                HUD.Message($"{item.displayName} : rien ne se passe.");
                break;
        }
    }

    private void Consume()
    {
        inventory.RemoveAt(inventory.SelectedIndex);
    }

    [Header("Pièges et croix (étape 7)")]
    [Tooltip("Distance devant le joueur où le piège est posé")]
    [SerializeField] private float placeDistance = 1.2f;
    [Tooltip("Portée de la croix")]
    [SerializeField] private float crossRange = 5f;
    [Tooltip("Angle max entre le regard et le monstre pour la croix")]
    [SerializeField] private float crossAngle = 50f;

    /// <summary>Point au sol devant le joueur où poser un piège / une mine (faux s'il n'y a pas la place).</summary>
    private bool FindTrapSpot(out Vector3 spot)
    {
        spot = default;
        Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 probe = transform.position + fwd * placeDistance + Vector3.up * 1f;
        if (Physics.CheckSphere(probe, .2f, ~0, QueryTriggerInteraction.Ignore) ||
            !Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        spot = hit.point + Vector3.up * .01f;
        return true;
    }

    private static void PlaceTrap(PlacedTrap.Kind kind, ItemData item, Vector3 spot, float yaw)
    {
        PlacedTrap.Create(kind, spot, yaw, item.worldPrefab).item = item;   // l'item revient à qui le désamorce
        SoundManager.Play(Sfx.MetalClank, spot, .6f, 8f);   // piège et mine sont en métal
    }

    /// <summary>Le vrai monstre face à la croix : à portée, devant le regard, sans mur entre les deux.</summary>
    private Monster FindCrossTarget()
    {
        Transform eye = Camera.main != null ? Camera.main.transform : transform;
        foreach (Monster m in Monster.All)
        {
            if (m == null || m.IsDead) continue;
            Vector3 to = m.HeadPosition - eye.position;
            if (to.magnitude > crossRange || Vector3.Angle(eye.forward, to) > crossAngle) continue;
            if (Physics.Raycast(eye.position, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(m.transform)) continue;
            return m;
        }
        return null;
    }

    /// <summary>Vrai loup étourdi, à portée de main (collier). « anyPlayer » : rejoué chez l'autre PC, on fait confiance au clic d'origine.</summary>
    private Monster FindCollarTarget(bool anyPlayer = false)
    {
        foreach (Monster m in Monster.All)
            if (m != null && !m.IsDead && m.IsStunned && (anyPlayer || Vector3.Distance(m.transform.position, transform.position) <= collarReach)) return m;
        return null;
    }

    /// <summary>Croix brandie face au monstre : il est étourdi, la croix brûle (1 utilisation).</summary>
    private void UseCross(bool hit)
    {
        Monster target = null;
        foreach (Monster m in Monster.All) if (m != null && !m.IsDead) { target = m; break; }
        if (!hit || target == null)
        {
            HUD.Message("La croix ne réagit pas... rien à repousser ici.");
            return;
        }
        target.Stun(MonsterProgression.Current.crossStun);
        SoundManager.Play2D(Sfx.AltarDeposit, 1f, 1.4f);
        HUD.Message("La croix s'embrase ! Le monstre est étourdi.", 3f);
        HeldItemView.CrossBurned(gameObject);   // elle brûle dans la main
        Consume();
    }

    private void SlowNearbyMonsters(ItemData item)
    {
        int count = 0;
        foreach (Monster monster in Monster.All)
        {
            if (Vector3.Distance(monster.transform.position, transform.position) > item.range) continue;
            monster.ApplySlow(item.value, item.duration);
            count++;
        }
        HUD.Message(count > 0 ? "Le monstre est ralenti !" : "Rien à portée... gâché.");
        SoundManager.Play2D(Sfx.ItemUse, 0.6f, 0.75f);
    }

    private void TriggerFake(ItemData item)
    {
        NoiseSystem.MakeNoise(transform.position, item.fakeNoiseRadius, gameObject);
        HUD.Message(item.fakeMessage, 3f);
        SoundManager.Play(Sfx.AltarFake, transform.position, 0.9f, 20f);
        Consume();
    }

    private bool Throw(ItemData item, Vector3 position, Quaternion rotation)
    {
        if (item.worldPrefab == null)
        {
            Debug.LogWarning($"Distraction {item.name} sans World Prefab : impossible de la lancer.", item);
            return false;
        }

        GameObject thrown = Instantiate(item.worldPrefab, position, rotation);

        // Un objet lancé ne se ramasse plus : sinon distractions infinies.
        if (thrown.TryGetComponent(out PickupItem pickup)) Destroy(pickup);

        if (!thrown.TryGetComponent(out Rigidbody rb)) rb = thrown.AddComponent<Rigidbody>();
        if (!thrown.TryGetComponent(out NoiseOnImpact noise)) noise = thrown.AddComponent<NoiseOnImpact>();
        noise.Configure(item.value);

        rb.AddForce(rotation * Vector3.forward * throwForce, ForceMode.VelocityChange);
        SoundManager.Play(Sfx.Throw, position, 0.6f, 8f);
        return true;
    }
}
