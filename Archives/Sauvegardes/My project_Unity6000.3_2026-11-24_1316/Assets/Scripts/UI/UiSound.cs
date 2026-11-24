using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Petit son au survol et au clic d'un bouton.</summary>
public class UiSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISelectHandler
{
    [SerializeField, Range(0f, 1f)] private float hoverVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 0.8f;
    [SerializeField] private bool playClick = true;

    public void OnPointerEnter(PointerEventData eventData) => SoundManager.Play2D(Sfx.UiHover, hoverVolume, Random.Range(0.95f, 1.05f));
    public void OnSelect(BaseEventData eventData)
    {
        if (!(eventData is PointerEventData)) SoundManager.Play2D(Sfx.UiHover, hoverVolume);
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (playClick) SoundManager.Play2D(Sfx.UiClick, clickVolume);
    }
}
