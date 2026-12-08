using UnityEngine;

/// <summary>
/// Hasard de la partie (codes, objets, coffres, photos...). En coop, les deux PC reçoivent la même graine
/// et tirent dans le même ordre : ils obtiennent la même maison. Le hasard purement visuel ou sonore
/// reste sur UnityEngine.Random pour ne pas décaler cette suite.
/// </summary>
public static class GameRandom
{
    public static int Seed { get; private set; } = System.Environment.TickCount;
    static System.Random rng = new System.Random(Seed);

    public static void InitState(int seed) { Seed = seed; rng = new System.Random(seed); }

    public static float value => (float)rng.NextDouble();
    public static float Range(float min, float max) => min + (max - min) * value;
    public static int Range(int min, int max) => max <= min ? min : rng.Next(min, max);

    /// <summary>Tirage propre à un objet (selon sa position) : indépendant de l'ordre de démarrage des scripts.</summary>
    public static System.Random Keyed(Vector3 p) =>
        new System.Random(Seed ^ Mathf.RoundToInt(p.x * 100f) * 73856093 ^ Mathf.RoundToInt(p.y * 100f) * 19349663 ^ Mathf.RoundToInt(p.z * 100f) * 83492791);
}
