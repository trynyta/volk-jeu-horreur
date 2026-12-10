using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Tous les sons du jeu.</summary>
public enum Sfx
{
    // Joueur
    Footstep, Jump, Land, FlashlightClick, Pickup, Drop, Throw, ItemUse,
    // Monde
    ChestCreak, ChestOpen, TrapAlarm, TrapDrain, TrapBite, Impact, AltarDeposit, AltarFake,
    // Monstre
    MonsterStep, MonsterGrowl, MonsterBreath, MonsterDeath,
    // Ambiance et musique
    AmbientDrone, AmbientCreak, Heartbeat, ChaseSting, PlayerCaught, Victory, MenuDrone,
    // Interface
    UiHover, UiClick,
    // Maison (étape 10) — ajoutés à la fin pour ne pas décaler les sons existants
    TvStatic, BoardCreak, LightSwitch,
    // Signaux de danger — ajoutés à la fin
    ChaseMusic,
    // Voix du monstre et portes réalistes — ajoutés à la fin
    MonsterVoice, DoorOpen, DoorClose,
    // Feu de camp (07/12/2026) — ajouté à la fin
    FireCrackle,
    // 09/12/2026 : meubles ouvrants, croix qui brûle, désamorçage, compteur — ajoutés à la fin
    CupboardOpen, CupboardClose, DrawerSlide, CrossBurn, TrapDisarm, FuseTrip, CarTrunk, DogWhimper,
    // 09/12/2026 soir : sons dédiés (Impact servait à tout : verre, explosion, levier, morsures) et pas selon le sol — ajoutés à la fin
    GlassBreak, Explosion, MetalClank, Chomp, CarTrunkClose, FootstepGrass, FootstepConcrete, KeyJingle, Unlock,
    // 10/12/2026 : se glisser sous un lit (tissu), poser un morceau de miroir (verre) — ajoutés à la fin
    ClothRustle, GlassPlace,
    // porte / meuble verrouillé (loquet secoué), papier posé ou ramassé
    DoorLocked, PaperPlace,
    // boire la boisson énergisante (avant : carillon « magique »)
    Drink
}

/// <summary>
/// Fabrique les sons par synthèse, sans aucun fichier audio.
/// Chaque son est calculé une seule fois puis gardé en mémoire.
/// Pour remplacer un son par un vrai fichier : SoundManager > Overrides.
/// </summary>
public static class SoundSynth
{
    public const int SampleRate = 44100;
    private const float TwoPi = Mathf.PI * 2f;

    private static readonly Dictionary<int, AudioClip> Cache = new Dictionary<int, AudioClip>();

    public static int VariantCount(Sfx id)
    {
        switch (id)
        {
            case Sfx.Footstep: case Sfx.FootstepGrass: case Sfx.FootstepConcrete: return 5;
            case Sfx.MonsterStep: return 3;
            case Sfx.AmbientCreak: return 4;
            case Sfx.Impact: return 2;
            case Sfx.Land: return 2;
            case Sfx.MonsterVoice: return 3;
            case Sfx.DoorOpen: return 2;
            case Sfx.DoorClose: return 2;
            default: return 1;
        }
    }

    /// <summary>
    /// Mixage : volume de chaque son par rapport au maximum (1 = plein volume).
    /// Pour baisser ou monter un son du jeu, change simplement sa valeur ici.
    /// </summary>
    public static float Gain(Sfx id)
    {
        switch (id)
        {
            // Monstre : plus discret, on l'entend sans qu'il couvre tout
            case Sfx.MonsterStep: return 0.6f;
            case Sfx.MonsterBreath: return 0.5f;
            case Sfx.MonsterGrowl: return 0.7f;
            case Sfx.MonsterVoice: return 0.8f;
            // Bruits « extérieurs » : pas secs et discrets, grincements à peine perceptibles
            case Sfx.Footstep: case Sfx.FootstepGrass: case Sfx.FootstepConcrete: return 0.5f;
            case Sfx.Land: return 0.6f;
            case Sfx.Jump: return 0.6f;
            case Sfx.AmbientCreak: return 0.35f;
            case Sfx.BoardCreak: return 0.6f;
            default: return 1f;
        }
    }

    public static bool IsLoop(Sfx id) =>
        id == Sfx.AmbientDrone || id == Sfx.MenuDrone || id == Sfx.MonsterBreath || id == Sfx.ChestCreak || id == Sfx.TvStatic || id == Sfx.ChaseMusic || id == Sfx.FireCrackle;

    public static AudioClip Get(Sfx id, int variant)
    {
        int key = (int)id * 16 + variant;
        if (Cache.TryGetValue(key, out AudioClip clip) && clip != null) return clip;

        var rng = new System.Random(key * 7919 + 13);
        float[] data = Generate(id, rng);
        Normalize(data, 0.9f * Gain(id));

        clip = AudioClip.Create($"{id}_{variant}", data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        clip.hideFlags = HideFlags.DontUnloadUnusedAsset; // survit aux changements de scène
        Cache[key] = clip;
        return clip;
    }

    private static float[] Generate(Sfx id, System.Random r)
    {
        switch (id)
        {
            case Sfx.Footstep: return Footstep(r);
            case Sfx.Jump: return Jump(r);
            case Sfx.Land: return Land(r);
            case Sfx.FlashlightClick: return Click(r);
            case Sfx.Pickup: return Pickup(r);
            case Sfx.Drop: return Drop(r);
            case Sfx.Throw: return Throw(r);
            case Sfx.ItemUse: return Chime(r);
            case Sfx.ChestCreak: return ChestCreak(r);
            case Sfx.ChestOpen: return ChestOpen(r);
            case Sfx.TrapAlarm: return Shriek(r);
            case Sfx.TrapDrain: return IcyWhoosh(r);
            case Sfx.TrapBite: return Bite(r);
            case Sfx.Impact: return GlassBreak(r);
            case Sfx.AltarDeposit: return Gong(r);
            case Sfx.AltarFake: return Crumble(r);
            case Sfx.MonsterStep: return MonsterStep(r);
            case Sfx.MonsterGrowl: return MonsterGrowl(r);
            case Sfx.MonsterBreath: return MonsterBreath(r);
            case Sfx.MonsterDeath: return MonsterDeath(r);
            case Sfx.AmbientDrone: return Drone(r, false);
            case Sfx.MenuDrone: return Drone(r, true);
            case Sfx.AmbientCreak: return HouseCreak(r);
            case Sfx.Heartbeat: return Heartbeat(r);
            case Sfx.ChaseSting: return ChaseSting(r);
            case Sfx.PlayerCaught: return Scare(r);
            case Sfx.Victory: return Victory(r);
            case Sfx.UiHover: return UiHover(r);
            case Sfx.UiClick: return UiClick(r);
            case Sfx.TvStatic: return TvStatic(r);
            case Sfx.BoardCreak: return BoardCreak(r);
            case Sfx.LightSwitch: return Click(r);
            case Sfx.ChaseMusic: return ChaseMusic(r);
            case Sfx.MonsterVoice: return MonsterVoice(r);
            case Sfx.DoorOpen: return DoorOpen(r);
            case Sfx.DoorClose: return DoorClose(r);
            case Sfx.FireCrackle: return FireCrackle(r);
            // en attendant les vrais enregistrements (Resources/Sons/<Nom>/) : sons proches déjà synthétisés
            case Sfx.CupboardOpen: case Sfx.CarTrunk: return DoorOpen(r);
            case Sfx.CupboardClose: return DoorClose(r);
            case Sfx.DrawerSlide: return BoardCreak(r);
            case Sfx.CrossBurn: return FireCrackle(r);
            case Sfx.DogWhimper: return Whimper(r);
            case Sfx.TrapDisarm: return Click(r);
            case Sfx.FuseTrip: return Click(r);
            case Sfx.GlassBreak: return GlassBreak(r);
            case Sfx.Explosion: return Explosion(r);
            case Sfx.MetalClank: case Sfx.Unlock: return Click(r);
            case Sfx.Chomp: return Bite(r);
            case Sfx.CarTrunkClose: return DoorClose(r);
            case Sfx.FootstepGrass: case Sfx.FootstepConcrete: return Footstep(r);
            case Sfx.KeyJingle: return Pickup(r);
            case Sfx.ClothRustle: return Drop(r);
            case Sfx.GlassPlace: return Click(r);
            case Sfx.DoorLocked: return Click(r);
            case Sfx.PaperPlace: return Drop(r);
            case Sfx.Drink: return Gulp(r);
            default: return Buf(0.1f);
        }
    }

    // ------------------------------------------------------------------ Joueur

    private static float[] Footstep(System.Random r)
    {
        // Pas « secs » : court, presque pas de grave, aucune résonance
        float[] d = Buf(0.12f);
        var body = new OnePole(700f + Rand(r) * 900f);
        var scuff = Biquad.BandPass(1800f + Rand(r) * 1500f, 1.2f);
        float thumpF = 85f + Rand(r) * 40f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            d[i] = (body.Lp(n) * 3f * Mathf.Exp(-t * 70f)
                    + scuff.Process(n) * 0.5f * Mathf.Exp(-t * 110f)
                    + Mathf.Sin(TwoPi * thumpF * t) * 0.2f * Mathf.Exp(-t * 90f)) * Attack(t, 0.002f);
        }
        return d;
    }

    /// <summary>Trois gorgées : bulle grave qui descend (liquide) + petit bruit de gorge.</summary>
    private static float[] Gulp(System.Random r)
    {
        float[] d = Buf(0.75f);
        var throat = Biquad.BandPass(500f, 2f);
        for (int g = 0; g < 3; g++)
        {
            float t0 = .05f + g * .22f + Rand(r) * .03f, f0 = 330f + Rand(r) * 60f;
            float ph = 0f;
            for (int i = (int)(t0 * SampleRate); i < d.Length; i++)
            {
                float t = T(i) - t0; if (t > .14f) break;
                ph += TwoPi * (f0 - 900f * t) / SampleRate;   // la bulle descend
                float env = Attack(t, .008f) * Mathf.Exp(-t * 28f);
                d[i] += (Mathf.Sin(ph) * .55f + throat.Process(N(r)) * .35f) * env;
            }
        }
        return d;
    }

    /// <summary>Petit gémissement de chiot (repli si pas de vrai son dans Resources/Sons/DogWhimper).</summary>
    private static float[] Whimper(System.Random r)
    {
        float[] d = Buf(1.1f);
        float ph = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            // deux petites plaintes montantes puis descendantes
            float k = t < .5f ? t / .5f : (t - .55f) / .5f;
            float env = t < .5f ? Mathf.Sin(Mathf.PI * k) : (t > .55f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) * .8f : 0f);
            float f = 900f + 500f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k)) + Mathf.Sin(t * 40f) * 30f;
            ph += TwoPi * f / 44100f;
            d[i] = (Mathf.Sin(ph) * .6f + Mathf.Sin(ph * 2f) * .2f + N(r) * .04f) * env * .5f;
        }
        return d;
    }

    private static float[] Jump(System.Random r)
    {
        const float len = 0.28f;
        float[] d = Buf(len);
        var bp = Biquad.BandPass(900f, 0.8f);
        var step = new OnePole(700f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float huff = bp.Process(n) * Bell(t / len) * 0.8f;
            float push = step.Lp(n) * 2.5f * Mathf.Exp(-t * 40f);
            d[i] = huff + push;
        }
        return d;
    }

    private static float[] Land(System.Random r)
    {
        float[] d = Buf(0.4f);
        var lp = new OnePole(500f + Rand(r) * 300f);
        var rattle = Biquad.BandPass(2500f, 2f);
        float f = 50f + Rand(r) * 15f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            d[i] = (Mathf.Sin(TwoPi * f * t) * Mathf.Exp(-t * 18f)
                    + lp.Lp(n) * 3f * Mathf.Exp(-t * 22f)
                    + rattle.Process(n) * 0.3f * Mathf.Exp(-t * 40f)) * Attack(t, 0.002f);
        }
        return d;
    }

    /// <summary>Explosion de mine : coup sourd très grave puis souffle de bruit qui retombe.</summary>
    private static float[] Explosion(System.Random r)
    {
        float[] d = Buf(2.2f);
        var lp = new OnePole(380f);
        var lp2 = new OnePole(1600f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float f = 38f + 50f * Mathf.Exp(-t * 6f);
            d[i] = (Mathf.Sin(TwoPi * f * t) * 1.4f * Mathf.Exp(-t * 4f)
                    + lp.Lp(n) * 6f * Mathf.Exp(-t * 2.2f)
                    + lp2.Lp(n) * 1.2f * Mathf.Exp(-t * 9f)) * Attack(t, 0.003f);
        }
        return d;
    }

    private static float[] Click(System.Random r)
    {
        float[] d = Buf(0.08f);
        var lp = new OnePole(2000f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float hp = n - lp.Lp(n);
            float env = Pulse(t, 0f, 500f) + 0.7f * Pulse(t, 0.03f, 600f);
            d[i] = (hp + Mathf.Sin(TwoPi * 3200f * t) * 0.5f) * env;
        }
        return d;
    }

    private static float[] Pickup(System.Random r)
    {
        const float len = 0.3f;
        float[] d = Buf(len);
        var bp = Biquad.BandPass(3000f, 0.7f);
        var flutter = new OnePole(30f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float f = Mathf.Abs(flutter.Lp(N(r))) * 25f;
            d[i] = bp.Process(n) * Bell(t / len) * (0.3f + f)
                   + Mathf.Sin(TwoPi * 1400f * t) * Pulse(t, 0.04f, 120f) * 0.3f;
        }
        return d;
    }

    private static float[] Drop(System.Random r)
    {
        float[] d = Buf(0.35f);
        var lp = new OnePole(1200f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = (Mathf.Sin(TwoPi * 190f * t) * Mathf.Exp(-t * 30f)
                    + Mathf.Sin(TwoPi * 410f * t) * 0.5f * Mathf.Exp(-t * 45f)
                    + lp.Lp(N(r)) * 1.5f * Mathf.Exp(-t * 60f)) * Attack(t, 0.001f);
        }
        return d;
    }

    private static float[] Throw(System.Random r)
    {
        const float len = 0.32f;
        float[] d = Buf(len);
        var bp = Biquad.BandPass(400f, 1.5f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            if (i % 32 == 0) bp.SetBandPass(Mathf.Lerp(400f, 2200f, t / len), 1.5f);
            float e = Bell(t / len);
            d[i] = bp.Process(N(r)) * e * e;
        }
        return d;
    }

    private static float[] Chime(System.Random r)
    {
        float[] d = Buf(0.6f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = (Mathf.Sin(TwoPi * 660f * t) + 0.6f * Mathf.Sin(TwoPi * 990f * t) + 0.3f * Mathf.Sin(TwoPi * 1320f * t))
                   * Mathf.Exp(-t * 6f) * Attack(t, 0.005f);
        }
        return d;
    }

    // ------------------------------------------------------------------ Monde

    private static float[] ChestCreak(System.Random r)
    {
        const float len = 1.6f;
        float[] d = Buf(len);
        Creak(d, 0, d.Length, r, 35f, 15f, 650f, 8f, 1f, t => Fade(t, len, 0.08f));
        return d;
    }

    private static float[] ChestOpen(System.Random r)
    {
        float[] d = Buf(1f);
        int creakLen = (int)(0.55f * SampleRate);
        Creak(d, 0, creakLen, r, 50f, 20f, 800f, 7f, 1f, t => Fade(t, 0.55f, 0.04f));
        var lp = new OnePole(700f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i) - 0.55f;
            if (t < 0f) continue;
            d[i] += (Mathf.Sin(TwoPi * 110f * t) * Mathf.Exp(-t * 20f) + lp.Lp(N(r)) * 2.5f * Mathf.Exp(-t * 30f))
                    * 1.5f * Attack(t, 0.002f);
        }
        return d;
    }

    /// <summary>Petit « clac » sec du loquet / de la poignée, ajouté au son à partir de t0 (secondes).</summary>
    private static void Latch(float[] d, float t0, System.Random r, float amp)
    {
        var lp = new OnePole(1800f);
        float tone = 2300f + Rand(r) * 700f;
        int s0 = (int)(t0 * SampleRate);
        for (int i = s0; i < d.Length; i++)
        {
            float t = (i - s0) / (float)SampleRate;
            if (t > 0.08f) break;
            float n = N(r);
            float hp = n - lp.Lp(n);
            d[i] += (hp * Mathf.Exp(-t * 350f) * 1.2f
                     + Mathf.Sin(TwoPi * tone * t) * 0.4f * Mathf.Exp(-t * 450f)
                     + Mathf.Sin(TwoPi * 180f * t) * 0.3f * Mathf.Exp(-t * 120f)) * amp;
        }
    }

    /// <summary>
    /// Porte qui s'ouvre : clac de la poignée, courant d'air sur le bois et un grincement
    /// de gond très discret (quelques % du volume total).
    /// </summary>
    private static float[] DoorOpen(System.Random r)
    {
        const float len = 0.9f;
        float[] d = Buf(len);

        Latch(d, 0f, r, 1f);
        Latch(d, 0.045f, r, 0.35f);

        var air = Biquad.BandPass(350f + Rand(r) * 150f, 0.9f);
        var wood = new OnePole(200f);
        for (int i = (int)(0.06f * SampleRate); i < d.Length; i++)
        {
            float t = T(i) - 0.06f;
            float k = t / 0.8f;
            float n = N(r);
            d[i] += air.Process(n) * Bell(k) * 0.9f + wood.Lp(n) * Bell(k) * 0.6f;
        }

        // Gond : très léger, grave et court
        Creak(d, (int)(0.1f * SampleRate), (int)(0.55f * SampleRate), r,
              36f + Rand(r) * 8f, 10f, 620f + Rand(r) * 120f, 10f, 14f, t => Bell(t / 0.55f));
        return d;
    }

    /// <summary>Porte qui se ferme : courant d'air, claquement sourd du bois, puis le loquet.</summary>
    private static float[] DoorClose(System.Random r)
    {
        const float len = 0.8f;
        float[] d = Buf(len);

        var air = Biquad.BandPass(400f, 0.9f);
        for (int i = 0; i < (int)(0.3f * SampleRate); i++)
        {
            float k = T(i) / 0.3f;
            d[i] += air.Process(N(r)) * Bell(k) * Mathf.Lerp(0.5f, 1f, k);
        }

        // Choc du battant dans l'encadrement : grave et court
        var lp = new OnePole(550f);
        float f = 62f + Rand(r) * 15f;
        int impact = (int)(0.3f * SampleRate);
        for (int i = impact; i < d.Length; i++)
        {
            float t = (i - impact) / (float)SampleRate;
            d[i] += (Mathf.Sin(TwoPi * f * t) * 1.3f * Mathf.Exp(-t * 28f)
                     + lp.Lp(N(r)) * 4f * Mathf.Exp(-t * 45f)) * Attack(t, 0.001f);
        }
        Latch(d, 0.3f, r, 0.8f);

        // Léger grincement juste avant la fermeture
        Creak(d, (int)(0.04f * SampleRate), (int)(0.25f * SampleRate), r,
              30f, 8f, 600f, 10f, 10f, t => Bell(t / 0.25f));
        return d;
    }

    private static float[] Shriek(System.Random r)
    {
        const float len = 2.6f;
        float[] d = Buf(len);
        var noise = Biquad.BandPass(2500f, 1.5f);
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float f = 1050f + 450f * Mathf.Sin(TwoPi * 0.45f * t) + 45f * Mathf.Sin(TwoPi * 7f * t) + 150f * t;
            p1 = Wrap(p1 + f / SampleRate);
            p2 = Wrap(p2 + f * 1.06f / SampleRate);
            float s = Mathf.Sin(TwoPi * p1) + 0.5f * Mathf.Sin(TwoPi * 2f * p1) + 0.3f * Mathf.Sin(TwoPi * 3f * p1)
                      + 0.6f * Mathf.Sin(TwoPi * p2);
            s += noise.Process(N(r)) * 1.2f;
            float trem = 0.75f + 0.25f * Mathf.Sin(TwoPi * 13f * t);
            d[i] = Tanh(s * 0.8f) * trem * Attack(t, 0.05f) * Release(t, len, 0.7f);
        }
        return d;
    }

    private static float[] IcyWhoosh(System.Random r)
    {
        const float len = 1.7f;
        float[] d = Buf(len);
        var bp = Biquad.BandPass(3000f, 3f);
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float k = t / len;
            if (i % 32 == 0) bp.SetBandPass(Mathf.Lerp(3200f, 250f, k), 3f);
            phase = Wrap(phase + Mathf.Lerp(700f, 90f, k) / SampleRate);
            d[i] = (bp.Process(N(r)) * 1.5f + Mathf.Sin(TwoPi * phase) * 0.4f) * Bell(k);
        }
        return d;
    }

    private static float[] Bite(System.Random r)
    {
        float[] d = Buf(0.6f);
        var lp = new OnePole(3000f);
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float hp = n - lp.Lp(n);
            float crunch = Pulse(t, 0f, 70f) + 0.8f * Pulse(t, 0.06f, 80f) + 0.6f * Pulse(t, 0.13f, 90f);
            phase = Wrap(phase + (90f + 20f * Mathf.Sin(TwoPi * 9f * t)) / SampleRate);
            float growl = (2f * phase - 1f) * 0.5f * Mathf.Exp(-t * 6f) * Attack(t, 0.02f);
            d[i] = hp * crunch * 1.5f + growl;
        }
        return d;
    }

    private static float[] GlassBreak(System.Random r)
    {
        const int partials = 18;
        float[] d = Buf(1.1f);
        var freq = new float[partials];
        var onset = new float[partials];
        var amp = new float[partials];
        var decay = new float[partials];
        for (int p = 0; p < partials; p++)
        {
            freq[p] = 2200f + Rand(r) * 5500f;
            onset[p] = p < 10 ? Rand(r) * 0.03f : 0.05f + Rand(r) * 0.4f;
            amp[p] = (p < 10 ? 0.6f : 0.25f) * (0.4f + Rand(r) * 0.6f);
            decay[p] = 8f + Rand(r) * 20f;
        }
        var lp = new OnePole(4000f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float s = (n - lp.Lp(n)) * Mathf.Exp(-t * 35f) * 1.5f;
            for (int p = 0; p < partials; p++)
            {
                float tp = t - onset[p];
                if (tp < 0f) continue;
                s += Mathf.Sin(TwoPi * freq[p] * tp) * amp[p] * Mathf.Exp(-tp * decay[p]) * Attack(tp, 0.001f);
            }
            d[i] = s;
        }
        return d;
    }

    private static float[] Gong(System.Random r)
    {
        const float len = 4f;
        float[] d = Buf(len);
        float[] f = { 55f, 110.7f, 147.2f, 196.9f, 261.4f, 349f };
        float[] a = { 1f, 0.6f, 0.5f, 0.35f, 0.25f, 0.15f };
        float[] k = { 0.7f, 1f, 1.3f, 1.7f, 2.2f, 3f };
        var rumble = new OnePole(120f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float s = 0f;
            for (int p = 0; p < f.Length; p++)
                s += a[p] * Mathf.Exp(-t * k[p]) * (Mathf.Sin(TwoPi * f[p] * t) + 0.5f * Mathf.Sin(TwoPi * (f[p] + 0.7f) * t));
            s += rumble.Lp(N(r)) * 8f * Bell(t / len);
            d[i] = s * Attack(t, 0.004f);
        }
        return d;
    }

    private static float[] Crumble(System.Random r)
    {
        const float len = 2.3f;
        float[] d = Buf(len);
        // Grains de poussière : petits bruits de plus en plus espacés.
        for (int g = 0; g < 70; g++)
        {
            float start = Mathf.Pow(Rand(r), 2f) * (len - 0.2f);
            float gain = (1f - start / len) * (0.3f + Rand(r) * 0.7f);
            var bp = Biquad.BandPass(600f + Rand(r) * 3000f, 2f);
            int s0 = (int)(start * SampleRate);
            int glen = (int)(0.04f * SampleRate);
            for (int j = 0; j < glen && s0 + j < d.Length; j++)
                d[s0 + j] += bp.Process(N(r)) * gain * Mathf.Exp(-j / (float)glen * 5f) * 2f;
        }
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float k = t / len;
            p1 = Wrap(p1 + Mathf.Lerp(220f, 110f, k) / SampleRate);
            p2 = Wrap(p2 + Mathf.Lerp(233f, 104f, k) / SampleRate);
            d[i] += (Mathf.Sin(TwoPi * p1) + Mathf.Sin(TwoPi * p2)) * 0.35f * Mathf.Exp(-t * 1.2f) * Attack(t, 0.05f);
        }
        return d;
    }

    // ------------------------------------------------------------------ Monstre

    private static float[] MonsterStep(System.Random r)
    {
        float[] d = Buf(0.45f);
        var lp = new OnePole(300f);
        float f = 38f + Rand(r) * 10f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = (Mathf.Sin(TwoPi * f * t) * Mathf.Exp(-t * 10f)
                    + Mathf.Sin(TwoPi * f * 2f * t) * 0.4f * Mathf.Exp(-t * 20f)
                    + lp.Lp(N(r)) * 5f * Mathf.Exp(-t * 15f)) * Attack(t, 0.004f);
        }
        return d;
    }

    private static float[] MonsterGrowl(System.Random r)
    {
        const float len = 1.9f;
        float[] d = Buf(len);
        Growl(d, 0, d.Length, r, 72f, -18f, t => Attack(t, 0.2f) * Release(t, len, 0.7f));
        return d;
    }

    private static float[] MonsterBreath(System.Random r)
    {
        const float len = 3.2f;
        float[] d = Buf(len);
        var inhale = Biquad.BandPass(550f, 1.2f);
        var exhale = Biquad.BandPass(330f, 1f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float n = N(r);
            float a = t < 1.3f ? Bell(t / 1.3f) : 0f;
            float b = t > 1.5f && t < 3.1f ? Bell((t - 1.5f) / 1.6f) : 0f;
            d[i] = inhale.Process(n) * a * 0.6f + exhale.Process(n) * b;
        }
        Growl(d, (int)(1.5f * SampleRate), (int)(1.6f * SampleRate), r, 55f, 0f, t => Bell(t / 1.6f) * 0.15f);
        return d;
    }

    /// <summary>
    /// Voix du monstre : murmure rauque et grave, qui glisse lentement entre deux voyelles
    /// (comme « ouuuaaah... »), doublé d'une seconde voix légèrement fausse.
    /// </summary>
    private static float[] MonsterVoice(System.Random r)
    {
        const float len = 3f;
        float[] d = Buf(len);

        // Voyelles (formants F1, F2) : ou, o, a, è, i
        float[][] vowels =
        {
            new[] { 300f, 700f }, new[] { 420f, 800f }, new[] { 750f, 1200f },
            new[] { 550f, 1800f }, new[] { 300f, 2200f }
        };
        float[] v0 = vowels[r.Next(vowels.Length)];
        float[] v1 = vowels[r.Next(vowels.Length)];
        float[] v2 = vowels[r.Next(vowels.Length)];

        var f1 = Biquad.BandPass(v0[0], 5f);
        var f2 = Biquad.BandPass(v0[1], 7f);
        var f1b = Biquad.BandPass(v0[0] * 0.9f, 5f);
        var f2b = Biquad.BandPass(v0[1] * 0.9f, 7f);

        float baseF = 78f + Rand(r) * 22f;
        float seed = Rand(r) * 6f;
        float jitter = 0f;
        float p1 = 0f, p2 = 0f;

        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float k = t / len;

            // Passage doux d'une voyelle à l'autre
            float a = k < 0.5f ? k * 2f : (k - 0.5f) * 2f;
            a = a * a * (3f - 2f * a);
            float[] from = k < 0.5f ? v0 : v1;
            float[] to = k < 0.5f ? v1 : v2;
            if (i % 32 == 0)
            {
                float F1 = Mathf.Lerp(from[0], to[0], a);
                float F2 = Mathf.Lerp(from[1], to[1], a);
                f1.SetBandPass(F1, 5f);
                f2.SetBandPass(F2, 7f);
                f1b.SetBandPass(F1 * 0.9f, 5f);
                f2b.SetBandPass(F2 * 0.9f, 7f);
            }

            // Hauteur qui tremble et descend, avec un peu de hasard : voix qui n'est « pas humaine »
            jitter = jitter * 0.995f + N(r) * 0.004f;
            float f = (baseF - 14f * k) * (1f + 0.05f * Mathf.Sin(TwoPi * 4.7f * t + seed) + jitter);
            p1 = Wrap(p1 + f / SampleRate);
            p2 = Wrap(p2 + f * 1.485f / SampleRate);   // seconde voix presque une quinte : dissonante
            float breathy = N(r);
            float x = (2f * p1 - 1f) * 0.5f + breathy * 0.7f;
            float x2 = (2f * p2 - 1f) * 0.35f + breathy * 0.5f;

            float s = f1.Process(x) + f2.Process(x) * 0.7f
                      + (f1b.Process(x2) + f2b.Process(x2) * 0.7f) * 0.5f;

            float syllables = 0.7f + 0.3f * Mathf.Sin(TwoPi * 2.2f * t + seed);
            float env = Mathf.Pow(Bell(k), 0.6f) * syllables;
            d[i] = Tanh(s * 1.6f) * env;
        }
        return d;
    }

    private static float[] MonsterDeath(System.Random r)
    {
        const float len = 3.4f;
        float[] d = Buf(len);
        Growl(d, 0, d.Length, r, 120f, -95f, t => Attack(t, 0.05f) * Release(t, len, 1.6f) * 1.3f);
        var rumble = new OnePole(90f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = Tanh(d[i] * 1.5f) + rumble.Lp(N(r)) * 6f * Bell(t / len);
        }
        return d;
    }

    // ------------------------------------------------------------------ Ambiance et musique

    private static float[] Drone(System.Random r, bool menu)
    {
        float len = menu ? 16f : 14f;
        const float fade = 2f;
        float[] d = Buf(len + fade);
        float[] f = menu ? new[] { 36.7f, 55f, 73.4f, 77.8f } : new[] { 41.2f, 61.7f, 62.1f, 82.4f };
        float[] a = menu ? new[] { 1f, 0.6f, 0.4f, 0.18f } : new[] { 1f, 0.5f, 0.5f, 0.25f };
        var wind = Biquad.BandPass(300f, 0.7f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            if (i % 64 == 0) wind.SetBandPass(300f + 200f * Mathf.Sin(TwoPi * t / 7f), 0.7f);
            float s = 0f;
            for (int p = 0; p < f.Length; p++)
                s += a[p] * Mathf.Sin(TwoPi * f[p] * t) * (0.7f + 0.3f * Mathf.Sin(TwoPi * t / (3f + p * 1.7f)));
            s *= 0.5f;
            s += wind.Process(N(r)) * 1.2f * (0.5f + 0.5f * Mathf.Sin(TwoPi * t / 5.3f));
            if (menu) s += Mathf.Sin(TwoPi * 1760f * t + 3f * Mathf.Sin(TwoPi * 0.3f * t)) * 0.012f * (0.5f + 0.5f * Mathf.Sin(TwoPi * t / 4f));
            d[i] = s;
        }
        return MakeLoop(d, (int)(fade * SampleRate));
    }

    private static float[] HouseCreak(System.Random r)
    {
        const float len = 1.4f;
        float[] d = Buf(len);
        Creak(d, 0, d.Length, r, 15f + Rand(r) * 15f, 8f, 250f + Rand(r) * 200f, 6f, 1f, t => Bell(t / len));
        return d;
    }

    /// <summary>Télé qui grésille : souffle large bande, crépitements, léger ronflement 50 Hz (boucle).</summary>
    private static float[] TvStatic(System.Random r)
    {
        const float len = 4f, fade = .5f;
        float[] d = Buf(len + fade);
        var hiss = Biquad.BandPass(3500f, .4f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float s = hiss.Process(N(r)) * (.55f + .2f * Mathf.Sin(TwoPi * t * .7f));
            if (Rand(r) < .0006f) s += N(r) * 1.2f;            // crépitements
            s += Mathf.Sin(TwoPi * 50f * t) * .05f + Mathf.Sin(TwoPi * 100f * t) * .03f;
            d[i] = s;
        }
        return MakeLoop(d, (int)(fade * SampleRate));
    }


    /// <summary>Feu de camp : souffle grave des flammes + crépitements du bois (boucle).</summary>
    private static float[] FireCrackle(System.Random r)
    {
        const float len = 5f, fade = .5f;
        float[] d = Buf(len + fade);
        var rumble = new OnePole(300f);
        var snapTone = Biquad.BandPass(2200f, 1.2f);
        float snap = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float s = rumble.Lp(N(r)) * (.5f + .25f * Mathf.PerlinNoise(t * 1.3f, 0f));   // souffle des flammes
            if (Rand(r) < .00035f) snap = .6f + Rand(r) * .8f;                         // un morceau de bois qui claque
            snap *= .9965f;
            s += snapTone.Process(N(r)) * snap * 2.5f;
            if (Rand(r) < .002f) s += N(r) * .35f;                                     // petites braises
            d[i] = s;
        }
        Normalize(d, .8f);
        return MakeLoop(d, (int)(fade * SampleRate));
    }
    /// <summary>Planche qui craque sous le pied.</summary>
    private static float[] BoardCreak(System.Random r)
    {
        const float len = .8f;
        float[] d = Buf(len);
        Creak(d, 0, d.Length, r, 30f + Rand(r) * 20f, 12f, 160f + Rand(r) * 120f, 5f, 1f, t => Bell(t / len));
        return d;
    }

    private static float[] Heartbeat(System.Random r)
    {
        float[] d = Buf(0.7f);
        var lp = new OnePole(150f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = Thump(t, 0f, 1f) + Thump(t, 0.24f, 0.7f) + lp.Lp(N(r)) * 2f * Pulse(t, 0f, 20f);
        }
        return d;
    }

    /// <summary>
    /// Musique de poursuite en boucle (4 s) : basse qui pulse, cordes dissonantes, petits coups secs.
    /// Toutes les fréquences font un nombre entier de cycles en 4 s : la boucle ne claque pas.
    /// </summary>
    private static float[] ChaseMusic(System.Random r)
    {
        const float len = 4f;
        float[] d = Buf(len);
        var tickLp = new OnePole(2500f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float beat = Wrap(t * 4f);                       // 4 pulsations par seconde
            float bassEnv = Mathf.Exp(-beat * 6f);
            float bass = (Mathf.Sin(TwoPi * 55f * t) + .6f * Mathf.Sin(TwoPi * 110f * t)) * bassEnv;
            float swell = .6f + .4f * Mathf.Sin(TwoPi * .5f * t);
            float strings = (Mathf.Sin(TwoPi * 233f * t) + Mathf.Sin(TwoPi * 246.75f * t) + .5f * Mathf.Sin(TwoPi * 349.25f * t)) * .14f * swell;
            float tick = tickLp.Lp(N(r)) * Mathf.Exp(-Wrap(t * 8f) * 40f) * .8f;
            d[i] = Tanh(bass + strings + tick);
        }
        return d;
    }

    private static float[] ChaseSting(System.Random r)
    {
        const float len = 2.2f;
        float[] d = Buf(len);
        var lp = new OnePole(3000f);
        var noise = new OnePole(1500f);
        float[] f = { 55f, 58.3f, 82.4f, 110f };
        var ph = new float[f.Length];
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            if (i % 32 == 0) lp.Set(Mathf.Lerp(3000f, 250f, Mathf.Sqrt(t / len)));
            float saw = 0f;
            for (int p = 0; p < f.Length; p++)
            {
                ph[p] = Wrap(ph[p] + f[p] / SampleRate);
                saw += 2f * ph[p] - 1f;
            }
            float s = lp.Lp(saw) * Mathf.Exp(-t * 1.1f)
                      + Mathf.Sin(TwoPi * 40f * t) * 1.5f * Mathf.Exp(-t * 3f)
                      + noise.Lp(N(r)) * 2f * Mathf.Exp(-t * 12f);
            d[i] = Tanh(s) * Attack(t, 0.008f);
        }
        return d;
    }

    private static float[] Scare(System.Random r)
    {
        const float len = 2f;
        float[] d = Buf(len);
        float[] f = { 207.6f, 220f, 233.1f, 311f, 466f, 622f };
        var noise = Biquad.BandPass(2000f, 0.8f);
        float screech = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float s = 0f;
            for (int p = 0; p < f.Length; p++) s += Mathf.Sin(TwoPi * f[p] * t);
            screech = Wrap(screech + (1500f + 120f * Mathf.Sin(TwoPi * 9f * t) - 300f * t) / SampleRate);
            s += (2f * screech - 1f) * 1.2f;
            s += noise.Process(N(r)) * 3f * Mathf.Exp(-t * 4f);
            d[i] = Tanh(s * 0.6f) * Mathf.Exp(-t * 1.4f) * Attack(t, 0.003f);
        }
        return d;
    }

    private static float[] Victory(System.Random r)
    {
        const float len = 5.5f;
        float[] d = Buf(len);
        float[] f = { 110f, 164.8f, 220f, 277.2f, 329.6f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            float s = 0f;
            for (int p = 0; p < f.Length; p++)
                s += Mathf.Sin(TwoPi * f[p] * t) + 0.3f * Mathf.Sin(TwoPi * f[p] * 2f * t);
            s += Mathf.Sin(TwoPi * 880f * t) * 0.3f * (0.5f + 0.5f * Mathf.Sin(TwoPi * 5f * t));
            d[i] = s * Mathf.SmoothStep(0f, 1f, t / 1.5f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 3.5f) / 2f));
        }
        return d;
    }

    // ------------------------------------------------------------------ Interface

    private static float[] UiHover(System.Random r)
    {
        float[] d = Buf(0.09f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = (Mathf.Sin(TwoPi * 1800f * t) + 0.5f * Mathf.Sin(TwoPi * 2400f * t)) * Mathf.Exp(-t * 60f) * Attack(t, 0.001f);
        }
        return d;
    }

    private static float[] UiClick(System.Random r)
    {
        float[] d = Buf(0.5f);
        var lp = new OnePole(800f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = T(i);
            d[i] = (Mathf.Sin(TwoPi * 90f * t) * Mathf.Exp(-t * 9f)
                    + lp.Lp(N(r)) * 3f * Mathf.Exp(-t * 30f)
                    + Mathf.Sin(TwoPi * 1200f * t) * 0.3f * Mathf.Exp(-t * 80f)) * Attack(t, 0.001f);
        }
        return d;
    }

    // ------------------------------------------------------------------ Générateurs partagés

    /// <summary>Grincement : une suite de petits chocs (frottement) filtrés par une résonance.</summary>
    private static void Creak(float[] d, int start, int len, System.Random r, float rate, float rateVar,
                              float resFreq, float q, float amp, Func<float, float> env)
    {
        var res = Biquad.BandPass(resFreq, q);
        var res2 = Biquad.BandPass(resFreq * 1.6f, q);
        float phase = 0f;
        float wob = Rand(r) * 10f;
        for (int j = 0; j < len && start + j < d.Length; j++)
        {
            float t = j / (float)SampleRate;
            float rt = rate + rateVar * Mathf.Sin(TwoPi * 0.6f * t + wob) + rateVar * 0.5f * Mathf.Sin(TwoPi * 1.7f * t + wob * 2f);
            phase += Mathf.Max(1f, rt) / SampleRate;
            float x = N(r) * 0.02f;
            if (phase >= 1f)
            {
                phase -= 1f;
                x += 1f + N(r) * 0.3f;
            }
            d[start + j] += (res.Process(x) + res2.Process(x) * 0.5f) * amp * env(t);
        }
    }

    /// <summary>Grognement : dent de scie grave, rugueuse, filtrée comme une voix.</summary>
    private static void Growl(float[] d, int start, int len, System.Random r, float baseF, float glide, Func<float, float> env)
    {
        var lp = new OnePole(900f);
        var form1 = Biquad.BandPass(420f, 2f);
        var form2 = Biquad.BandPass(950f, 3f);
        float seconds = len / (float)SampleRate;
        float phase = 0f;
        float seed = Rand(r) * 6f;
        for (int j = 0; j < len && start + j < d.Length; j++)
        {
            float t = j / (float)SampleRate;
            float wobble = 0.15f * Mathf.Sin(TwoPi * 5.3f * t + seed) + 0.1f * Mathf.Sin(TwoPi * 11.7f * t + seed * 2f);
            float f = Mathf.Max(20f, (baseF + glide * t / seconds) * (1f + wobble));
            phase = Wrap(phase + f / SampleRate);
            float saw = 2f * phase - 1f;
            float rough = 0.6f + 0.4f * Mathf.Sin(TwoPi * 23f * t) * Mathf.Sin(TwoPi * 3.1f * t) + 0.2f * N(r);
            float x = saw * rough + N(r) * 0.3f;
            d[start + j] += (form1.Process(x) * 1.2f + form2.Process(x) * 0.8f + lp.Lp(x) * 0.5f) * env(t);
        }
    }

    private static float Thump(float t, float t0, float amp)
    {
        float x = t - t0;
        if (x < 0f) return 0f;
        return Mathf.Sin(TwoPi * 48f * x) * Mathf.Exp(-x * 18f) * amp * Attack(x, 0.005f);
    }

    /// <summary>Fond enchaîné : on mélange la fin avec le début pour que la boucle ne s'entende pas.</summary>
    private static float[] MakeLoop(float[] d, int fade)
    {
        int len = d.Length - fade;
        var result = new float[len];
        Array.Copy(d, result, len);
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            result[i] = d[i] * k + d[len + i] * (1f - k);
        }
        return result;
    }

    // ------------------------------------------------------------------ Outils

    private static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * SampleRate)];
    private static float T(int i) => i / (float)SampleRate;
    private static float N(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
    private static float Rand(System.Random r) => (float)r.NextDouble();
    private static float Wrap(float p) => p >= 1f ? p - Mathf.Floor(p) : p;
    private static float Tanh(float x) => (float)Math.Tanh(x);
    private static float Attack(float t, float time) => time <= 0f ? 1f : Mathf.Clamp01(t / time);
    private static float Release(float t, float len, float time) => Mathf.Clamp01((len - t) / time);
    private static float Fade(float t, float len, float time) => Attack(t, time) * Release(t, len, time);
    private static float Bell(float k) => k <= 0f || k >= 1f ? 0f : Mathf.Pow(Mathf.Sin(Mathf.PI * k), 2f);
    private static float Pulse(float t, float t0, float decay) => t < t0 ? 0f : Mathf.Exp(-(t - t0) * decay);

    private static void Normalize(float[] d, float target)
    {
        float peak = 0f;
        foreach (float s in d) peak = Mathf.Max(peak, Mathf.Abs(s));
        if (peak < 1e-5f) return;
        float g = target / peak;
        for (int i = 0; i < d.Length; i++) d[i] *= g;
    }

    private struct OnePole
    {
        private float a, z;
        public OnePole(float cutoff) { a = 0f; z = 0f; Set(cutoff); }
        public void Set(float cutoff) => a = Mathf.Exp(-TwoPi * cutoff / SampleRate);
        public float Lp(float x) { z = x * (1f - a) + z * a; return z; }
    }

    private struct Biquad
    {
        private float b0, b1, b2, a1, a2, x1, x2, y1, y2;

        public static Biquad BandPass(float freq, float q)
        {
            var f = new Biquad();
            f.SetBandPass(freq, q);
            return f;
        }

        public void SetBandPass(float freq, float q)
        {
            float w0 = TwoPi * Mathf.Clamp(freq, 10f, SampleRate * 0.45f) / SampleRate;
            float alpha = Mathf.Sin(w0) / (2f * q);
            float a0 = 1f + alpha;
            b0 = alpha / a0;
            b1 = 0f;
            b2 = -alpha / a0;
            a1 = -2f * Mathf.Cos(w0) / a0;
            a2 = (1f - alpha) / a0;
        }

        public float Process(float x)
        {
            float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x;
            y2 = y1; y1 = y;
            return y;
        }
    }
}
