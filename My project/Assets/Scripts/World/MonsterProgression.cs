using System;
using UnityEngine;

/// <summary>Humeur du monstre, tirée au hasard en début de partie (consignes section 8).</summary>
public enum MonsterMood { Chasseur, Rodeur, Trompeur }

/// <summary>
/// Progression du monstre selon le nombre de livres brûlés (consignes section 8).
/// Une ligne par niveau 1 à 5 (0 = monstre absent, 6 = vaincu).
/// Seules les durées de la croix (30 s → 5 s) viennent de l'auteur ; le reste = propositions à régler en test.
/// Asset : Assets/World/Data/ProgressionMonstre.asset (créé par le générateur de scène).
/// </summary>
[CreateAssetMenu(fileName = "ProgressionMonstre", menuName = "Horreur/Progression du monstre")]
public class MonsterProgression : ScriptableObject
{
    [Serializable]
    public class Level
    {
        [Tooltip("Comportement (texte de la table des consignes)")]
        public string behaviour = "Calme, erre, attrape si proche";
        [Tooltip("Multiplicateur de vitesse du monstre")]
        public float speedMultiplier = 1f;
        [Tooltip("Nombre max de clones en même temps")]
        public int maxClones = 1;
        [Tooltip("Durée de vie max d'un clone (s)")]
        public float cloneLifetime = 6f;
        [Tooltip("Étourdissement par la croix (s)")]
        public float crossStun = 30f;
        [Tooltip("Étourdissement par la mine ET durée du ralentissement par le piège à loup (s)")]
        public float mineStunAndTrapSlow = 20f;
        [Tooltip("Ouïe : 1 = entend un bruit jusqu'à son rayon")]
        public float hearingMultiplier = 1f;
        [Tooltip("Vue : 1 = portées de vue normales du monstre (07/12/2026 : x1,3 par rituel depuis 0,35, forte hausse au dernier)")]
        public float sightMultiplier = 1f;
        [Tooltip("Chance de courir pendant la patrouille")]
        [Range(0f, 1f)] public float patrolRunChance = .2f;
        [Tooltip("Temps de recherche après avoir perdu le joueur (s)")]
        public float searchDuration = 10f;
        [Tooltip("Niveau 5 : chasse en permanence (va vers le joueur même sans l'entendre)")]
        public bool alwaysHunt;
        [Tooltip("Chance qu'il te poursuive quand il te voit (0 à 1). Tout près, il attrape toujours.")]
        [Range(0f, 1f)] public float chaseOnSightChance = 1f;
        [Tooltip("Poursuite : il abandonne après ce temps sans te voir (s). 0 = ne lâche jamais (08/12/2026 : début plus faible)")]
        public float chaseGiveUpTime;
        [Tooltip("Portée minimale à laquelle il entend courir = 16 m x ce facteur (08/12/2026 : début plus faible)")]
        public float runHearingFactor = 1f;
    }

    [Tooltip("Index 0 = 1 livre brûlé ... index 4 = 5 livres brûlés")]
    public Level[] levels = DefaultLevels();

    [Header("Piège à loup")]
    [Tooltip("Vitesse restante du monstre pris dans un piège (0,5 = -50 %, proposition)")]
    [Range(.05f, 1f)] public float trapSlowFactor = .5f;

    [Header("Clones")]
    [Tooltip("Vitesse d'un clone = vitesse de poursuite du monstre x ce facteur (plus rapide)")]
    public float cloneSpeedFactor = 1.4f;
    [Tooltip("Délai entre deux apparitions de clone (min, max)")]
    public Vector2 cloneInterval = new Vector2(15f, 35f);

    [Serializable]
    public class MoodSettings
    {
        [Tooltip("Humeur (tirée au hasard en début de partie)")]
        public MonsterMood mood;
        [Tooltip("Multiplicateur de vitesse (s'ajoute à celui du niveau)")]
        public float speedMultiplier = 1f;
        [Tooltip("Multiplicateur d'ouïe (1,3 = entend 30 % plus loin)")]
        public float hearingMultiplier = 1f;
        [Tooltip("Clones max en plus (ou en moins si négatif)")]
        public int cloneDelta;
        [Tooltip("Multiplicateur de durée de vie des clones")]
        public float cloneLifetimeMultiplier = 1f;
        [Tooltip("Temps max caché avant d'être trouvé (s). 0 = valeur du joueur (1 min)")]
        public float maxHideTime;
        [Tooltip("Patrouille près des armoires et des lits")]
        public bool patrolsHidingSpots;
        [Tooltip("Hurlement au hasard entre ces deux délais (s). 0 = jamais")]
        public Vector2 howlInterval;
        [Tooltip("Sons doublés / ricanement quand un clone apparaît")]
        public bool doubledSounds;
    }

    [Header("Humeurs du monstre (consignes section 8, propositions)")]
    public MoodSettings[] moods = DefaultMoods();

    /// <summary>Progression utilisée par la partie en cours (posée par MonsterDirector).</summary>
    public static MonsterProgression Active;

    /// <summary>Humeur de la partie en cours (tirée par MonsterDirector). Null = aucune modification.</summary>
    public static MoodSettings ActiveMood;

    public static float MoodSpeed => ActiveMood != null ? ActiveMood.speedMultiplier : 1f;
    public static float MoodHearing => ActiveMood != null ? ActiveMood.hearingMultiplier : 1f;

    /// <summary>Clones max actuels = niveau + humeur (jamais négatif).</summary>
    public static int MaxClones => Mathf.Max(0, Current.maxClones + (ActiveMood != null ? ActiveMood.cloneDelta : 0));

    /// <summary>Durée de vie actuelle d'un clone = niveau x humeur.</summary>
    public static float CloneLifetime => Current.cloneLifetime * (ActiveMood != null ? ActiveMood.cloneLifetimeMultiplier : 1f);

    /// <summary>Réglages d'une humeur (table de l'asset, sinon valeurs par défaut).</summary>
    public MoodSettings GetMood(MonsterMood mood)
    {
        if (moods != null) foreach (var m in moods) if (m != null && m.mood == mood) return m;
        foreach (var m in DefaultMoods()) if (m.mood == mood) return m;
        return null;
    }

    public static MoodSettings[] DefaultMoods() => new[]
    {
        new MoodSettings { mood = MonsterMood.Chasseur, speedMultiplier = 1.15f, hearingMultiplier = 1.3f, cloneDelta = -1, cloneLifetimeMultiplier = 1f, howlInterval = new Vector2(25f, 45f) },
        new MoodSettings { mood = MonsterMood.Rodeur,   speedMultiplier = .9f,   hearingMultiplier = 1f,   cloneDelta = 0,  cloneLifetimeMultiplier = 1f, maxHideTime = 40f, patrolsHidingSpots = true },
        new MoodSettings { mood = MonsterMood.Trompeur, speedMultiplier = 1f,    hearingMultiplier = 1f,   cloneDelta = 2,  cloneLifetimeMultiplier = 1.5f, doubledSounds = true },
    };

    /// <summary>Niveau pour un nombre de livres brûlés (0 → niveau 1, au-delà de 5 → niveau 5).</summary>
    public Level Get(int booksBurned) => levels[Mathf.Clamp(booksBurned - 1, 0, levels.Length - 1)];

    /// <summary>Niveau actuel (selon RitualManager), ou les valeurs par défaut.</summary>
    public static Level Current
    {
        get
        {
            int burned = RitualManager.Instance != null ? RitualManager.Instance.BooksBurned : 1;
            return Active != null ? Active.Get(burned) : DefaultLevels()[Mathf.Clamp(burned - 1, 0, 4)];
        }
    }

    public static Level[] DefaultLevels() => new[]
    {
        // Début beaucoup plus faible (demande de l'auteur) : lent, oreille faible, poursuit rarement quand il te voit
        new Level { behaviour = "Calme, erre, attrape si proche", speedMultiplier = .6f,  maxClones = 3, cloneLifetime = 6f,  crossStun = 30f, mineStunAndTrapSlow = 20f, hearingMultiplier = .35f, sightMultiplier = .35f, patrolRunChance = 0f,   searchDuration = 6f,  chaseOnSightChance = .15f, chaseGiveUpTime = 5f, runHearingFactor = .5f },
        new Level { behaviour = "Cherche plus souvent",          speedMultiplier = .8f,  maxClones = 6, cloneLifetime = 8f,  crossStun = 24f, mineStunAndTrapSlow = 15f, hearingMultiplier = .455f, sightMultiplier = .455f, patrolRunChance = .1f,  searchDuration = 10f, chaseOnSightChance = .3f, chaseGiveUpTime = 8f, runHearingFactor = .7f },
        new Level { behaviour = "Agressif, suit les bruits",     speedMultiplier = 1.15f, maxClones = 9, cloneLifetime = 10f, crossStun = 18f, mineStunAndTrapSlow = 10f, hearingMultiplier = .59f, sightMultiplier = .59f, patrolRunChance = .3f,  searchDuration = 14f, chaseOnSightChance = .6f, chaseGiveUpTime = 14f, runHearingFactor = .85f },
        new Level { behaviour = "Très agressif, chasse",         speedMultiplier = 1.35f, maxClones = 12, cloneLifetime = 12f, crossStun = 11f, mineStunAndTrapSlow = 6f,  hearingMultiplier = .77f, sightMultiplier = .77f, patrolRunChance = .55f, searchDuration = 20f, chaseOnSightChance = .9f },
        new Level { behaviour = "En pétard, chasse en permanence", speedMultiplier = 1.6f, maxClones = 15, cloneLifetime = 15f, crossStun = 5f,  mineStunAndTrapSlow = 3f,  hearingMultiplier = 1.8f, sightMultiplier = 1.8f, patrolRunChance = .8f,  searchDuration = 25f, chaseOnSightChance = 1f, alwaysHunt = true },
    };
}
