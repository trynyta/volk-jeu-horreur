using UnityEngine;

/// <summary>Réglages du joueur, enregistrés sur l'ordinateur (volume, sensibilité de la souris).</summary>
public static class GameSettings
{
    private const string VolumeKey = "horreur.volume";
    private const string SensitivityKey = "horreur.sensibilite";

    /// <summary>Volume général, de 0 à 1.</summary>
    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        set
        {
            PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
            Apply();
        }
    }

    /// <summary>Multiplicateur de sensibilité de la souris (1 = normal).</summary>
    public static float Sensitivity
    {
        get => PlayerPrefs.GetFloat(SensitivityKey, 1f);
        set => PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, 0.2f, 3f));
    }

    public static void Apply()
    {
        AudioListener.volume = Volume;
    }
}
