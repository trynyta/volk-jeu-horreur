using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lampe torche (touche F) avec batterie qui se vide et grésille quand elle est faible.
/// </summary>
public class Flashlight : MonoBehaviour
{
    [SerializeField] private Light spotLight;

    [Header("Batterie (en secondes d'éclairage)")]
    [Tooltip("Autonomie totale : 5 min (consignes section 4)")]
    [SerializeField] private float maxBattery = 300f;
    [SerializeField] private float startBattery = 300f;
    [Tooltip("La lampe est allumée au début de la partie")]
    [SerializeField] private bool startOn = true;
    [Tooltip("En dessous de ce pourcentage, la lampe grésille")]
    [SerializeField, Range(0f, 1f)] private float lowBatteryThreshold = 0.2f;

    [Header("Puissance (consigne 25/11/2026)")]
    [Tooltip("Multiplie l'autonomie réglée ci-dessus (x2 = 10 min)")]
    [SerializeField] private float batteryMultiplier = 2f;
    [Tooltip("Multiplie l'intensité de la Spot Light")]
    [SerializeField] private float intensityMultiplier = 2f;
    [Tooltip("Multiplie la portée de la Spot Light")]
    [SerializeField] private float rangeMultiplier = 1.8f;

    [Header("Son")]
    [Tooltip("Le clic de la lampe fait un tout petit bruit")]
    [SerializeField] private float toggleNoiseRadius = 1f;
    [SerializeField] private AudioSource clickSound;

    private float battery;
    private float baseIntensity;
    private bool isOn;
    private float flickerTimer;
    private float cutTimer;
    private bool relightAfterCut;
    private float flickerIntensity;
    private float dangerTimer;
    private float dangerDip;

    [Header("Signal de danger")]
    [Tooltip("Chance qu'elle vacille quand le vrai monstre est tout près (0 à 1, à chaque petit intervalle)")]
    [SerializeField, Range(0f, 1f)] private float dangerFlickerChance = .45f;

    public bool IsOn => isOn;
    /// <summary>Lampe coupée de force (piège "Lampe coupée") : impossible de la rallumer.</summary>
    public bool IsCut => cutTimer > 0f;
    public bool IsEmpty => battery <= 0f;
    public float Battery01 => maxBattery > 0f ? battery / maxBattery : 0f;

    private void Awake()
    {
        if (spotLight == null) spotLight = GetComponentInChildren<Light>();
        if (spotLight == null)
        {
            Debug.LogError("Flashlight : aucune Spot Light assignée.", this);
            enabled = false;
            return;
        }

        // Consigne 25/11/2026 : autonomie doublée, éclaire plus fort et plus loin.
        maxBattery *= batteryMultiplier;
        startBattery *= batteryMultiplier;
        spotLight.intensity *= intensityMultiplier;
        spotLight.range *= rangeMultiplier;
        spotLight.spotAngle = Mathf.Min(spotLight.spotAngle * 1.15f, 80f);

        battery = Mathf.Clamp(startBattery, 0f, maxBattery);
        baseIntensity = spotLight.intensity;
        SetOn(startOn);
    }

    private void Update()
    {
        if (cutTimer > 0f)
        {
            cutTimer -= Time.deltaTime;
            if (cutTimer <= 0f && relightAfterCut) { relightAfterCut = false; SetOn(true); }
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.fKey.wasPressedThisFrame && GameInput.Allowed) Toggle();

        if (!isOn) return;

        battery -= Time.deltaTime;
        if (battery <= 0f)
        {
            battery = 0f;
            SetOn(false);
            HUD.Message("La lampe s'est éteinte...");
            return;
        }

        UpdateFlicker();
        UpdateDangerFlicker();
    }

    /// <summary>Signal de danger : la lampe vacille quand le VRAI monstre approche (pas les clones).</summary>
    private void UpdateDangerFlicker()
    {
        float p = DangerSense.Proximity01(transform.position);
        if (p <= 0f) dangerDip = 0f;
        else
        {
            dangerTimer -= Time.deltaTime;
            if (dangerTimer <= 0f)
            {
                dangerTimer = Random.Range(.04f, .25f);
                dangerDip = Random.value < dangerFlickerChance * p ? Random.Range(.5f, .95f) : 0f;
            }
        }
        spotLight.intensity = flickerIntensity * (1f - dangerDip);
    }

    /// <summary>Vrai pendant un vacillement causé par le monstre. Lu par les tests.</summary>
    public bool IsDangerFlickering => dangerDip > 0f;

    /// <summary>Coupe la lampe pendant 'seconds' secondes (elle se rallume ensuite si elle était allumée).</summary>
    public void Cut(float seconds)
    {
        if (cutTimer <= 0f) relightAfterCut = isOn;
        cutTimer = Mathf.Max(cutTimer, seconds);
        SetOn(false);
    }

    public void Toggle()
    {
        if (IsCut)
        {
            HUD.Message("La lampe ne répond plus...");
            return;
        }

        if (clickSound != null) clickSound.Play();
        else SoundManager.Play2D(Sfx.FlashlightClick, 0.5f, Random.Range(0.95f, 1.05f));

        if (!isOn && IsEmpty)
        {
            HUD.Message("La batterie est vide.");
            return;
        }

        SetOn(!isOn);
        NoiseSystem.MakeNoise(transform.position, toggleNoiseRadius, gameObject);
    }

    /// <summary>Allume/éteint la lampe. Servira aussi aux coupures de courant ou au monstre.</summary>
    public void SetOn(bool on)
    {
        isOn = on && !IsEmpty;
        spotLight.enabled = isOn;
        spotLight.intensity = baseIntensity;
        flickerIntensity = baseIntensity;
    }

    public void AddBattery(float seconds)
    {
        battery = Mathf.Min(maxBattery, battery + seconds);
    }

    public void DrainBattery(float seconds)
    {
        battery = Mathf.Max(0f, battery - seconds);
        if (IsEmpty) SetOn(false);
    }

    private void UpdateFlicker()
    {
        if (Battery01 > lowBatteryThreshold)
        {
            flickerIntensity = baseIntensity;
            return;
        }

        flickerTimer -= Time.deltaTime;
        if (flickerTimer > 0f) return;

        // t va de 1 (début du niveau faible) à 0 (batterie vide) : plus c'est bas, plus ça grésille.
        float t = lowBatteryThreshold > 0f ? Battery01 / lowBatteryThreshold : 0f;
        flickerTimer = Random.Range(0.05f, 0.1f + 0.4f * t);

        bool blackout = Random.value > 0.6f + 0.35f * t;
        flickerIntensity = blackout
            ? 0f
            : baseIntensity * Random.Range(0.4f + 0.3f * t, 1f) * Mathf.Lerp(0.5f, 1f, t);
    }
}
