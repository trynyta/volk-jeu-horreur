using UnityEngine;

// A mettre sur le monstre (avec un Animator utilisant MonsterAnimator.controller).
// Les animations sont "sur place" et l'orientation sol / mur / plafond est DEJA dans les clips
// (Walk_Floor, Walk_Wall, Walk_Ceiling, Run_*, Chase_*).
//  -> Ne tourne PAS le transform du monstre pour grimper : place-le simplement sur le point de contact
//     avec la surface (pieds sur la surface) et appelle SetSurface().
//  -> Pour la poursuite (bouche ouverte, langue, yeux plus gros), mets chasing = true.
[RequireComponent(typeof(Animator))]
public class MonsterAnimatorDriver : MonoBehaviour
{
    public enum Surface { Floor = 0, Wall = 1, Ceiling = 2 }

    [Tooltip("Surface sur laquelle le monstre marche (a regler par ton IA).")]
    public Surface surface = Surface.Floor;
    [Tooltip("Vrai pendant la poursuite : animation Chase (bouche ouverte, langue deployee).")]
    public bool chasing;
    [Tooltip("Vitesse (m/s) a laquelle l'animation de mur/plafond joue a vitesse normale.")]
    public float surfaceCrawlSpeed = 1.2f;
    [Tooltip("Lissage de la vitesse envoyee a l'Animator.")]
    public float speedSmoothing = 8f;

    Animator animator;
    Vector3 lastPosition;
    float smoothedSpeed;

    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int SurfaceId = Animator.StringToHash("Surface");
    static readonly int SurfaceSpeedId = Animator.StringToHash("SurfaceSpeed");
    static readonly int ChasingId = Animator.StringToHash("Chasing");

    public void SetSurface(Surface s) => surface = s;
    public void SetChasing(bool value) => chasing = value;

    void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        lastPosition = transform.position;
    }

    void Update()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-5f);
        float speed = (transform.position - lastPosition).magnitude / dt;
        lastPosition = transform.position;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 1f - Mathf.Exp(-speedSmoothing * dt));

        animator.SetFloat(SpeedId, smoothedSpeed);
        animator.SetInteger(SurfaceId, (int)surface);
        animator.SetBool(ChasingId, chasing);
        animator.SetFloat(SurfaceSpeedId, Mathf.Clamp(smoothedSpeed / surfaceCrawlSpeed, 0f, 2f));
    }
}
