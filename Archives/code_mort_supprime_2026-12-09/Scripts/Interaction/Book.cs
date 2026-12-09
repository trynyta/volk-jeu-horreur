using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Livre maudit (6 à brûler). Apparition : SpawnManager. Rituel : RitualManager.
/// E sur le livre avec une bougie allumée dans l'inventaire → il brûle puis disparaît (cendres).
/// </summary>
public class Book : MonoBehaviour, IInteractable
{
    public bool IsBurning { get; private set; }

    private static Inventory playerInventory;

    public string Prompt
    {
        get
        {
            if (IsBurning) return string.Empty;
            if (playerInventory == null) playerInventory = FindAnyObjectByType<Inventory>();
            return RitualManager.Instance != null && RitualManager.Instance.HasLitCandle(playerInventory)
                ? "[E] Brûler le livre"
                : "Livre maudit (il faut une bougie allumée)";
        }
    }

    public void Interact(GameObject interactor)
    {
        if (IsBurning || RitualManager.Instance == null) return;
        RitualManager.Instance.TryBurn(this, interactor.GetComponent<Inventory>(), interactor);
    }

    /// <summary>Lance la combustion ; onDone est appelé quand le livre a fini de brûler.</summary>
    public void Burn(float duration, Action onDone) => StartCoroutine(Burning(duration, onDone));

    private IEnumerator Burning(float duration, Action onDone)
    {
        IsBurning = true;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

        // Flammes placeholder : cube orange émissif + lumière qui vacille
        var fire = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(fire.GetComponent<Collider>());
        fire.name = "Flammes";
        fire.transform.SetParent(transform, false);
        fire.transform.localPosition = new Vector3(0, .15f, 0);
        var mat = fire.GetComponent<Renderer>().material;
        mat.color = new Color(1f, .45f, .1f);
        if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(4f, 1.5f, .3f)); }
        var light = fire.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, .55f, .2f);
        light.range = 6f;

        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float flick = .7f + Mathf.PerlinNoise(Time.time * 12f, 0f) * .6f;
            fire.transform.localScale = new Vector3(.25f, .3f + .2f * flick, .3f) * (1f - .6f * k);
            light.intensity = 3.45f * flick * (1f - k * .5f);
            yield return null;
        }

        // Cendres
        var ash = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(ash.GetComponent<Collider>());
        ash.name = "Cendres";
        ash.transform.position = transform.position + Vector3.up * .01f;
        ash.transform.localScale = new Vector3(.25f, .01f, .3f);
        ash.GetComponent<Renderer>().material.color = new Color(.08f, .08f, .08f);

        onDone?.Invoke();
        Destroy(gameObject);
    }
}
