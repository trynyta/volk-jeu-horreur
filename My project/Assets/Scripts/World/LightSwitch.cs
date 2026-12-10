using UnityEngine;

/// <summary>
/// Interrupteur mural d'une pièce (consignes 10 bis) : E allume / éteint les lumières faibles de la pièce.
/// Lumières éteintes au départ (proposition). Petit clic audible par le monstre de près (proposition).
/// </summary>
public class LightSwitch : MonoBehaviour, IInteractable
{
    public Light[] lights;
    [SerializeField] private float clickNoiseRadius = 3f;
    [SerializeField] private bool startOn;

    public bool IsOn { get; private set; }

    private void Start()
    {
        // Les lumières faiblissent quand le vrai monstre approche (signal de danger)
        if (lights != null)
            foreach (var l in lights)
                if (l != null && l.GetComponent<MonsterLightReaction>() == null) l.gameObject.AddComponent<MonsterLightReaction>();
        Apply(startOn);
    }

    public string Prompt => IsOn ? "[E] Éteindre la lumière" : "[E] Allumer la lumière";

    public void Interact(GameObject interactor)
    {
        SoundManager.Play(Sfx.LightSwitch, transform.position, .6f, 8f, .1f);
        NoiseSystem.MakeNoise(transform.position, clickNoiseRadius, interactor);
        if (FuseBox.Tripped && !IsOn)
        {
            HUD.Message("Rien. Plus de courant : le compteur a sauté (sous-sol).", 2.5f);
            return;
        }
        Apply(!IsOn);
        if (IsOn) FuseBox.CheckOverload(transform.position);
    }

    /// <summary>Le compteur a sauté : la pièce s'éteint (il faudra la rallumer à la main).</summary>
    public void PowerCut() => Apply(false);

    private void Apply(bool on)
    {
        IsOn = on;
        if (lights == null) return;
        foreach (var l in lights)
        {
            if (l == null) continue;
            l.enabled = on;
            // L'ampoule (sphère) brille quand c'est allumé
            foreach (var r in l.GetComponentsInChildren<Renderer>())
            {
                var m = r.material;
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", on ? new Color(2f, 1.5f, .9f) : Color.black);
                }
            }
        }
    }
}
