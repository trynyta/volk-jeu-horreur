using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Petit point au centre de l'écran pour viser les objets.
/// Grossit et change de couleur quand on vise quelque chose d'interactif.
/// </summary>
[RequireComponent(typeof(Image))]
public class Crosshair : MonoBehaviour
{
    [SerializeField] private PlayerInteractor interactor;
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, .7f);
    [SerializeField] private Color targetColor = new Color(1f, .85f, .4f, 1f);
    [SerializeField] private float normalSize = 6f;
    [SerializeField] private float targetSize = 11f;
    [SerializeField] private float lerpSpeed = 15f;

    private Image image;
    private RectTransform rect;

    private void Awake()
    {
        image = GetComponent<Image>();
        rect = (RectTransform)transform;
        if (interactor == null && PlayerController.Local != null) interactor = PlayerController.Local.GetComponent<PlayerInteractor>();
    }

    private void Update()
    {
        bool target = interactor != null && interactor.HasTarget;
        // Caché quand le curseur est libre (pavé à code, menu...)
        image.enabled = Cursor.lockState == CursorLockMode.Locked;
        image.color = Color.Lerp(image.color, target ? targetColor : normalColor, lerpSpeed * Time.deltaTime);
        float s = Mathf.Lerp(rect.sizeDelta.x, target ? targetSize : normalSize, lerpSpeed * Time.deltaTime);
        rect.sizeDelta = new Vector2(s, s);
    }
}
