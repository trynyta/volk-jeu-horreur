using System;
using UnityEngine;

/// <summary>
/// Rituels (consignes section 7) : 1 rituel = brûler 1 livre, 6 pour gagner.
/// 1) allumette + bougie → bougie allumée (bruit très fort) ;
/// 2) bougie allumée + livre (E sur le livre) → le livre brûle (bruit très fort), la bougie est consommée ;
/// 3) un nouveau livre apparaît ailleurs (SpawnManager), jusqu'à 6 livres au total.
/// Les autres systèmes (monstre, progression, victoire) écoutent OnBookBurned / OnAllBooksBurned.
/// </summary>
public class RitualManager : MonoBehaviour
{
    public static RitualManager Instance { get; private set; }

    [SerializeField] private int booksToWin = 6;
    [SerializeField] private ItemData litCandleItem;

    [Header("Bruit (rituel = très fort, entendu de très loin)")]
    [SerializeField] private float lightCandleNoise = 30f;
    [SerializeField] private float burnBookNoise = 40f;

    [Header("Livre qui brûle")]
    [SerializeField] private float burnDuration = 2.5f;

    public int BooksBurned { get; private set; }
    public int BooksToWin => booksToWin;
    public bool AllBurned => BooksBurned >= booksToWin;
    public float BurnDuration => burnDuration;

    /// <summary>Nombre de livres brûlés (1 à 6), appelé quand un livre a fini de brûler.</summary>
    public event Action<int> OnBookBurned;
    public event Action OnAllBooksBurned;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start() => UpdateObjective();

    private void UpdateObjective() => HUD.Objective($"Livres brûlés : {BooksBurned} / {booksToWin}");

    /// <summary>Allume une bougie de l'inventaire avec une allumette (les deux doivent y être).</summary>
    public bool TryLightCandle(Inventory inv, GameObject who)
    {
        int candle = inv.IndexOf(ItemType.Candle);
        int match = inv.IndexOf(ItemType.Match);
        if (candle < 0) { HUD.Message("Il te faut une bougie."); return false; }
        if (match < 0) { HUD.Message("Il te faut une allumette."); return false; }
        if (litCandleItem == null) { Debug.LogError("RitualManager : 'Bougie allumée' non assignée.", this); return false; }

        inv.SetAt(candle, litCandleItem);
        inv.RemoveAt(match);
        SoundManager.Play(Sfx.FlashlightClick, who.transform.position, .8f, 10f, .3f);
        NoiseSystem.MakeNoise(who.transform.position, lightCandleNoise, who);
        HUD.Message("La bougie s'allume... trouve un livre.", 3f);
        return true;
    }

    public bool HasLitCandle(Inventory inv) => inv != null && inv.IndexOf(ItemType.LitCandle) >= 0;

    /// <summary>Brûle le livre avec la bougie allumée de l'inventaire.</summary>
    public bool TryBurn(Book book, Inventory inv, GameObject who)
    {
        if (book == null || book.IsBurning) return false;
        int lit = inv != null ? inv.IndexOf(ItemType.LitCandle) : -1;
        if (lit < 0) { HUD.Message("Il faut une bougie allumée pour brûler le livre."); return false; }

        inv.RemoveAt(lit);
        NoiseSystem.MakeNoise(book.transform.position, burnBookNoise, who);
        SoundManager.Play(Sfx.AltarDeposit, book.transform.position, 1f, 40f, 0f);
        book.Burn(burnDuration, () => OnBurned(book));
        return true;
    }

    /// <summary>
    /// TEMPORAIRE (test) : fait comme si 'count' livres étaient déjà brûlés.
    /// Le monstre apparaît et prend le bon niveau (événements normaux), sans faire apparaître de nouveau livre.
    /// </summary>
    public void TestSkipBooks(int count)
    {
        count = Mathf.Clamp(count, 0, booksToWin - 1);
        while (BooksBurned < count)
        {
            BooksBurned++;
            OnBookBurned?.Invoke(BooksBurned);
        }
        UpdateObjective();
        Debug.Log($"[Rituel] TEST : départ avec {BooksBurned} livres déjà brûlés.");
    }

    private void OnBurned(Book book)
    {
        BooksBurned++;
        UpdateObjective();
        Debug.Log($"[Rituel] Livre brûlé : {BooksBurned}/{booksToWin}");
        OnBookBurned?.Invoke(BooksBurned);

        if (AllBurned)
        {
            HUD.Message("Le dernier livre se consume. Le silence tombe sur la maison...", 5f);
            OnAllBooksBurned?.Invoke();
        }
        else
        {
            HUD.Message($"Rituel {BooksBurned}/{booksToWin} accompli. Un autre livre est apparu quelque part...", 4f);
            if (SpawnManager.Instance != null) SpawnManager.Instance.SpawnBook();
        }
    }
}
