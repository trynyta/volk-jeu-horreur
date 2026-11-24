using System;
using System.Collections;
using UnityEngine;

public enum ChestTrap
{
    None,
    Alarm,        // cri strident : le monstre arrive
    BatteryDrain, // vide une partie de la lampe
    Stun,         // morsure : le joueur est très ralenti quelques secondes
    // Pièges malveillants des consignes (section 6)
    LampeCoupee,  // plus de lampe torche pendant 10 s
    JambesLourdes,// impossible de courir pendant 10 s
    ChauvesSouris // gros screamer : son fort + chauves-souris face caméra
}

[Serializable]
public class LootEntry
{
    public ItemData item;
    [Min(0f)] public float weight = 1f;
}

/// <summary>
/// Coffre : maintenir E pour l'ouvrir. L'ouverture fait du bruit.
/// Il peut contenir un objet, être vide, ou être piégé (tiré au hasard à chaque partie).
/// </summary>
public class Chest : MonoBehaviour, IHoldInteractable
{
    [Header("Ouverture")]
    [SerializeField] private float openDuration = 1.5f;
    [Tooltip("Petit grincement quand on commence à ouvrir")]
    [SerializeField] private float startNoiseRadius = 3f;
    [Tooltip("Bruit quand le coffre s'ouvre")]
    [SerializeField] private float openNoiseRadius = 8f;
    [Tooltip("Le couvercle (pivot sur la charnière)")]
    [SerializeField] private Transform lid;
    [SerializeField] private Vector3 lidOpenRotation = new Vector3(-100f, 0f, 0f);
    [SerializeField] private AudioSource creakSound;
    [SerializeField] private AudioClip openClip;

    [Header("Contenu (tiré au hasard)")]
    [SerializeField] private LootEntry[] lootTable;
    [Tooltip("Consignes : un coffre contient un item OU un piège, jamais vide → 0")]
    [SerializeField, Range(0f, 1f)] private float emptyChance = 0f;
    [Tooltip("Où l'objet apparaît (au-dessus du coffre)")]
    [SerializeField] private Transform spawnPoint;

    [Header("Piège (tiré au hasard)")]
    [Tooltip("Proportion de coffres piégés (consignes : 20 %)")]
    [SerializeField, Range(0f, 1f)] private float trapChance = 0.2f;
    [SerializeField] private ChestTrap[] possibleTraps = { ChestTrap.LampeCoupee, ChestTrap.JambesLourdes, ChestTrap.ChauvesSouris };
    [SerializeField] private float lampCutDuration = 10f;
    [SerializeField] private float heavyLegsDuration = 10f;
    [Tooltip("Indice visible si le coffre est piégé (griffures, bougie rouge...). Activé seulement s'il est piégé.")]
    [SerializeField] private GameObject trapTell;
    [SerializeField] private float alarmNoiseRadius = 35f;
    [SerializeField] private AudioClip alarmClip;
    [Tooltip("Secondes de batterie perdues")]
    [SerializeField] private float batteryDrainAmount = 45f;
    [SerializeField] private float stunDuration = 2.5f;

    [Header("Debug (lecture seule)")]
    [SerializeField] private ItemData loot;
    [SerializeField] private ChestTrap trap;

    private bool opened;
    private bool configured;
    private bool lootLocked;

    public bool IsOpened => opened;
    public ChestTrap Trap => trap;
    public ItemData Loot => loot;
    public bool IsInRoom { get; private set; }

    public string Prompt => opened ? string.Empty : "[Maintenir E] Ouvrir le coffre";
    public float HoldDuration => opened ? 0f : openDuration;

    private void Awake()
    {
        // Sans son assigné, on utilise le grincement synthétisé.
        if (creakSound == null) creakSound = SoundManager.CreateLoop(Sfx.ChestCreak, gameObject, 0.7f, true, 15f);
    }

    private void Start()
    {
        if (!configured)
        {
            // Piégé = piège à la place de l'objet (consignes : item OU piège)
            trap = UnityEngine.Random.value < trapChance ? RandomUtil.Pick(possibleTraps) : ChestTrap.None;
            if (!lootLocked) loot = trap != ChestTrap.None || UnityEngine.Random.value < emptyChance ? null : RollLoot();
        }
        UpdateTell();
    }

    /// <summary>Utilisé par ChestRoom : impose le contenu et le piège.</summary>
    public void Configure(ItemData newLoot, ChestTrap newTrap, bool inRoom)
    {
        loot = newLoot;
        trap = newTrap;
        IsInRoom = inRoom;
        configured = true;
        UpdateTell();
    }

    /// <summary>Utilisé par ItemSpawner : met un objet dedans sans changer le piège.</summary>
    public void SetLoot(ItemData newLoot)
    {
        loot = newLoot;
        lootLocked = true;
    }

    private ItemData RollLoot()
    {
        if (lootTable == null || lootTable.Length == 0) return null;

        float total = 0f;
        foreach (LootEntry entry in lootTable) total += entry.weight;
        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;
        foreach (LootEntry entry in lootTable)
        {
            roll -= entry.weight;
            if (roll <= 0f) return entry.item;
        }
        return lootTable[lootTable.Length - 1].item;
    }

    private void UpdateTell()
    {
        if (trapTell != null) trapTell.SetActive(trap != ChestTrap.None);
    }

    public void OnHoldStart(GameObject interactor)
    {
        if (creakSound != null) creakSound.Play();
        NoiseSystem.MakeNoise(transform.position, startNoiseRadius, gameObject);
    }

    public void OnHoldCancel(GameObject interactor)
    {
        if (creakSound != null) creakSound.Stop();
    }

    public void Interact(GameObject interactor)
    {
        if (opened) return;
        opened = true;

        if (creakSound != null) creakSound.Stop();
        if (creakSound != null && openClip != null) creakSound.PlayOneShot(openClip);
        else SoundManager.Play(Sfx.ChestOpen, transform.position, 0.9f, 20f);
        NoiseSystem.MakeNoise(transform.position, openNoiseRadius, gameObject);
        if (lid != null) StartCoroutine(OpenLid());

        if (loot != null)
        {
            Transform point = spawnPoint != null ? spawnPoint : transform;
            RandomUtil.SpawnItem(loot, point.position, point.rotation);
        }
        else if (trap == ChestTrap.None)
        {
            HUD.Message("Vide.");
        }

        TriggerTrap(interactor);
    }

    private void TriggerTrap(GameObject interactor)
    {
        switch (trap)
        {
            case ChestTrap.Alarm:
                if (creakSound != null && alarmClip != null) creakSound.PlayOneShot(alarmClip);
                else SoundManager.Play(Sfx.TrapAlarm, transform.position, 1f, 60f, 0f);
                NoiseSystem.MakeNoise(transform.position, alarmNoiseRadius, gameObject);
                HUD.Message("Un cri strident résonne dans toute la maison !", 3f);
                break;

            case ChestTrap.BatteryDrain:
                Flashlight flashlight = interactor.GetComponentInChildren<Flashlight>();
                if (flashlight != null) flashlight.DrainBattery(batteryDrainAmount);
                SoundManager.Play2D(Sfx.TrapDrain, 0.9f);
                HUD.Message("Un souffle glacé... ta lampe faiblit.", 3f);
                break;

            case ChestTrap.Stun:
                if (interactor.TryGetComponent(out PlayerController player)) player.ApplySlow(0.25f, stunDuration);
                SoundManager.Play2D(Sfx.TrapBite, 1f);
                NoiseSystem.MakeNoise(transform.position, openNoiseRadius * 1.5f, gameObject);
                HUD.Message("Quelque chose t'a mordu la main !", 3f);
                break;

            case ChestTrap.LampeCoupee:
                Flashlight lamp = interactor.GetComponentInChildren<Flashlight>();
                if (lamp != null) lamp.Cut(lampCutDuration);
                SoundManager.Play2D(Sfx.TrapDrain, 0.9f);
                HUD.Message("Ta lampe s'éteint d'un coup...", 3f);
                break;

            case ChestTrap.JambesLourdes:
                if (interactor.TryGetComponent(out PlayerController legs)) legs.BlockRun(heavyLegsDuration);
                SoundManager.Play2D(Sfx.TrapDrain, 0.8f, 0.7f);
                HUD.Message("Tes jambes deviennent lourdes...", 3f);
                break;

            case ChestTrap.ChauvesSouris:
                BatSwarm.Spawn(transform.position + Vector3.up * .5f);
                HUD.Message(string.Empty);
                break;
        }
    }

    private IEnumerator OpenLid()
    {
        Quaternion start = lid.localRotation;
        Quaternion end = start * Quaternion.Euler(lidOpenRotation);
        const float duration = 0.4f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            lid.localRotation = Quaternion.Slerp(start, end, t / duration);
            yield return null;
        }
        lid.localRotation = end;
    }
}
