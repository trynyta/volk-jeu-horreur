using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boîte à fusible du sous-sol (consigne 25/11/2026).
/// Si trop de lumières sont allumées en même temps (5 par défaut), le fusible saute :
/// tout s'éteint et aucun interrupteur ne marche tant que le joueur n'est pas allé
/// réactiver le fusible. Le fusible ne peut être activé que lorsqu'il a sauté.
/// Placeholder : un cube (modèle Blender à venir).
/// </summary>
public class FuseBox : MonoBehaviour, IInteractable
{
    public static FuseBox Instance { get; private set; }

    [Tooltip("Nombre de lumières allumées en même temps qui fait sauter le fusible")]
    [SerializeField] private int maxLightsOn = 5;
    [Tooltip("Rayon du bruit quand on réarme le fusible (gros clac métallique)")]
    [SerializeField] private float resetNoiseRadius = 10f;
    [Tooltip("Voyant de la boîte (rouge quand il a sauté, vert sinon)")]
    [SerializeField] private Renderer indicator;
    [Tooltip("Levier (pivote quand on réarme)")]
    [SerializeField] private Transform lever;

    /// <summary>Le courant est là (fusible en place).</summary>
    public static bool PowerOn => Instance == null || !Instance.tripped;
    public bool Tripped => tripped;
    public int MaxLightsOn => maxLightsOn;

    private bool tripped;
    private static readonly List<LightSwitch> switches = new List<LightSwitch>();

    public static void Register(LightSwitch s) { if (!switches.Contains(s)) switches.Add(s); }
    public static void Unregister(LightSwitch s) => switches.Remove(s);

    public static int LightsOnCount
    {
        get { int n = 0; foreach (var s in switches) if (s != null && s.IsOn) n++; return n; }
    }

    private void Awake() { Instance = this; Refresh(); }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Appelé par un interrupteur qui vient de s'allumer.</summary>
    public static void NotifyLightTurnedOn(LightSwitch s)
    {
        if (Instance == null || Instance.tripped) return;
        if (LightsOnCount >= Instance.maxLightsOn) Instance.Trip(s.transform.position);
    }

    /// <summary>Le fusible saute : tout s'éteint.</summary>
    public void Trip(Vector3 where)
    {
        if (tripped) return;
        tripped = true;
        foreach (var s in switches) if (s != null) s.ForceOff();
        SoundManager.Play(Sfx.LightSwitch, where, 1f, 12f, .3f);
        SoundManager.Play(Sfx.Impact, transform.position, .8f, 15f, .2f);
        HUD.Message("Le courant a sauté... le fusible est au sous-sol.", 4f);
        Refresh();
    }

    public string Prompt => tripped ? "[E] Réarmer le fusible" : "";

    public void Interact(GameObject interactor)
    {
        if (!tripped) return; // ne s'active que lorsqu'il a sauté
        tripped = false;
        SoundManager.Play(Sfx.LightSwitch, transform.position, 1f, 12f, .05f);
        NoiseSystem.MakeNoise(transform.position, resetNoiseRadius, interactor);
        HUD.Message("Le courant est revenu.", 2.5f);
        Refresh();
    }

    private void Refresh()
    {
        if (lever != null) lever.localRotation = Quaternion.Euler(tripped ? 40f : -40f, 0f, 0f);
        if (indicator == null) return;
        var m = indicator.material;
        Color c = tripped ? new Color(3f, .1f, .05f) : new Color(.1f, 1.2f, .2f);
        m.color = c * .3f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c * .3f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c);
    }
}
