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

    [Header("Pannes aléatoires")]
    [Tooltip("Temps moyen (s) entre deux pannes, selon le nombre de rituels accomplis (0, 1, 2...). Plus de rituels = plus souvent.")]
    [SerializeField] private float[] failureMeanInterval = { 240f, 180f, 140f, 110f, 90f, 75f };
    [Tooltip("Durée d'une panne (s)")]
    [SerializeField] private Vector2 failureDuration = new Vector2(1.5f, 4f);
    [Tooltip("Durée du grésillement avant que la lampe meure")]
    [SerializeField] private float failureStutter = .7f;
    private float failureTimer = -1f;
    private float failureLeft, stutterLeft;

    /// <summary>Dernier rituel : plus de lampe torche du tout (les lumières de la maison n'ont plus de limite).</summary>
    public static bool FinalRitual => RitualManager.Instance != null && RitualManager.Instance.BooksBurned >= RitualManager.Instance.BooksToWin - 1;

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

        if (FinalRitual)
        {
            if (isOn) { SetOn(false); HUD.Message("La lampe est morte. Il ne reste que les lumières de la maison...", 4f); }
            return;
        }

        if (!isOn) return;

        UpdateCloseFactor();
        UpdateDangerFlicker();
        UpdateFailure();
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

    /// <summary>Panne au hasard : la lampe grésille puis s'éteint quelques secondes. Plus fréquent à chaque rituel, sans excès.</summary>
    private void UpdateFailure()
    {
        if (failureTimer < 0f) failureTimer = NextFailure();
        if (failureLeft > 0f)
        {
            if (stutterLeft > 0f)
            {   // grésillement : la lumière hoquette avant de mourir
                stutterLeft -= Time.deltaTime;
                spotLight.intensity *= Mathf.PerlinNoise(Time.time * 25f, 1f) > .45f ? 1f : .05f;
                return;
            }
            failureLeft -= Time.deltaTime;
            spotLight.intensity = 0f;
            if (failureLeft <= 0f)
            {
                SoundManager.Play2D(Sfx.FlashlightClick, .25f, 1.3f);
                failureTimer = NextFailure();
            }
            return;
        }
        failureTimer -= Time.deltaTime;
        if (failureTimer > 0f) return;
        failureLeft = Random.Range(failureDuration.x, failureDuration.y);
        stutterLeft = failureStutter;
    }

    private float NextFailure()
    {
        int n = RitualManager.Instance != null ? RitualManager.Instance.BooksBurned : 0;
        float mean = failureMeanInterval.Length == 0 ? 200f : failureMeanInterval[Mathf.Clamp(n, 0, failureMeanInterval.Length - 1)];
        return Random.Range(mean * .5f, mean * 1.5f);
    }

    /// <summary>En panne en ce moment (lu par le réseau et l'affichage du coéquipier).</summary>
    public bool IsFailing => failureLeft > 0f && stutterLeft <= 0f;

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
        if (FinalRitual)
        {
            HUD.Message("Plus de lampe : allume les lumières de la maison.");
            return;
        }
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
