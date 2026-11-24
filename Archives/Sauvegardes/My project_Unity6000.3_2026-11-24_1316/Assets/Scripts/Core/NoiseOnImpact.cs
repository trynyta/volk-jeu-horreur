using UnityEngine;

/// <summary>
/// Fait du bruit quand l'objet tombe ou heurte quelque chose assez fort.
/// Utilisé par les objets de distraction lancés par le joueur.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class NoiseOnImpact : MonoBehaviour
{
    [SerializeField] private float noiseRadius = 15f;
    [Tooltip("Vitesse d'impact minimale pour faire du bruit")]
    [SerializeField] private float minImpactSpeed = 2f;
    [Tooltip("Nombre de bruits maximum (1 = seulement le premier impact)")]
    [SerializeField] private int maxNoises = 1;
    [SerializeField] private AudioSource impactSound;

    private int noiseCount;

    public void Configure(float radius)
    {
        noiseRadius = radius;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (noiseCount >= maxNoises) return;
        if (collision.relativeVelocity.magnitude < minImpactSpeed) return;

        noiseCount++;
        NoiseSystem.MakeNoise(transform.position, noiseRadius, gameObject);
        if (impactSound != null) impactSound.Play();
        else SoundManager.Play(Sfx.Impact, transform.position, 1f, Mathf.Max(20f, noiseRadius * 2f));
    }
}
