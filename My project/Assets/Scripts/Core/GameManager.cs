using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fin de partie (consignes section 9).
/// Mort (le monstre attrape le joueur) : mort instantanée → gros plan, le monstre mange le visage (screamer)
/// → le monstre dévore le cadavre → retour au menu.
/// Victoire (6e livre brûlé) : silence total → le monstre est au sol, immobile, quelque part dans la maison
/// → le joueur va lui arracher la tête (E) → fin → retour au menu.
/// Les formes sont des placeholders : les animations définitives viendront de Blender.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    /// <summary>Test automatique : ne charge pas de scène à la fin (le test continue).</summary>
    public static bool TestNoSceneLoad;
    /// <summary>Appelé juste avant le retour au menu (fin de la mort ou de la victoire).</summary>
    public static event Action ReturningToMenu;

    [SerializeField] private PlayerController player;
    [SerializeField] private Transform playerCamera;
    [SerializeField] private string menuSceneName = "Menu";

    [Header("Mort")]
    [SerializeField] private float screamerDuration = 1.6f;
    [SerializeField] private float devourDuration = 5f;
    [SerializeField] private string deathMessage = "Il t'a eu.";

    [Header("Victoire")]
    [SerializeField] private string victoryObjective = "Trouve le monstre... et arrache-lui la tête.";
    [SerializeField] private float endDelay = 4f;

    /// <summary>Vrai dès que la partie est finie (mort, ou tête arrachée).</summary>
    public bool IsGameOver { get; private set; }
    /// <summary>Vrai dès que le monstre a vu son reflet (il est au sol).</summary>
    public bool IsVictory { get; private set; }
    [Tooltip("Fin : temps pendant lequel on voit la tête arrachée avant le fondu (s)")]
    [SerializeField] private float headHoldTime = 1.4f;
    /// <summary>Étape de la mort en cours : "", "screamer", "devour", "menu".</summary>
    public string DeathPhase { get; private set; } = "";

    public event Action OnVictory;
    public event Action<Monster> OnPlayerCaught;

    private Camera cutsceneCam;
    private GameObject corpse, blood, overlayRoot;
    private Image flash, fade;
    private Text bigText;

    private void Awake()
    {
        Instance = this;
        if (player == null) player = PlayerController.Local != null ? PlayerController.Local : FindAnyObjectByType<PlayerController>();
        if (playerCamera == null && Camera.main != null) playerCamera = Camera.main.transform;
    }

    // La victoire ne vient plus des rituels : elle vient du reflet montré au monstre (PlayerMirror).
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------ Mort

    /// <summary>Tests uniquement (robot) : les captures sont comptées mais ne tuent pas, pour vérifier la partie jusqu'à la victoire.</summary>
    public static bool TestInvincible;
    public static int TestCaptures;

    public void PlayerCaught(Monster monster)
    {
        if (IsGameOver || IsVictory) return;
        if (TestInvincible) { TestCaptures++; return; }
        if (Net.Active) { NetGame.OnCaught(monster); return; }   // coop : à terre, relevable par l'autre joueur
        IsGameOver = true;
        if (player != null) player.CanMove = false;
        HUD.Prompt(string.Empty);
        OnPlayerCaught?.Invoke(monster);
        StartCoroutine(DeathSequence(monster));
    }

    /// <summary>Coop : les deux joueurs sont à terre (ou morts) → même fin de partie sur les deux PC.</summary>
    public void CoopGameOver()
    {
        if (IsGameOver || IsVictory) return;
        IsGameOver = true;
        if (player != null) player.CanMove = false;
        HUD.Prompt(string.Empty);
        var monster = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        OnPlayerCaught?.Invoke(monster);
        StartCoroutine(DeathSequence(monster));
    }

    private IEnumerator DeathSequence(Monster monster)
    {
        BuildOverlay();
        // Caméra perdue (scène rechargée, joueur recréé) : sans elle la séquence plantait et le joueur restait figé
        Transform cam = playerCamera != null ? playerCamera : (Camera.main != null ? Camera.main.transform : null);
        if (cam == null) { ReturnToMenu(); yield break; }

        // 1) Gros plan : le monstre se jette sur le visage du joueur (screamer)
        DeathPhase = "screamer";
        SoundManager.Play2D(Sfx.PlayerCaught, 1f);
        SoundManager.Play2D(Sfx.MonsterGrowl, 1f, .85f);
        Transform mt = monster != null ? monster.transform : null;
        if (monster != null) monster.Freeze();
        Vector3 camFwd = cam.forward; camFwd.y = 0f; camFwd = camFwd.sqrMagnitude > .01f ? camFwd.normalized : Vector3.forward;
        Quaternion camStart = cam.rotation;
        for (float t = 0; t < screamerDuration; t += Time.deltaTime)
        {
            float k = t / screamerDuration;
            if (mt != null)
            {
                float dist = Mathf.Lerp(1.1f, .25f, k * k);
                Vector3 headOffset = monster.HeadPosition - mt.position;
                mt.position = cam.position + camFwd * dist - headOffset;
                mt.rotation = Quaternion.LookRotation(-camFwd);
            }
            Vector3 lookAt = mt != null ? monster.HeadPosition : cam.position + camFwd;
            cam.rotation = Quaternion.LookRotation(lookAt - cam.position) * Quaternion.Euler(UnityEngine.Random.insideUnitSphere * 6f * (1f - k * .5f));
            SetAlpha(flash, UnityEngine.Random.value < .35f ? .55f : .15f);
            yield return null;
        }
        SetAlpha(flash, 0f);
        SetAlpha(fade, 1f);
        yield return new WaitForSeconds(.3f);

        // 2) Le monstre dévore le cadavre entier
        DeathPhase = "devour";
        Vector3 feet = player != null ? player.transform.position : cam.position - Vector3.up * 1.6f;
        corpse = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(corpse.GetComponent<Collider>());
        corpse.name = "Cadavre";
        corpse.transform.position = feet + Vector3.up * .25f;
        corpse.transform.rotation = Quaternion.LookRotation(camFwd) * Quaternion.Euler(90f, 0, 0);
        corpse.transform.localScale = new Vector3(.45f, .85f, .3f);
        corpse.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(.35f, .12f, .1f));
        blood = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(blood.GetComponent<Collider>());
        blood.name = "Sang";
        blood.transform.position = feet + Vector3.up * .01f;
        blood.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(.3f, 0f, 0f));

        cutsceneCam = new GameObject("CameraMort").AddComponent<Camera>();
        cutsceneCam.nearClipPlane = .05f;
        Vector3 side = Vector3.Cross(Vector3.up, camFwd);
        cutsceneCam.transform.position = feet - camFwd * 2.6f + side * 1.2f + Vector3.up * 2.1f;
        cutsceneCam.transform.LookAt(feet + Vector3.up * .3f);
        if (Camera.main != null && Camera.main != cutsceneCam) Camera.main.enabled = false;
        SetText(deathMessage);
        SetAlpha(fade, 0f);

        Vector3 eatPos = feet + side * .75f;
        float nextBite = 0f;
        for (float t = 0; t < devourDuration; t += Time.deltaTime)
        {
            float k = t / devourDuration;
            if (mt != null)
            {
                mt.position = eatPos + Vector3.down * (.35f + .12f * Mathf.Sin(t * 9f));
                mt.rotation = Quaternion.LookRotation(feet - eatPos) * Quaternion.Euler(35f + 10f * Mathf.Sin(t * 9f), 0, 0);
            }
            corpse.transform.localScale = new Vector3(.45f, .85f, .3f) * Mathf.Lerp(1f, .25f, k);
            blood.transform.localScale = new Vector3(.4f + k * 1.6f, .005f, .4f + k * 1.6f);
            if (t >= nextBite) { nextBite = t + UnityEngine.Random.Range(.4f, .8f); SoundManager.Play(Sfx.Chomp, feet, .5f, 15f, .3f); }
            if (k > .75f) SetAlpha(fade, (k - .75f) / .25f);
            yield return null;
        }
        SetAlpha(fade, 1f);

        // 3) Retour au menu principal
        DeathPhase = "menu";
        ReturnToMenu();
    }

    // ------------------------------------------------------------------ Victoire

    /// <summary>Victoire sans monstre précis (tests) : le monstre s'effondre quelque part dans la maison.</summary>
    public void StartVictory() => StartVictory(null);

    /// <summary>
    /// Le joueur a montré son reflet au monstre (rituel du miroir) : silence total,
    /// le monstre tombe LÀ OÙ IL EST, au sol et immobile.
    /// </summary>
    public void StartVictory(Monster fallen)
    {
        if (IsVictory || IsGameOver) return;
        IsVictory = true;
        SilenceAll();
        foreach (var c in MonsterClone.All.ToArray()) c.Vanish();
        if (MonsterDirector.Instance != null)
        {
            if (fallen != null) MonsterDirector.Instance.DefeatMonsterAt(fallen);
            else MonsterDirector.Instance.DefeatMonster();
        }
        HUD.Objective(victoryObjective);
        HUD.Message("Silence. Plus rien ne bouge dans la maison...", 5f);
        OnVictory?.Invoke();
    }

    /// <summary>Compatibilité prototype.</summary>
    public void Win() => StartVictory();

    [Header("Fin alternative : le collier rouge")]
    [Tooltip("Petit chien qui remplace le loup quand on lui passe le collier")]
    [SerializeField] private GameObject dogPrefab;
    [Tooltip("Temps passé à regarder le chien avant le fondu (s)")]
    [SerializeField] private float dogEndTime = 6f;

    /// <summary>
    /// Fin alternative (09/12/2026) : le collier rouge de la chambre des filles, passé au loup étourdi,
    /// le rend à ce qu'il était : un petit chien. Silence, puis fin.
    /// </summary>
    public void CollarEnding(Monster wolf)
    {
        if (IsVictory || IsGameOver || wolf == null) return;
        IsVictory = true; IsGameOver = true;
        SilenceAll();
        foreach (var c in MonsterClone.All.ToArray()) c.Vanish();
        if (MonsterDirector.Instance != null) MonsterDirector.Instance.DefeatMonsterAt(wolf); else wolf.Defeat(wolf.transform.position);
        Vector3 at = wolf.transform.position;
        foreach (var r in wolf.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var c in wolf.GetComponentsInChildren<Collider>()) c.enabled = false;
        var rip = wolf.GetComponent<HeadRipTarget>(); if (rip != null) Destroy(rip);
        HUD.Prompt(string.Empty);
        StartCoroutine(DogSequence(at));
    }

    private IEnumerator DogSequence(Vector3 at)
    {
        BuildOverlay();
        // éclair blanc : la bête se défait
        for (float t = 0; t < .5f; t += Time.deltaTime) { SetAlpha(flash, 1f - t / .5f); yield return null; }
        SetAlpha(flash, 0f);
        if (dogPrefab != null)
        {
            Transform cam = playerCamera != null ? playerCamera : (Camera.main != null ? Camera.main.transform : null);
            Vector3 look = cam != null ? Vector3.ProjectOnPlane(cam.position - at, Vector3.up) : Vector3.forward;
            var dog = Instantiate(dogPrefab, at, Quaternion.LookRotation(look.sqrMagnitude > .01f ? look : Vector3.forward));
            dog.name = "PetitChien";
        }
        SoundManager.Play(Sfx.DogWhimper, at, .8f, 12f);
        HUD.Objective(string.Empty);
        HUD.Message("Le collier de la petite... Ce n'était qu'un chien qu'on avait oublié.", dogEndTime);
        yield return new WaitForSeconds(dogEndTime);
        for (float t = 0; t < 1.5f; t += Time.deltaTime) { SetAlpha(fade, t / 1.5f); yield return null; }
        SetAlpha(fade, 1f);
        SetText("FIN ?");
        yield return new WaitForSeconds(endDelay);
        ReturnToMenu();
    }

    /// <summary>Silence total : plus aucun son d'ambiance ni du monstre.</summary>
    private static void SilenceAll()
    {
        foreach (var src in FindObjectsByType<AudioSource>())
        {
            src.Stop();
            // Les voix du SoundManager restent utilisables (pas du joueur, tête arrachée...)
            if (src.GetComponentInParent<SoundManager>() == null) src.enabled = false;
        }
        foreach (var amb in FindObjectsByType<AmbienceController>()) amb.enabled = false;
        foreach (var ma in FindObjectsByType<MonsterAudio>()) ma.enabled = false;
    }

    /// <summary>Le joueur arrache la tête du monstre vaincu : fin de la partie.</summary>
    public void RipHead(Monster monster)
    {
        if (!IsVictory || IsGameOver) return;
        IsGameOver = true;
        if (player != null) player.CanMove = false;
        HUD.Prompt(string.Empty);
        StartCoroutine(EndSequence(monster, !Net.ApplyingRemote));
    }

    private IEnumerator EndSequence(Monster monster, bool ripper)
    {
        BuildOverlay();
        SoundManager.Play2D(Sfx.Impact, 1f, .6f);
        Transform cam = playerCamera != null ? playerCamera : (Camera.main != null ? Camera.main.transform : null);
        if (cam == null) { ReturnToMenu(); yield break; }
        if (monster != null && ripper) monster.DetachHead(cam);   // coop : seul celui qui l'arrache tient la tête
        Quaternion start = cam.rotation;
        for (float t = 0; t < .8f; t += Time.deltaTime)
        {
            cam.rotation = start * Quaternion.Euler(UnityEngine.Random.insideUnitSphere * 3f * (1f - t / .8f));
            yield return null;
        }
        cam.rotation = start;
        yield return new WaitForSeconds(headHoldTime);   // le joueur voit la tête dans sa main
        for (float t = 0; t < 1.5f; t += Time.deltaTime) { SetAlpha(fade, t / 1.5f); yield return null; }
        SetAlpha(fade, 1f);
        SetText("FIN");
        HUD.Objective(string.Empty);
        yield return new WaitForSeconds(endDelay);
        ReturnToMenu();
    }

    // ------------------------------------------------------------------ Commun

    /// <summary>Menu pause : quitte la partie pour le menu principal (coupe aussi la liaison coop).</summary>
    public void QuitToMenu()
    {
        Time.timeScale = 1f;
        ReturnToMenu();
    }

    private void ReturnToMenu()
    {
        ReturningToMenu?.Invoke();
        if (TestNoSceneLoad) return;
        PlayerController.LockCursor(false);
        if (!string.IsNullOrEmpty(menuSceneName) && Application.CanStreamedLevelBeLoaded(menuSceneName))
            SceneManager.LoadScene(menuSceneName);
        else
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Test automatique uniquement : annule une fin de partie pour continuer les tests.</summary>
    public void ResetForTest()
    {
        StopAllCoroutines();
        IsGameOver = false;
        IsVictory = false;
        DeathPhase = "";
        if (cutsceneCam != null) Destroy(cutsceneCam.gameObject);
        if (corpse != null) Destroy(corpse);
        if (blood != null) Destroy(blood);
        if (overlayRoot != null) Destroy(overlayRoot);
        if (playerCamera != null)
        {
            var c = playerCamera.GetComponent<Camera>();
            if (c != null) c.enabled = true;
            playerCamera.localRotation = Quaternion.identity;
        }
        if (player != null) player.CanMove = true;
        foreach (var m in Monster.All) m.Unfreeze();
        var cur = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        if (cur != null) cur.Unfreeze();
    }

    private void BuildOverlay()
    {
        if (overlayRoot != null) return;
        overlayRoot = new GameObject("FinDePartie", typeof(Canvas), typeof(CanvasScaler));
        var canvas = overlayRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        flash = FullScreen("Flash", new Color(.6f, 0f, 0f, 0f));
        fade = FullScreen("Fondu", new Color(0f, 0f, 0f, 0f));
        var t = new GameObject("Texte", typeof(RectTransform)).AddComponent<Text>();
        t.transform.SetParent(overlayRoot.transform, false);
        var rt = (RectTransform)t.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 64;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = new Color(.85f, .8f, .75f);
        t.text = string.Empty;
        bigText = t;
    }

    private Image FullScreen(string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(overlayRoot.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private static void SetAlpha(Image img, float a)
    {
        if (img == null) return;
        var c = img.color; c.a = a; img.color = c;
    }

    private void SetText(string s)
    {
        if (bigText != null) bigText.text = s;
    }
}
