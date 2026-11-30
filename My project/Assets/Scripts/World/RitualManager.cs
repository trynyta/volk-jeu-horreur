using System;
using UnityEngine;

/// <summary>
/// Rituel du miroir (consignes section 7). 1 rituel = brûler 1 photo de famille, 6 en tout.
/// 1) poser la photo sur SON réceptacle (PhotoReceptacle) ;
/// 2) bougie allumée au feu de camp du jardin (plus d'allumettes, 25/11/2026), elle tient 2 min ;
/// 3) bougie allumée sur la photo posée → elle brûle (bruit très fort), le réceptacle donne un morceau de miroir ;
/// 4) les morceaux se posent sur le socle (MirrorPedestal) ; à 6, le miroir est complet et le joueur le prend ;
/// 5) fin : montrer son reflet au vrai monstre (PlayerMirror) → victoire.
/// À chaque rituel, une nouvelle photo apparaît (SpawnManager), jusqu'à 6.
///
/// Noms gardés de l'ancien système (livres) pour ne rien casser : BooksBurned = rituels accomplis,
/// OnBookBurned = un rituel vient d'être accompli (le monstre apparaît au 1er et devient plus dangereux ensuite).
/// </summary>
public class RitualManager : MonoBehaviour
{
    public static RitualManager Instance { get; private set; }

    [Tooltip("Nombre de rituels (photos) = nombre de morceaux du miroir")]
    [SerializeField] private int booksToWin = 6;
    [SerializeField] private ItemData litCandleItem;

    [Header("Bruit (rituel = très fort, entendu de très loin)")]
    [SerializeField] private float lightCandleNoise = 30f;
    [SerializeField] private float burnBookNoise = 40f;

    [Header("Photo qui brûle")]
    [SerializeField] private float burnDuration = 2.5f;

    /// <summary>Rituels accomplis (photos brûlées).</summary>
    public int BooksBurned { get; private set; }
    public int BooksToWin => booksToWin;
    public bool AllBurned => BooksBurned >= booksToWin;
    public float BurnDuration => burnDuration;

    /// <summary>Morceaux ramassés mais pas encore posés sur le socle (hors inventaire).</summary>
    public int ShardsCarried { get; private set; }
    /// <summary>Morceaux posés sur le socle.</summary>
    public int ShardsPlaced { get; private set; }
    public int ShardsToComplete => booksToWin;
    public bool MirrorComplete => ShardsPlaced >= booksToWin;
    /// <summary>Le joueur a pris le miroir complet : il peut le montrer au monstre.</summary>
    public bool HasMirror { get; private set; }

    /// <summary>Un rituel vient d'être accompli (nombre total, 1 à 6).</summary>
    public event Action<int> OnBookBurned;
    /// <summary>Les 6 photos sont brûlées (la victoire, elle, vient du reflet).</summary>
    public event Action OnAllBooksBurned;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        UpdateObjective();
        // Tutoriel (consigne 25/11/2026) : bougies + feu de camp, plus d'allumettes
        HUD.Message("Trouve des bougies dans la maison et allume-les au feu de camp. Une bougie allumée tient 2 minutes.", 7f);
    }

    private void UpdateObjective()
    {
        if (HasMirror) { HUD.Objective("Montre son reflet au vrai loup (clic droit)"); return; }
        if (MirrorComplete) { HUD.Objective("Le miroir est complet : prends-le sur son socle"); return; }
        string carried = ShardsCarried > 0 ? $" (+{ShardsCarried} à poser)" : "";
        HUD.Objective($"Photos brûlées : {BooksBurned} / {booksToWin}   Miroir : {ShardsPlaced} / {booksToWin}{carried}");
    }

    [Header("Bougie allumée (consigne 25/11/2026)")]
    [Tooltip("Une bougie allumée s'éteint au bout de ce temps (secondes) et elle est perdue")]
    [SerializeField] private float candleLifetime = 120f;
    [Tooltip("Pendant ces dernières secondes, la flamme faiblit et vacille")]
    [SerializeField] private float candleWarning = 15f;

    // Heure d'extinction de chaque bougie allumée portée (la plus ancienne d'abord)
    private readonly System.Collections.Generic.List<float> candleEnds = new System.Collections.Generic.List<float>();
    private Inventory trackedInv;

    /// <summary>0..1 : force de la flamme de la bougie allumée la plus ancienne (1 = normale, baisse les 15 dernières s).</summary>
    public float CandleStrength01
    {
        get
        {
            if (candleEnds.Count == 0) return 1f;
            float left = candleEnds[0] - Time.time;
            return left >= candleWarning ? 1f : Mathf.Clamp01(left / candleWarning);
        }
    }

    /// <summary>Allume une bougie de l'inventaire au feu de camp. Plus d'allumettes (consigne 25/11/2026).</summary>
    public bool TryLightCandleAtFire(Inventory inv, GameObject who)
    {
        int candle = inv != null ? inv.IndexOf(ItemType.Candle) : -1;
        if (candle < 0) { HUD.Message("Il te faut une bougie."); return false; }
        if (litCandleItem == null) { Debug.LogError("RitualManager : 'Bougie allumée' non assignée.", this); return false; }

        inv.SetAt(candle, litCandleItem);
        trackedInv = inv;
        candleEnds.Add(Time.time + candleLifetime);
        SoundManager.Play(Sfx.FlashlightClick, who.transform.position, .8f, 10f, .3f);
        NoiseSystem.MakeNoise(who.transform.position, lightCandleNoise, who);
        HUD.Message($"La bougie s'allume. Elle tiendra {Mathf.RoundToInt(candleLifetime / 60f)} minutes... vite, une photo.", 3f);
        return true;
    }

    /// <summary>Ancien appel (allumette) : renvoie vers le feu de camp.</summary>
    public bool TryLightCandle(Inventory inv, GameObject who)
    {
        HUD.Message("Allume la bougie au feu de camp, dans le jardin.");
        return false;
    }

    private void Update()
    {
        if (trackedInv == null || candleEnds.Count == 0) return;
        // Bougie allumée utilisée (photo brûlée) ou lâchée : on oublie son minuteur
        int lit = 0;
        for (int i = 0; i < trackedInv.SlotCount; i++)
        {
            var it = trackedInv.GetItem(i);
            if (it != null && it.type == ItemType.LitCandle) lit++;
        }
        while (candleEnds.Count > lit) candleEnds.RemoveAt(0);

        // Bougie éteinte : elle est perdue, une nouvelle apparaît ailleurs
        if (candleEnds.Count > 0 && Time.time >= candleEnds[0])
        {
            candleEnds.RemoveAt(0);
            int idx = trackedInv.IndexOf(ItemType.LitCandle);
            if (idx >= 0) trackedInv.RemoveAt(idx);
            HUD.Message("La bougie s'est éteinte. Elle est perdue.", 3f);
            if (SpawnManager.Instance != null) SpawnManager.Instance.OnCandleUsed();
        }
    }

    public bool HasLitCandle(Inventory inv) => inv != null && inv.IndexOf(ItemType.LitCandle) >= 0;

    /// <summary>Brûle la photo posée sur ce réceptacle avec la bougie allumée de l'inventaire.</summary>
    public bool TryBurnPhoto(PhotoReceptacle receptacle, Inventory inv, GameObject who)
    {
        if (receptacle == null) return false;
        int lit = inv != null ? inv.IndexOf(ItemType.LitCandle) : -1;
        if (lit < 0) { HUD.Message("Il faut une bougie allumée pour brûler la photo."); return false; }

        inv.RemoveAt(lit);
        if (candleEnds.Count > 0) candleEnds.RemoveAt(0);
        if (SpawnManager.Instance != null) SpawnManager.Instance.OnCandleUsed(); // bougie utilisée → une nouvelle apparaît
        NoiseSystem.MakeNoise(receptacle.transform.position, burnBookNoise, who);
        SoundManager.Play(Sfx.AltarDeposit, receptacle.transform.position, 1f, 40f, 0f);
        receptacle.Burn(burnDuration, OnRitualDone);
        return true;
    }

    /// <summary>ANCIEN SYSTÈME (livres) : gardé pour les anciens tests, plus utilisé en jeu.</summary>
    public bool TryBurn(Book book, Inventory inv, GameObject who)
    {
        if (book == null || book.IsBurning) return false;
        int lit = inv != null ? inv.IndexOf(ItemType.LitCandle) : -1;
        if (lit < 0) { HUD.Message("Il faut une bougie allumée."); return false; }
        inv.RemoveAt(lit);
        NoiseSystem.MakeNoise(book.transform.position, burnBookNoise, who);
        book.Burn(burnDuration, () => { OnRitualDone(); ShardsPlaced++; });
        return true;
    }

    /// <summary>Le joueur prend le morceau de miroir sorti d'un réceptacle.</summary>
    public void TakeShard()
    {
        ShardsCarried++;
        SoundManager.Play2D(Sfx.Pickup, .7f, 1.3f);
        HUD.Message("Morceau de miroir ramassé. Pose-le sur le socle du miroir.", 3f);
        UpdateObjective();
    }

    /// <summary>Pose sur le socle tous les morceaux portés.</summary>
    public bool DepositShards()
    {
        if (ShardsCarried <= 0) return false;
        ShardsPlaced = Mathf.Min(booksToWin, ShardsPlaced + ShardsCarried);
        ShardsCarried = 0;
        SoundManager.Play2D(Sfx.ItemUse, .7f, .9f);
        HUD.Message(MirrorComplete
            ? "Le dernier morceau s'emboîte. Le miroir est complet... prends-le."
            : $"Morceau posé. Miroir : {ShardsPlaced} / {booksToWin}.", 4f);
        UpdateObjective();
        return true;
    }

    /// <summary>Prend le miroir complet sur le socle.</summary>
    public bool TakeMirror(GameObject who)
    {
        if (!MirrorComplete || HasMirror) return false;
        HasMirror = true;
        if (who != null && who.GetComponent<PlayerMirror>() == null) who.AddComponent<PlayerMirror>();
        SoundManager.Play2D(Sfx.Pickup, .8f, .8f);
        UpdateObjective();
        return true;
    }

    /// <summary>
    /// TEMPORAIRE (test) : fait comme si 'count' rituels étaient déjà accomplis (morceaux déjà sur le socle).
    /// Le monstre apparaît et prend le bon niveau (événements normaux).
    /// </summary>
    public void TestSkipBooks(int count)
    {
        count = Mathf.Clamp(count, 0, booksToWin - 1);
        while (BooksBurned < count)
        {
            BooksBurned++;
            ShardsPlaced++;
            OnBookBurned?.Invoke(BooksBurned);
        }
        UpdateObjective();
        Debug.Log($"[Rituel] TEST : départ avec {BooksBurned} rituels déjà accomplis.");
    }

    private void OnRitualDone()
    {
        BooksBurned++;
        UpdateObjective();
        // Consigne 25/11/2026 : progression affichée quelques secondes seulement, puis fondu
        HUD.ShowProgress($"Rituel {BooksBurned} / {booksToWin}", 4f);
        Debug.Log($"[Rituel] Photo brûlée : {BooksBurned}/{booksToWin}");
        OnBookBurned?.Invoke(BooksBurned);

        if (AllBurned)
        {
            HUD.Message("La dernière photo se consume. Ramasse le morceau et complète le miroir.", 5f);
            OnAllBooksBurned?.Invoke();
        }
        else
        {
            HUD.Message($"Rituel {BooksBurned}/{booksToWin} accompli. Prends le morceau de miroir... une autre photo attend quelque part.", 4f);
            if (SpawnManager.Instance != null) SpawnManager.Instance.OnRitualDone();
        }
    }
}
