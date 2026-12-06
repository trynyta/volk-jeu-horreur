using UnityEngine;

/// <summary>
/// Coffre à code qui contient une clé de progression (consignes : certaines clés sont derrière un code).
/// E → pavé à code ; bon code → la clé apparaît. L'ouverture fait du bruit comme un coffre.
/// </summary>
public class CodeChest : MonoBehaviour, IInteractable
{
    public string code = "0000";
    public string keyId;
    public string keyName = "Clé";
    [SerializeField] private float openNoiseRadius = 8f;
    [SerializeField] private Transform lid;

    private bool opened;
    public bool IsOpened => opened;

    /// <summary>Créé par SpawnManager quand la clé apparaît.</summary>
    public KeyPickup SpawnedKey { get; private set; }

    public string Prompt => opened ? string.Empty : "[E] Coffre à code";

    private void Awake()
    {
        if (lid == null) lid = transform.Find("Couvercle");
    }

    public void Interact(GameObject interactor)
    {
        if (opened || CodePanel.Instance == null) return;
        CodePanel.Instance.Show("Coffre à code", code, ok => { if (ok) NetGame.Act(new NetAction { type = NetAction.Unlock, id = NetGame.IdOf(this) }); }, interactor.GetComponent<PlayerController>());
    }

    public void Open()
    {
        if (opened) return;
        opened = true;
        if (lid != null) lid.localRotation = Quaternion.Euler(-100f, 0, 0);
        SoundManager.Play(Sfx.ChestOpen, transform.position, .9f, 20f);
        NoiseSystem.MakeNoise(transform.position, openNoiseRadius, gameObject);
        if (SpawnManager.Instance != null)
            SpawnedKey = SpawnManager.Instance.SpawnKeyAt(keyId, keyName, transform.position + Vector3.up * .6f, null);
        HUD.Message($"{keyName} est dans le coffre !");
    }
}
