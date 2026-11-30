using UnityEngine;

// Textures des tableaux effrayants et des tapisseries (provisoires, en attendant des modèles Blender) :
// générées une fois par code et enregistrées dans Assets/World/Textures.
//  - Portrait : vieux portrait sombre, orbites vides, petites pupilles rouges, bouche qui coule
//  - Famille  : photo de famille sépia, visages rayés en rouge
//  - Loup     : forêt la nuit, troncs noirs, paires d'yeux jaunes
//  - Dessin   : dessin d'enfant au crayon : loup noir aux dents rouges, bonhomme qui pleure
//  - Tapisserie : damas rouge sombre délavé, motif d'yeux, taches d'humidité
public static class CreepyArt
{
    public static Texture2D Generate(string kind)
    {
        int w = kind == "Tapisserie" ? 384 : 320, h = kind == "Tapisserie" ? 512 : 420;
        var px = new Color[w * h];
        var rng = new System.Random(kind.GetHashCode());
        switch (kind)
        {
            case "Portrait": Portrait(px, w, h, rng); break;
            case "Famille": Family(px, w, h, rng); break;
            case "Loup": Wolf(px, w, h, rng); break;
            case "Dessin": Drawing(px, w, h, rng); break;
            default: Tapestry(px, w, h, rng); break;
        }
        if (kind != "Tapisserie" && kind != "Dessin") Frame(px, w, h);
        Grime(px, w, h, rng, kind == "Dessin" ? .25f : .5f);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    static void Set(Color[] px, int w, int h, int x, int y, Color c, float a = 1f)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return;
        px[y * w + x] = Color.Lerp(px[y * w + x], c, a);
    }

    static void Ellipse(Color[] px, int w, int h, float cx, float cy, float rx, float ry, Color c, float soft = 2f)
    {
        for (int y = (int)(cy - ry - soft); y <= cy + ry + soft; y++)
            for (int x = (int)(cx - rx - soft); x <= cx + rx + soft; x++)
            {
                float d = Mathf.Sqrt(Sq((x - cx) / rx) + Sq((y - cy) / ry));
                float a = Mathf.Clamp01((1f - d) * Mathf.Min(rx, ry) / soft + .5f);
                if (a > 0f) Set(px, w, h, x, y, c, a * c.a);
            }
    }

    static void Line(Color[] px, int w, int h, Vector2 a, Vector2 b, float th, Color c)
    {
        int n = (int)(Vector2.Distance(a, b) * 2f) + 1;
        for (int i = 0; i <= n; i++)
        {
            var p = Vector2.Lerp(a, b, i / (float)n);
            Ellipse(px, w, h, p.x, p.y, th, th, c, 1f);
        }
    }

    static float Sq(float v) => v * v;

    static void Fill(Color[] px, int w, int h, System.Func<int, int, Color> f)
    {
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
    }

    static void Portrait(Color[] px, int w, int h, System.Random rng)
    {
        Fill(px, w, h, (x, y) =>
        {
            float v = 1f - Vector2.Distance(new Vector2(x, y), new Vector2(w * .5f, h * .55f)) / (h * .7f);
            return new Color(.12f, .08f, .05f) * (.4f + v * .8f) + new Color(0, 0, 0, 1);
        });
        // épaules et habit noir
        Ellipse(px, w, h, w * .5f, h * .08f, w * .45f, h * .25f, new Color(.03f, .02f, .02f));
        // cou et visage pâle, trop allongé
        Ellipse(px, w, h, w * .5f, h * .3f, w * .08f, h * .1f, new Color(.55f, .5f, .42f));
        Ellipse(px, w, h, w * .5f, h * .55f, w * .19f, h * .25f, new Color(.66f, .6f, .5f), 6f);
        // cheveux
        Ellipse(px, w, h, w * .5f, h * .74f, w * .22f, h * .12f, new Color(.05f, .04f, .03f), 5f);
        // orbites vides et pupilles rouges
        foreach (float dx in new[] { -.075f, .075f })
        {
            Ellipse(px, w, h, w * (.5f + dx), h * .6f, w * .05f, h * .045f, new Color(.02f, .01f, .01f), 3f);
            Ellipse(px, w, h, w * (.5f + dx), h * .6f, 2.2f, 2.2f, new Color(.9f, .05f, .03f), 1f);
        }
        // bouche noire qui coule
        Ellipse(px, w, h, w * .5f, h * .42f, w * .07f, h * .03f, new Color(.04f, .01f, .01f), 2f);
        for (int i = 0; i < 4; i++)
        {
            float x = w * (.46f + i * .027f);
            Line(px, w, h, new Vector2(x, h * .41f), new Vector2(x + (float)rng.NextDouble() * 3f, h * (.30f - (float)rng.NextDouble() * .12f)), 1.4f, new Color(.25f, .02f, .02f, .9f));
        }
    }

    static void Family(Color[] px, int w, int h, System.Random rng)
    {
        Fill(px, w, h, (x, y) => new Color(.55f, .45f, .3f) * (.75f + .25f * Mathf.PerlinNoise(x * .02f, y * .02f)) + new Color(0, 0, 0, 1));
        float[] xs = { .2f, .4f, .6f, .8f };
        float[] hs = { .55f, .6f, .38f, .32f };
        for (int i = 0; i < 4; i++)
        {
            float cx = w * xs[i], top = h * hs[i] + h * .1f;
            Ellipse(px, w, h, cx, h * .1f + (top - h * .1f) * .4f, w * .08f, (top - h * .1f) * .45f, new Color(.2f, .15f, .1f));
            Ellipse(px, w, h, cx, top + h * .03f, w * .045f, h * .05f, new Color(.7f, .6f, .45f));
            // visage rayé
            for (int k = 0; k < 6; k++)
            {
                var a = new Vector2(cx - w * .06f + (float)rng.NextDouble() * 6f, top - h * .03f + k * 4f);
                var b = new Vector2(cx + w * .06f, top + h * .09f - k * 4f);
                Line(px, w, h, a, b, 1.3f, new Color(.55f, .03f, .03f, .9f));
            }
        }
        // silhouette du loup derrière la famille
        Ellipse(px, w, h, w * .9f, h * .55f, w * .06f, h * .3f, new Color(.05f, .04f, .03f, .85f), 8f);
        Ellipse(px, w, h, w * .89f, h * .83f, w * .05f, h * .06f, new Color(.05f, .04f, .03f, .85f), 6f);
    }

    static void Wolf(Color[] px, int w, int h, System.Random rng)
    {
        Fill(px, w, h, (x, y) => Color.Lerp(new Color(.02f, .03f, .04f), new Color(.08f, .1f, .14f), y / (float)h) + new Color(0, 0, 0, 1));
        Ellipse(px, w, h, w * .75f, h * .82f, 18f, 18f, new Color(.7f, .72f, .65f), 6f); // lune
        for (int i = 0; i < 9; i++)
        {
            float x = (float)rng.NextDouble() * w, tw = 6f + (float)rng.NextDouble() * 10f;
            for (int y = 0; y < h; y++) for (int dx = -(int)tw; dx <= tw; dx++) Set(px, w, h, (int)x + dx, y, new Color(.01f, .01f, .01f), .9f);
        }
        for (int i = 0; i < 4; i++)
        {
            float x = w * (.15f + (float)rng.NextDouble() * .7f), y = h * (.2f + (float)rng.NextDouble() * .4f);
            foreach (int s in new[] { -1, 1 }) Ellipse(px, w, h, x + s * 6f, y, 3f, 2f, new Color(1f, .8f, .2f), 1f);
        }
    }

    static void Drawing(Color[] px, int w, int h, System.Random rng)
    {
        Fill(px, w, h, (x, y) => new Color(.86f, .83f, .74f) + new Color(0, 0, 0, 1));
        var black = new Color(.05f, .05f, .06f, .9f);
        // loup : grand corps gribouillé
        for (int i = 0; i < 80; i++)
        {
            var a = new Vector2(w * .55f + (float)(rng.NextDouble() - .5) * w * .4f, h * .25f + (float)rng.NextDouble() * h * .5f);
            var b = a + new Vector2((float)(rng.NextDouble() - .5) * 40f, (float)(rng.NextDouble() - .5) * 40f);
            Line(px, w, h, a, b, 1.2f, black);
        }
        // tête, yeux, dents rouges
        Ellipse(px, w, h, w * .55f, h * .8f, w * .16f, h * .1f, black, 2f);
        Ellipse(px, w, h, w * .5f, h * .82f, 4f, 4f, new Color(.9f, .1f, .05f), 1f);
        Ellipse(px, w, h, w * .6f, h * .82f, 4f, 4f, new Color(.9f, .1f, .05f), 1f);
        for (int i = 0; i < 7; i++)
            Line(px, w, h, new Vector2(w * (.45f + i * .03f), h * .75f), new Vector2(w * (.46f + i * .03f), h * .7f), 1.5f, new Color(.85f, .05f, .05f));
        // petit bonhomme bâton qui pleure
        var c = new Color(.15f, .25f, .7f, .9f);
        Ellipse(px, w, h, w * .16f, h * .45f, 12f, 12f, c, 1.5f);
        Ellipse(px, w, h, w * .16f, h * .45f, 9f, 9f, new Color(.86f, .83f, .74f), 1f);
        Line(px, w, h, new Vector2(w * .16f, h * .42f), new Vector2(w * .16f, h * .25f), 1.5f, c);
        Line(px, w, h, new Vector2(w * .16f, h * .25f), new Vector2(w * .1f, h * .12f), 1.5f, c);
        Line(px, w, h, new Vector2(w * .16f, h * .25f), new Vector2(w * .22f, h * .12f), 1.5f, c);
        Line(px, w, h, new Vector2(w * .08f, h * .36f), new Vector2(w * .24f, h * .36f), 1.5f, c);
        Line(px, w, h, new Vector2(w * .14f, h * .44f), new Vector2(w * .14f, h * .39f), 1f, new Color(.2f, .5f, .9f));
    }

    static void Tapestry(Color[] px, int w, int h, System.Random rng)
    {
        Fill(px, w, h, (x, y) =>
        {
            // damas : losanges répétés, chacun avec un « œil » au centre
            float u = (x % 64) / 64f - .5f, v = (y % 80) / 80f - .5f;
            float d = Mathf.Abs(u) + Mathf.Abs(v);
            var baseC = new Color(.28f, .05f, .06f);
            if (d > .42f && d < .47f) baseC = new Color(.45f, .3f, .12f);           // filet doré
            float eye = Sq(u / .2f) + Sq(v / .08f);
            if (eye < 1f) baseC = new Color(.55f, .5f, .4f);                         // blanc de l'œil
            if (Sq(u / .05f) + Sq(v / .05f) < 1f) baseC = new Color(.05f, .02f, .02f); // pupille
            float n = Mathf.PerlinNoise(x * .015f, y * .015f);
            return baseC * (.6f + .5f * n) + new Color(0, 0, 0, 1);
        });
        // franges en bas
        for (int x = 0; x < w; x += 4) Line(px, w, h, new Vector2(x, 0), new Vector2(x + 1, 14), .8f, new Color(.4f, .3f, .15f));
    }

    static void Frame(Color[] px, int w, int h)
    {
        int b = 14;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(w - 1 - x, h - 1 - y));
                if (d < b) px[y * w + x] = new Color(.18f, .12f, .06f) * (.6f + .4f * Mathf.Sin(d * .6f)) + new Color(0, 0, 0, 1);
            }
    }

    // Saleté, taches d'humidité, craquelures
    static void Grime(Color[] px, int w, int h, System.Random rng, float amount)
    {
        float ox = (float)rng.NextDouble() * 100f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(ox + x * .03f, y * .03f);
                float k = 1f - amount * Mathf.Clamp01(n - .45f) * 1.6f;
                var c = px[y * w + x];
                px[y * w + x] = new Color(c.r * k, c.g * k * .97f, c.b * k * .9f, 1f);
            }
    }
}
