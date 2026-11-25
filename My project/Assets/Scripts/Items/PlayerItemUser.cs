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
        if (mouse.leftButton.wasPressedThisFrame) UseSelected();
    }

    private void UseSelected()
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
            case ItemType.Battery:
                if (flashlight == null) return;
                flashlight.AddBattery(item.value);
                HUD.Message("Batterie rechargée");
                SoundManager.Play2D(Sfx.ItemUse, 0.6f);
                Consume();
                break;

            case ItemType.SpeedBoost:
                if (player == null) return;
                player.ApplySpeedBoost(item.value, item.duration);
                HUD.Message("Boost de vitesse !");
                SoundManager.Play2D(Sfx.ItemUse, 0.6f, 1.25f);
                Consume();
                break;

            case ItemType.Distraction:
                if (Throw(item)) Consume();
                break;

            case ItemType.SlowMonster:
                SlowNearbyMonsters(item);
                Consume(); // consommé même si raté : il faut bien choisir son moment
                break;

            case ItemType.Match:
            case ItemType.Candle:
                // Allumette + bougie (dans l'inventaire) → bougie allumée (rituel, étape 5)
                if (RitualManager.Instance != null) RitualManager.Instance.TryLightCandle(inventory, gameObject);
                break;

            case ItemType.LitCandle:
                HUD.Message("Approche-toi d'une photo posée sur son réceptacle et appuie sur E pour la brûler.");
                break;

            case ItemType.Photo:
                HUD.Message($"Pose-la sur le réceptacle {FamilyPhoto.Of(item.member)} (E).");
                break;

            case ItemType.WolfTrap:
                if (PlaceTrap(PlacedTrap.Kind.PiegeALoup)) { HUD.Message("Piège à loup posé."); Consume(); }
                break;

            case ItemType.Mine:
                if (PlaceTrap(PlacedTrap.Kind.Mine)) { HUD.Message("Mine posée. Ne marche pas dessus."); Consume(); }
                break;

            case ItemType.Cross:
                UseCross();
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

    /// <summary>Pose un piège / une mine au sol devant le joueur.</summary>
    private bool PlaceTrap(PlacedTrap.Kind kind)
    {
        Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 probe = transform.position + fwd * placeDistance + Vector3.up * 1f;
        if (Physics.CheckSphere(probe, .2f, ~0, QueryTriggerInteraction.Ignore) ||
            !Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            HUD.Message("Pas de place pour le poser ici.");
            return false;
        }
        PlacedTrap.Create(kind, hit.point + Vector3.up * .01f, transform.eulerAngles.y);
        SoundManager.Play(Sfx.Drop, hit.point, .6f, 8f);
        return true;
    }

    /// <summary>Croix brandie face au monstre : il est étourdi, la croix brûle (1 utilisation).</summary>
    private void UseCross()
    {
        Transform eye = Camera.main != null ? Camera.main.transform : transform;
        foreach (Monster m in Monster.All)
        {
            if (m == null || m.IsDead) continue;
            Vector3 to = m.HeadPosition - eye.position;
            if (to.magnitude > crossRange || Vector3.Angle(eye.forward, to) > crossAngle) continue;
            if (Physics.Raycast(eye.position, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(m.transform)) continue;

            m.Stun(MonsterProgression.Current.crossStun);
            SoundManager.Play2D(Sfx.AltarDeposit, 1f, 1.4f);
            HUD.Message("La croix s'embrase ! Le monstre est étourdi.", 3f);
            Consume();
            return;
        }
        HUD.Message("La croix ne réagit pas... rien à repousser ici.");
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

    private bool Throw(ItemData item)
    {
        if (item.worldPrefab == null)
        {
            Debug.LogWarning($"Distraction {item.name} sans World Prefab : impossible de la lancer.", item);
            return false;
        }

        Transform point = throwPoint != null ? throwPoint : transform;
        GameObject thrown = Instantiate(item.worldPrefab, point.position, point.rotation);

        // Un objet lancé ne se ramasse plus : sinon distractions infinies.
        if (thrown.TryGetComponent(out PickupItem pickup)) Destroy(pickup);

        if (!thrown.TryGetComponent(out Rigidbody rb)) rb = thrown.AddComponent<Rigidbody>();
        if (!thrown.TryGetComponent(out NoiseOnImpact noise)) noise = thrown.AddComponent<NoiseOnImpact>();
        noise.Configure(item.value);

        rb.AddForce(point.forward * throwForce, ForceMode.VelocityChange);
        SoundManager.Play(Sfx.Throw, point.position, 0.6f, 8f);
        return true;
    }
}
