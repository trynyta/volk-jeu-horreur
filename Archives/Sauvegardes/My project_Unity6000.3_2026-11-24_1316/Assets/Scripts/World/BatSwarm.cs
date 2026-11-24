using UnityEngine;

/// <summary>
/// Screamer "Chauves-souris" (coffre piégé) : un nuage de chauves-souris (placeholders) jaillit
/// du coffre et fonce sur la caméra, avec un son fort. Se détruit tout seul.
/// </summary>
public class BatSwarm : MonoBehaviour
{
    [SerializeField] private int count = 16;
    [SerializeField] private float duration = 1.4f;
    [SerializeField] private float speed = 9f;
    [SerializeField] private float noiseRadius = 12f;

    private Transform[] bats;
    private Vector3[] offsets;
    private float timer;

    public static BatSwarm Active { get; private set; }

    public static BatSwarm Spawn(Vector3 origin)
    {
        var go = new GameObject("ChauvesSouris");
        go.transform.position = origin;
        return go.AddComponent<BatSwarm>();
    }

    private void Start()
    {
        Active = this;

        bats = new Transform[count];
        offsets = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(b.GetComponent<Collider>());
            // Matériau par défaut du cube, teinté noir (pas de Shader.Find : le shader pourrait manquer dans la build)
            b.GetComponent<Renderer>().material.color = new Color(.03f, .02f, .02f);
            b.transform.SetParent(transform, false);
            b.transform.localPosition = Random.insideUnitSphere * .3f;
            b.transform.localScale = new Vector3(.35f, .04f, .15f);
            bats[i] = b.transform;
            offsets[i] = Random.insideUnitSphere * .6f;
        }

        SoundManager.Play2D(Sfx.TrapAlarm, 1f, 1.5f);
        SoundManager.Play2D(Sfx.ChaseSting, 1f);
        NoiseSystem.MakeNoise(transform.position, noiseRadius, gameObject);
    }

    private void Update()
    {
        timer += Time.deltaTime;
        Transform cam = Camera.main != null ? Camera.main.transform : null;
        for (int i = 0; i < bats.Length; i++)
        {
            if (bats[i] == null) continue;
            // Vise un point juste devant / autour du visage, puis passe derrière
            Vector3 target = cam != null ? cam.position + cam.forward * -.5f + offsets[i] : bats[i].position + Vector3.up;
            Vector3 dir = (target - bats[i].position).normalized;
            bats[i].position += dir * speed * Time.deltaTime;
            bats[i].rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 40f + i) * 50f);
        }
        if (timer >= duration) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
    }
}
