using UnityEngine;

/// <summary>
/// Mesure du danger (consignes section 10, signaux de danger) :
/// à quel point le VRAI monstre est proche d'un point, et s'il poursuit le joueur.
/// Les clones ne comptent pas : ils ne font ni faiblir les lumières ni vaciller la lampe (indice discret).
/// Les distances sont réglées par DangerSignals (Inspector).
/// </summary>
public static class DangerSense
{
    /// <summary>En dessous de cette distance (m), les signaux d'approche commencent.</summary>
    public static float ApproachRange = 15f;
    /// <summary>À cette distance (m) ou moins, les signaux sont au maximum.</summary>
    public static float FullRange = 2f;

    /// <summary>Le vrai monstre, s'il est présent et vivant.</summary>
    public static Monster RealMonster
    {
        get
        {
            var md = MonsterDirector.Instance;
            Monster m = md != null ? md.Current : null;
            if (m == null) foreach (var x in Monster.All) { m = x; break; }
            return m != null && m.isActiveAndEnabled && !m.IsDead ? m : null;
        }
    }

    private static bool Over => GameManager.Instance != null && GameManager.Instance.IsGameOver;

    /// <summary>0 = monstre loin ou absent, 1 = monstre tout près de ce point.</summary>
    public static float Proximity01(Vector3 position)
    {
        if (Over) return 0f;
        var m = RealMonster;
        if (m == null) return 0f;
        float d = Vector3.Distance(m.transform.position, position);
        return Mathf.Clamp01((ApproachRange - d) / Mathf.Max(.01f, ApproachRange - FullRange));
    }

    /// <summary>Vrai quand le monstre a repéré le joueur et le chasse.</summary>
    public static bool IsChased
    {
        get
        {
            if (Over) return false;
            foreach (var m in Monster.All)
                if (m.isActiveAndEnabled && !m.IsDead && !m.IsStunned && m.State == MonsterState.Chase && m.TargetsLocal) return true;
            return false;
        }
    }
}
