using UnityEngine;

/// <summary>
/// Compteur électrique du sous-sol (consignes 10 bis, 09/12/2026).
/// Quand trop de lumières sont allumées en même temps (5 par défaut), le compteur saute : toute la maison s'éteint
/// et les interrupteurs ne répondent plus. Il faut descendre au sous-sol et relever le levier (E),
/// puis rallumer les pièces une par une. Pendant le dernier rituel, il n'y a plus de limite.
/// </summary>
public class FuseBox : MonoBehaviour, IInteractable
{
    public static FuseBox Instance { get; private set; }

    [Tooltip("Nombre de lumières allumées en même temps qui fait sauter le compteur")]
    [SerializeField] private int maxLightsOn = 5;
    [Tooltip("Levier du disjoncteur (tourne quand il saute / quand on le relève)")]
    [SerializeField] private Transform lever;
    [SerializeField] private float leverOnAngle = 0f, leverOffAngle = 70f;
    [SerializeField] private float resetNoiseRadius = 6f;

    /// <summary>Le compteur a sauté : plus de courant tant qu'on ne l'a pas réarmé.</summary>
    public static bool Tripped { get; private set; }
    public static int MaxLightsOn => Instance != null ? Instance.maxLightsOn : 5;

    private Light lamp;
    private float leverAngle;
    private Quaternion leverBase;

    private void Awake()
    {
        Instance = this;
        Tripped = false;
        if (lever == null) lever = transform.Find("Levier");
        if (lever != null) leverBase = lever.localRotation;
        // petit voyant : vert = courant, rouge = sauté (on le repère dans le noir)
        lamp = new GameObject("Voyant").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.localPosition = new Vector3(0f, .1f, -.25f);
        lamp.type = LightType.Point; lamp.range = .8f; lamp.intensity = .6f;
    }

    private void OnDestroy() { if (Instance == this) { Instance = null; Tripped = false; } }

    public string Prompt => Tripped ? "[E] Réarmer le compteur" : "Compteur électrique";

    public void Interact(GameObject interactor)
    {
        if (!Tripped) { HUD.Message("Le compteur ronronne. Pas plus de " + (maxLightsOn - 1) + " lumières à la fois.", 2.5f); return; }
        Tripped = false;
        SoundManager.Play(Sfx.LightSwitch, transform.position, 1f, 12f, .05f);
        SoundManager.Play(Sfx.MetalClank, transform.position, .6f, 12f, .1f);   // claquement métallique du levier
        NoiseSystem.MakeNoise(transform.position, resetNoiseRadius, interactor);
        HUD.Message("Le courant revient. Rallume les pièces une par une.", 3f);
    }

    /// <summary>Appelé par un interrupteur qui vient de s'allumer : fait sauter le compteur si trop de lumières.</summary>
    public static void CheckOverload(Vector3 from)
    {
        int on = 0;
        foreach (var s in FindObjectsByType<LightSwitch>()) if (s.IsOn) on++;
        if (!Overloaded(on, MaxLightsOn, Flashlight.FinalRitual)) return;   // dernier rituel : pas de limite
        Tripped = true;
        foreach (var s in FindObjectsByType<LightSwitch>()) s.PowerCut();
        SoundManager.Play(Sfx.FuseTrip, from, .8f, 20f, .1f);
        if (Instance != null) SoundManager.Play(Sfx.LightSwitch, Instance.transform.position, 1f, 25f, 0f);
        HUD.Message("Clac. Tout s'éteint... le compteur a sauté (sous-sol).", 4f);
    }

    /// <summary>Règle pure (testable) : le compteur saute-t-il avec ce nombre de lumières allumées ?</summary>
    public static bool Overloaded(int lightsOn, int max, bool finalRitual) => !finalRitual && lightsOn >= max;

    private void Update()
    {
        float target = Tripped ? leverOffAngle : leverOnAngle;
        leverAngle = Mathf.MoveTowards(leverAngle, target, 400f * Time.deltaTime);
        if (lever != null) lever.localRotation = leverBase * Quaternion.Euler(leverAngle, 0f, 0f);
        lamp.color = Tripped ? new Color(1f, .1f, .05f) : new Color(.3f, 1f, .3f);
        lamp.intensity = Tripped ? (Mathf.Repeat(Time.time, 1f) < .5f ? .8f : .1f) : .35f;
    }
}
