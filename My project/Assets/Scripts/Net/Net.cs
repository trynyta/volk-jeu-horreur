using System;
using UnityEngine;

/// <summary>
/// État du coop en ligne, lisible partout. Tout est faux en solo : le jeu se comporte comme avant.
/// Principe : l'hôte décide de l'ordre des actions (portes, objets, rituel...) et chaque PC les rejoue
/// dans ce même ordre avec le même hasard (GameRandom) ; le monstre et les clones ne réfléchissent que chez l'hôte.
/// </summary>
public static class Net
{
    /// <summary>Partie coop en cours (deux PC reliés).</summary>
    public static bool Active;
    public static bool IsHost;
    public static bool IsClient => Active && !IsHost;
    /// <summary>0 = hôte, 1 = invité.</summary>
    public static byte MyIndex => (byte)(IsHost || !Active ? 0 : 1);

    /// <summary>Une action est en train d'être rejouée.</summary>
    public static bool Applying;
    /// <summary>L'action rejouée vient de l'autre joueur : pas de message, de pavé à code ni de son « dans la tête ».</summary>
    public static bool ApplyingRemote;

    static int relay;
    /// <summary>Hôte : les sons joués dans ce bloc (IA du monstre) sont aussi joués chez l'invité.</summary>
    public static bool Relaying => relay > 0 && IsHost && Active;
    public static RelayScope RelaySounds() { relay++; return new RelayScope(); }
    public readonly struct RelayScope : IDisposable { public void Dispose() => relay--; }

    /// <summary>Appelé par SoundManager pour relayer un son (branché par NetSession).</summary>
    public static Action<Sfx, Vector3, float, float> SendSound;
}
