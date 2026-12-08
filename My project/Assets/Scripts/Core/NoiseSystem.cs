using System;
using UnityEngine;

/// <summary>
/// Un bruit émis dans le monde : position, rayon (portée) et l'objet qui l'a fait.
/// </summary>
public readonly struct NoiseEvent
{
    public readonly Vector3 Position;
    public readonly float Radius;
    public readonly GameObject Source;

    public NoiseEvent(Vector3 position, float radius, GameObject source)
    {
        Position = position;
        Radius = radius;
        Source = source;
    }
}

/// <summary>
/// Système central de bruit. Tout ce qui fait du bruit (pas, course, coffres,
/// objets lancés, faux objets...) appelle NoiseSystem.MakeNoise().
/// Le monstre (étape 2) s'abonnera à OnNoise pour entendre le joueur.
/// </summary>
public static class NoiseSystem
{
    public static event Action<NoiseEvent> OnNoise;

    /// <summary>Dessine les bruits en jaune dans la vue Scene (pratique pour régler les rayons).</summary>
    public static bool DebugDraw = true;

    public static void MakeNoise(Vector3 position, float radius, GameObject source = null)
    {
        if (radius <= 0f) return;

        OnNoise?.Invoke(new NoiseEvent(position, radius, source));
        NetGame.ForwardNoise(position, radius, source);   // coop : le monstre (chez l'hôte) entend aussi l'invité

        if (DebugDraw) DrawCircle(position, radius, Color.yellow, 0.5f);
    }

    private static void DrawCircle(Vector3 center, float radius, Color color, float duration)
    {
        const int segments = 32;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Debug.DrawLine(previous, next, color, duration);
            previous = next;
        }
    }
}
