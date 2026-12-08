using System;
using UnityEngine;

/// <summary>
/// Rituel du miroir (consignes section 7). 1 rituel = brûler 1 photo de famille, 6 en tout.
/// 1) poser la photo sur SON réceptacle (PhotoReceptacle) ;
/// 2) bougie allumée au feu de camp du jardin (bruit très fort), elle tient 2 min (CandleBurn) ;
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

    private void Start() => UpdateObjective();

    private void UpdateObjective()
    {
        if (HasMirror) { HUD.Objective("Montre son reflet au vrai loup (clic droit)"); return; }
        if (MirrorComplete) { HUD.Objective("Le miroir est complet : prends-le sur son socle"); return; }
        string carried = ShardsCarried > 0 ? $" (+{ShardsCarried} à poser)" : "";
        HUD.Objective($"Photos brûlées : {BooksBurned} / {booksToWin}   Miroir : {ShardsPlaced} / {booksToWin}{carried}");
    }

    /// <summary>Allume au feu de camp une bougie de l'inventaire (plus d'allumettes depuis le 25/11/2026).</summary>
    public bool LightCandleAtFire(Inventory inv, GameObject who)
    {
        int candle = inv.IndexOf(ItemType.Candle);
        if (candle < 0) { HUD.Message("Il te faut une bougie à allumer."); return false; }
        if (litCandleItem == null) { Debug.LogError("RitualManager : 'Bougie allumée' non assignée.", this); return false; }

        inv.SetAt(candle, litCandleItem);   // CandleBurn démarre ses 2 minutes
        inv.Select(candle);
        SoundManager.Play(Sfx.FlashlightClick, who.transform.position, .8f, 10f, .3f);
        NoiseSystem.MakeNoise(who.transform.position, lightCandleNoise, who);
        HUD.Message("La bougie s'allume. Elle tiendra 2 minutes : vite, une photo posée sur son réceptacle.", 4f);
        return true;
    }

    public bool HasLitCandle(Inventory inv) => inv != null && inv.IndexOf(ItemType.LitCandle) >= 0;

    /// <summary>Brûle la photo posée sur ce réceptacle avec la bougie allumée de l'inventaire.</summary>
    public bool TryBurnPhoto(PhotoReceptacle receptacle, Inventory inv, GameObject who)
    {
        if (receptacle == null) return false;
        int lit = inv != null ? inv.IndexOf(ItemType.LitCandle) : -1;
        if (lit < 0) { HUD.Message("Il faut une bougie allumée pour brûler la photo."); return false; }

        inv.RemoveAt(lit);
        if (SpawnManager.Instance != null) SpawnManager.Instance.OnCandleUsed();   // une nouvelle bougie apparaît ailleurs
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
