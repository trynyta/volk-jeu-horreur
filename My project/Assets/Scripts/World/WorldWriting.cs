using TMPro;
using UnityEngine;

/// <summary>
/// Écrit présent dans le monde du jeu (tags sur les murs, lettres trouvées) avec la police « sang qui coule »
/// (consigne 25/11/2026) : Nosifer (libre, OFL), sauf si l'auteur fournit Homicide Effect
/// (déposer HomicideEffect.ttf dans Assets/Resources/Fonts : elle est prise en priorité).
/// Mode « enfant » (consigne 25/11/2026) : grandes lettres très espacées et mal formées, comme écrites
/// par un enfant (chaque lettre penche, change de taille, monte ou descend ; certaines sont à l'envers).
/// La police du tutoriel / de l'interface ne change pas.
/// </summary>
[ExecuteAlways]
public class WorldWriting : MonoBehaviour
{
    [TextArea] public string text = "IL T'ATTEND";
    public float size = 1.2f;
    public Color color = new Color(.55f, .02f, .02f, .95f);
    [Tooltip("Écriture d'enfant : lettres séparées, espacées et mal formées")]
    public bool childish;
    [Tooltip("Mode enfant : distance entre deux lettres (m)")]
    public float letterSpacing = .5f;
    [Tooltip("Mode enfant : graine du tirage (forme des lettres)")]
    public int seed;

    private static TMP_FontAsset font;
    private TextMeshPro tmp;
    [SerializeField, HideInInspector] private string builtKey;

    /// <summary>Police des écrits du monde (créée une fois, dynamique).</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            if (font != null) return font;
            Font ttf = Resources.Load<Font>("Fonts/HomicideEffect");
            if (ttf == null) ttf = Resources.Load<Font>("Fonts/Nosifer-Regular");
            if (ttf != null) font = TMP_FontAsset.CreateFontAsset(ttf);
            return font;
        }
    }

    private void OnEnable() => Refresh();
    private void OnValidate() { if (!childish) Refresh(); }

    public void Refresh()
    {
        if (childish) { RefreshChildish(); return; }
        if (tmp == null) tmp = GetComponent<TextMeshPro>();
        if (tmp == null) tmp = gameObject.AddComponent<TextMeshPro>();
        if (Font != null) tmp.font = Font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, size * 4f), size * 2f);
    }

    // Lettres que les enfants écrivent souvent à l'envers
    private const string Mirrorable = "NSRZEJKC";

    private void RefreshChildish()
    {
        string key = $"{text}|{size}|{letterSpacing}|{seed}|{color}";
        if (builtKey == key && transform.childCount > 0) return;
        builtKey = key;
        var own = GetComponent<TextMeshPro>();
        if (own != null) { if (Application.isPlaying) Destroy(own); else DestroyImmediate(own); }
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        }

        var rnd = new System.Random(seed * 7919 + text.Length);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // une ligne par retour à la ligne (un mot par ligne pour les longs tags)
        string[] lines = text.Contains("\n") ? text.Split('\n') : new[] { text };
        float lineH = letterSpacing * 1.25f;
        float y0 = (lines.Length - 1) * lineH / 2f;
        for (int li = 0; li < lines.Length; li++)
        {
            string line = lines[li];
            float x = -(line.Length - 1) * letterSpacing / 2f;
            float drift = R(-.025f, .025f);               // la ligne monte ou descend un peu
            for (int i = 0; i < line.Length; i++, x += letterSpacing * R(.92f, 1.06f))
            {
                char ch = line[i];
                if (ch == ' ') continue;
                var go = new GameObject("L_" + ch);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(x, y0 - li * lineH + drift * i + R(-.07f, .07f), 0f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, R(-20f, 20f));
                float s = R(.75f, 1.3f);
                bool mirror = Mirrorable.IndexOf(ch) >= 0 && rnd.NextDouble() < .15;
                go.transform.localScale = new Vector3(mirror ? -s : s, s * R(.85f, 1.25f), 1f);
                var t = go.AddComponent<TextMeshPro>();
                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
                if (Font != null) t.font = Font;
                t.text = ch.ToString();
                t.fontSize = size;
                var c = color; c.a *= R(.75f, 1f);
                t.color = c;
                t.alignment = TextAlignmentOptions.Center;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.rectTransform.sizeDelta = new Vector2(letterSpacing * 1.5f, letterSpacing * 1.5f);
            }
        }
    }

    /// <summary>Crée un écrit dans le monde (position, rotation : le texte se lit vers -Z local... comme un mur).</summary>
    public static WorldWriting Create(string text, Vector3 pos, Quaternion rot, float size, Transform parent = null)
    {
        var go = new GameObject("Ecrit_" + text.Split(' ')[0]);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(pos, rot);
        var w = go.AddComponent<WorldWriting>();
        w.text = text; w.size = size;
        w.Refresh();
        return w;
    }
}
