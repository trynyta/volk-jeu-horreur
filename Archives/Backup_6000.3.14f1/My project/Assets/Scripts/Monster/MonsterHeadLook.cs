using UnityEngine;

/// <summary>
/// La tête du monstre se tourne TOUJOURS vers le joueur, même si le corps est de dos.
/// Quand le joueur ne regarde pas le monstre, la tête se tourne d'un coup :
/// quand tu te retournes, elle te fixe déjà.
/// </summary>
public class MonsterHeadLook : MonoBehaviour
{
    [Tooltip("La tête (ou l'os de la tête sur un modèle animé)")]
    [SerializeField] private Transform head;
    [Tooltip("Ce que la tête regarde. Vide = la caméra du joueur.")]
    [SerializeField] private Transform target;
    [SerializeField] private float turnSpeed = 6f;
    [Tooltip("Se tourne d'un coup quand le joueur ne regarde pas")]
    [SerializeField] private bool snapWhenUnseen = true;
    [Tooltip("Correction si l'os de la tête n'est pas orienté vers l'avant (souvent nécessaire sur un modèle importé)")]
    [SerializeField] private Vector3 rotationOffset;

    private Quaternion current;
    private bool initialized;

    private void Awake()
    {
        if (target == null && Camera.main != null) target = Camera.main.transform;
    }

    // LateUpdate : après l'animation, pour que notre rotation gagne.
    private void LateUpdate()
    {
        if (head == null || target == null) return;

        Vector3 direction = target.position - head.position;
        if (direction.sqrMagnitude < 0.0001f) return;

        Quaternion desired = Quaternion.LookRotation(direction) * Quaternion.Euler(rotationOffset);

        if (!initialized || (snapWhenUnseen && !PlayerIsLookingAtHead()))
        {
            current = desired;
            initialized = true;
        }
        else
        {
            current = Quaternion.Slerp(current, desired, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

        head.rotation = current;
    }

    private bool PlayerIsLookingAtHead()
    {
        Vector3 toHead = (head.position - target.position).normalized;
        return Vector3.Dot(target.forward, toHead) > 0.5f; // environ 60° autour du centre de l'écran
    }
}
