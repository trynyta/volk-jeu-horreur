using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu de démarrage : Jouer, Options (volume, sensibilité de la souris), Quitter.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Header("Scène du jeu")]
    [SerializeField] private string gameSceneName = "MaisonTest";

    [Header("Panneaux")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject optionsPanel;

    [Header("Boutons")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button backButton;

    [Header("Options")]
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumeValue;
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TMP_Text sensitivityValue;

    [Header("Effets")]
    [Tooltip("Le titre clignote comme une ampoule fatiguée")]
    [SerializeField] private TMP_Text title;
    [Tooltip("Image noire plein écran pour le fondu")]
    [SerializeField] private Image fade;
    [SerializeField] private float fadeDuration = 1.5f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.6f;

    private AudioSource music;
    private float flickerTimer;
    private bool starting;

    private void Start()
    {
        PlayerController.LockCursor(false);
        Time.timeScale = 1f;
        GameSettings.Apply();

        music = SoundManager.CreateLoop(Sfx.MenuDrone, gameObject, musicVolume, false);
        music.Play();

        playButton.onClick.AddListener(Play);
        optionsButton.onClick.AddListener(() => ShowOptions(true));
        backButton.onClick.AddListener(() => ShowOptions(false));
        quitButton.onClick.AddListener(Quit);

        volumeSlider.SetValueWithoutNotify(GameSettings.Volume);
        sensitivitySlider.SetValueWithoutNotify(GameSettings.Sensitivity);
        volumeSlider.onValueChanged.AddListener(v => { GameSettings.Volume = v; RefreshLabels(); });
        sensitivitySlider.onValueChanged.AddListener(v => { GameSettings.Sensitivity = v; RefreshLabels(); });
        RefreshLabels();

        ShowOptions(false);
        if (fade != null) StartCoroutine(Fade(1f, 0f, 1.2f));
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && optionsPanel.activeSelf) ShowOptions(false);

        FlickerTitle();
    }

    private void ShowOptions(bool show)
    {
        mainPanel.SetActive(!show);
        optionsPanel.SetActive(show);
        if (!show) PlayerPrefs.Save();
    }

    private void RefreshLabels()
    {
        if (volumeValue != null) volumeValue.text = Mathf.RoundToInt(volumeSlider.value * 100f) + " %";
        if (sensitivityValue != null) sensitivityValue.text = sensitivitySlider.value.ToString("0.0") + " x";
    }

    private void Play()
    {
        if (starting) return;
        starting = true;
        PlayerPrefs.Save();
        StartCoroutine(StartGame());
    }

    private IEnumerator StartGame()
    {
        playButton.interactable = optionsButton.interactable = quitButton.interactable = false;
        SoundManager.Play2D(Sfx.ChaseSting, 0.7f);

        float startVolume = music.volume;
        for (float t = 0f; t < fadeDuration; t += Time.unscaledDeltaTime)
        {
            float k = t / fadeDuration;
            music.volume = Mathf.Lerp(startVolume, 0f, k);
            if (fade != null) SetFade(k);
            yield return null;
        }
        if (fade != null) SetFade(1f);

        if (Application.CanStreamedLevelBeLoaded(gameSceneName)) SceneManager.LoadScene(gameSceneName);
        else Debug.LogError($"MainMenu : la scène « {gameSceneName} » n'est pas dans File > Build Profiles > Scene List.");
    }

    private void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void FlickerTitle()
    {
        if (title == null) return;
        flickerTimer -= Time.unscaledDeltaTime;
        if (flickerTimer > 0f) return;

        // La plupart du temps allumé, parfois une coupure brève.
        bool off = Random.value < 0.12f;
        flickerTimer = off ? Random.Range(0.04f, 0.12f) : Random.Range(0.1f, 2.5f);
        Color c = title.color;
        c.a = off ? Random.Range(0.1f, 0.4f) : 1f;
        title.color = c;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / duration));
            yield return null;
        }
        SetFade(to);
    }

    private void SetFade(float alpha)
    {
        Color c = fade.color;
        c.a = alpha;
        fade.color = c;
        fade.raycastTarget = alpha > 0.01f;
    }
}
