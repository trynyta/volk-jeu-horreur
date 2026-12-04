using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lampe torche (touche F), autonomie illimitée.
/// </summary>
public class Flashlight : MonoBehaviour
{
    [SerializeField] private Light spotLight;

    [Tooltip("La lampe est allumée au début de la partie")]
    [SerializeField] private bool startOn = true;

    [Header("Son")]
    [Tooltip("Le clic de la lampe fait un tout petit bruit")]
    [SerializeField] private float toggleNoiseRadius = 1f;
    [SerializeField] private AudioSource clickSound;

    private float baseIntensity;
    private bool isOn;
    private float cutTimer;
    private bool relightAfterCut;
    private float dangerTimer;
    private float dangerDip;

    [Header("Signal de danger")]
    [Tooltip("Chance qu'elle vacille quand le vrai monstre est tout près (0 à 1, à chaque petit intervalle)")]
    [SerializeField, Range(0f, 1f)] private float dangerFlickerChance = .45f;

    [Header("Adaptation de près")]
    [Tooltip("En dessous de cette distance (m), la lampe baisse pour ne pas brûler en blanc ce qu'on regarde de près")]
    [SerializeField] private float fullPowerDistance = 2f;
    [Tooltip("Puissance minimale (fraction) quand on colle la lampe à une surface")]
    [SerializeField, Range(.01f, 1f)] private float minCloseFactor = .06f;
    private float closeFactor = 1f;

    public bool IsOn => isOn;
    /// <summary>Lampe coupée de force (piège "Lampe coupée") : impossible de la rallumer.</summary>
    public bool IsCut => cutTimer > 0f;

    private void Awake()
    {
        if (spotLight == null) spotLight = GetComponentInChildren<Light>();
        if (spotLight == null)
        {
            Debug.LogError("Flashlight : aucune Spot Light assignée.", this);
            enabled = false;
            return;
        }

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

        UpdateCloseFactor();
        UpdateDangerFlicker();
    }

    /// <summary>L'éclairement d'un spot croît en 1/d² : à 50 cm il est 16 fois plus fort qu'à 2 m.
    /// On compense comme l'œil s'habitue : même luminosité perçue à toutes les distances sous fullPowerDistance.</summary>
    private void UpdateCloseFactor()
    {
        Transform t = spotLight.transform;
        float target = 1f;
        if (Physics.Raycast(t.position, t.forward, out RaycastHit hit, fullPowerDistance, ~0, QueryTriggerInteraction.Ignore))
            target = Mathf.Max(minCloseFactor, (hit.distance / fullPowerDistance) * (hit.distance / fullPowerDistance));
        closeFactor = Mathf.Lerp(closeFactor, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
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
        spotLight.intensity = baseIntensity * closeFactor * (1f - dangerDip);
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

        SetOn(!isOn);
        NoiseSystem.MakeNoise(transform.position, toggleNoiseRadius, gameObject);
    }

    /// <summary>Allume/éteint la lampe. Servira aussi aux coupures de courant ou au monstre.</summary>
    public void SetOn(bool on)
    {
        isOn = on;
        spotLight.enabled = isOn;
        spotLight.intensity = baseIntensity;
    }
}
