using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Joue tous les sons du jeu. Il est créé tout seul s'il n'y en a pas dans la scène.
///   SoundManager.Play(Sfx.Footstep, position)   : son placé dans le monde (3D)
///   SoundManager.Play2D(Sfx.UiClick)            : son d'interface (partout pareil)
/// Pour mettre tes propres fichiers audio : ajoute un SoundManager dans la scène
/// et remplis "Overrides" (le son synthétisé est alors remplacé).
/// </summary>
public class SoundManager : MonoBehaviour
{
    [Serializable]
    public class SoundOverride
    {
        public Sfx id;
        [Tooltip("Plusieurs fichiers = un est choisi au hasard à chaque fois")]
        public AudioClip[] clips;
    }

    [SerializeField] private SoundOverride[] overrides;
    [SerializeField, Range(8, 64)] private int voices = 32;

    private static SoundManager instance;
    private static bool quitting;

    private readonly Dictionary<Sfx, AudioClip[]> custom = new Dictionary<Sfx, AudioClip[]>();
    private AudioSource[] pool;
    private int next;

    private static SoundManager Instance
    {
        get
        {
            if (quitting || !Application.isPlaying) return null;
            if (instance == null) instance = FindAnyObjectByType<SoundManager>();
            if (instance == null) instance = new GameObject("SoundManager").AddComponent<SoundManager>();
            return instance;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        if (overrides != null)
            foreach (SoundOverride o in overrides)
                if (o != null && o.clips != null && o.clips.Length > 0) custom[o.id] = o.clips;

        pool = new AudioSource[voices];
        for (int i = 0; i < voices; i++)
        {
            var go = new GameObject("Voix" + i);
            go.transform.SetParent(transform, false);
            pool[i] = go.AddComponent<AudioSource>();
            pool[i].playOnAwake = false;
            pool[i].dopplerLevel = 0f;
        }

        GameSettings.Apply();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        quitting = false;
        Application.quitting -= OnQuit;
        Application.quitting += OnQuit;
    }

    private static void OnQuit() => quitting = true;

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>Le son (un au hasard s'il y a des variantes).</summary>
    public static AudioClip Clip(Sfx id)
    {
        SoundManager m = Instance;
        if (m != null && m.custom.TryGetValue(id, out AudioClip[] clips))
            return clips[UnityEngine.Random.Range(0, clips.Length)];
        return SoundSynth.Get(id, UnityEngine.Random.Range(0, SoundSynth.VariantCount(id)));
    }

    /// <summary>Joue un son dans le monde. maxDistance = au-delà, on ne l'entend plus.</summary>
    public static void Play(Sfx id, Vector3 position, float volume = 1f, float maxDistance = 25f, float pitchJitter = 0.06f)
    {
        if (Net.Relaying) Net.SendSound?.Invoke(id, position, volume, maxDistance);   // coop : son de l'IA du monstre, joué aussi chez l'invité
        SoundManager m = Instance;
        if (m == null) return;
        AudioSource src = m.NextVoice();
        src.transform.position = position;
        src.spatialBlend = 1f;
        Configure3D(src, maxDistance);
        PlayOn(src, id, volume, 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter));
    }

    /// <summary>Joue un son « dans la tête » du joueur (interface, musique, cœur).</summary>
    public static void Play2D(Sfx id, float volume = 1f, float pitch = 1f)
    {
        if (Net.ApplyingRemote) return;   // coop : son « dans la tête » de l'autre joueur
        SoundManager m = Instance;
        if (m == null) return;
        AudioSource src = m.NextVoice();
        src.spatialBlend = 0f;
        PlayOn(src, id, volume, pitch);
    }

    /// <summary>Ajoute une source en boucle sur un objet (souffle du monstre, grincement...). Elle ne joue pas encore.</summary>
    public static AudioSource CreateLoop(Sfx id, GameObject owner, float volume, bool spatial, float maxDistance = 20f)
    {
        AudioSource src = owner.AddComponent<AudioSource>();
        src.clip = Clip(id);
        src.loop = true;
        src.playOnAwake = false;
        src.volume = volume;
        src.dopplerLevel = 0f;
        src.spatialBlend = spatial ? 1f : 0f;
        if (spatial) Configure3D(src, maxDistance);
        return src;
    }

    private static void Configure3D(AudioSource src, float maxDistance)
    {
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 1f;
        src.maxDistance = Mathf.Max(2f, maxDistance);
    }

    private static void PlayOn(AudioSource src, Sfx id, float volume, float pitch)
    {
        src.clip = Clip(id);
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch;
        src.loop = false;
        src.Play();
    }

    private AudioSource NextVoice()
    {
        // On prend une voix libre ; sinon la plus ancienne.
        for (int i = 0; i < pool.Length; i++)
        {
            int index = (next + i) % pool.Length;
            if (!pool[index].isPlaying)
            {
                next = (index + 1) % pool.Length;
                return pool[index];
            }
        }
        AudioSource oldest = pool[next];
        next = (next + 1) % pool.Length;
        return oldest;
    }
}
