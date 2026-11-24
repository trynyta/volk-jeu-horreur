using UnityEngine;

/// <summary>
/// Planche qui craque (consignes section 10 : bruit moyen, entendu à distance moyenne).
/// Craque quand le joueur marche dessus ; accroupi = plus discret. Petit délai avant de recraquer.
/// </summary>
public class CreakyBoard : MonoBehaviour
{
    [SerializeField] private float radius = .45f;
    [SerializeField] private float noiseRadius = 8f;
    [Tooltip("Accroupi : le bruit est multiplié par ce facteur")]
    [SerializeField, Range(0f, 1f)] private float crouchFactor = .4f;
    [SerializeField] private float cooldown = 2.5f;

    private static PlayerController player;
    private float timer;
    private bool wasOn;

    public float LastNoiseRadius { get; private set; }

    private void Update()
    {
        if (timer > 0f) timer -= Time.deltaTime;
        if (player == null) { player = FindAnyObjectByType<PlayerController>(); if (player == null) return; }

        Vector3 d = player.transform.position - transform.position;
        bool on = Mathf.Abs(d.y) < .6f && new Vector2(d.x, d.z).magnitude <= radius && !PlayerHiding.IsHidden;
        if (on && !wasOn && timer <= 0f && player.State != MoveState.Idle) Creak();
        wasOn = on;
    }

    private void Creak()
    {
        timer = cooldown;
        float r = player.IsCrouching ? noiseRadius * crouchFactor : noiseRadius;
        LastNoiseRadius = r;
        SoundManager.Play(Sfx.BoardCreak, transform.position, player.IsCrouching ? .45f : .9f, 15f, .15f);
        NoiseSystem.MakeNoise(transform.position, r, player.gameObject);
    }
}
