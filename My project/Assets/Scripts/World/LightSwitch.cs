using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Interrupteur mural d'une pièce (consignes 10 bis) : E allume / éteint les lumières de la pièce.
/// Lumières éteintes au départ. Petit clic audible par le monstre de près.
/// Fusible (consigne 25/11/2026) : à 5 pièces allumées en même temps, le fusible du sous-sol saute
/// et tout s'éteint (FuseBox). Sans courant, l'interrupteur ne fait que cliquer.
/// Chaque lumière peut avoir des lumières enfants (lumière de remplissage, appliques) : elles suivent.
/// </summary>
public class LightSwitch : MonoBehaviour, IInteractable
{
    public Light[] lights;
    [SerializeField] private float clickNoiseRadius = 3f;
    [SerializeField] private bool startOn;
    [Tooltip("Voyant de l'interrupteur (petite lueur pour le trouver dans le noir)")]
    [SerializeField] private Color pilotColor = new Color(1f, .45f, .1f);

    public bool IsOn { get; private set; }

    private readonly List<Light> all = new List<Light>();
    private readonly List<(Light l, float i)> baseIntensity = new List<(Light, float)>();
    private readonly List<Renderer> glowRenderers = new List<Renderer>();
    private Renderer pilot;

    private void OnEnable() => FuseBox.Register(this);
    private void OnDisable() => FuseBox.Unregister(this);

    private void Start()
    {
        if (lights != null)
            foreach (var l in lights)
            {
                if (l == null) continue;
                foreach (var c in l.GetComponentsInChildren<Light>(true)) if (!all.Contains(c)) all.Add(c);
                foreach (var r in l.GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Ampoule") || r.name.StartsWith("Lueur")) glowRenderers.Add(r);
            }
        foreach (var l in all)
        {
            baseIntensity.Add((l, l.intensity));
            // Les lumières faiblissent quand le vrai monstre approche (signal de danger)
            if (l.GetComponent<MonsterLightReaction>() == null) l.gameObject.AddComponent<MonsterLightReaction>();
        }
        pilot = GetComponent<Renderer>();
        Apply(startOn);
    }

    public string Prompt => !FuseBox.PowerOn ? "[E] Interrupteur (pas de courant)" : IsOn ? "[E] Éteindre la lumière" : "[E] Allumer la lumière";

    public void Interact(GameObject interactor)
    {
        SoundManager.Play(Sfx.LightSwitch, transform.position, .6f, 8f, .1f);
        NoiseSystem.MakeNoise(transform.position, clickNoiseRadius, interactor);
        if (!FuseBox.PowerOn)
        {
            HUD.Message("Pas de courant. Le fusible a sauté (sous-sol).", 2.5f);
            return;
        }
        Apply(!IsOn);
        if (IsOn) FuseBox.NotifyLightTurnedOn(this);
    }

    /// <summary>Coupure (fusible) : éteint sans bruit.</summary>
    public void ForceOff() => Apply(false);

    private void Apply(bool on)
    {
        IsOn = on;
        foreach (var l in all) if (l != null) l.enabled = on;
        foreach (var r in glowRenderers)
        {
            if (r == null) continue;
            var m = r.material;
            if (!m.HasProperty("_EmissionColor")) continue;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", on ? new Color(3.2f, 2.1f, 1.1f) : Color.black);
        }
        // Voyant : faible lueur quand éteint (pour le trouver), éteint quand la pièce est allumée ou sans courant
        if (pilot != null && pilot.sharedMaterial != null && pilot.material.HasProperty("_EmissionColor"))
        {
            pilot.material.EnableKeyword("_EMISSION");
            pilot.material.SetColor("_EmissionColor", !on && FuseBox.PowerOn ? pilotColor * .6f : Color.black);
        }
    }
}
