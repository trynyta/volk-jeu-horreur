using UnityEngine;

/// <summary>
/// Le monstre ouvre les portes non verrouillées qu'il rencontre (les portes verrouillées
/// sont des obstacles de navigation : il ne rentre pas dans les zones fermées).
/// </summary>
public class MonsterDoorOpener : MonoBehaviour
{
    [SerializeField] private float reach = 1.3f;
    [SerializeField] private float checkInterval = .15f;

    private float timer;
    private readonly Collider[] hits = new Collider[8];

    private void Update()
    {
        if (Net.IsClient) return;   // coop : l'hôte ouvre, l'invité reçoit l'action
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = checkInterval;

        Vector3 center = transform.position + transform.forward * (reach * .6f) + Vector3.up;
        int n = Physics.OverlapSphereNonAlloc(center, reach, hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var door = hits[i].GetComponentInParent<Door>();
            if (door != null && !door.IsOpen && !door.IsLocked)
                NetGame.World(new NetAction { type = NetAction.MonsterDoor, id = NetGame.IdOf(door) });
        }
    }
}
