using System.Collections.Generic;
using UnityEngine;

public static class CheckpointData
{
    public static bool hasCheckpoint;
    public static string sceneName;              // só aplica se estiveres nesta cena
    public static Vector3 position;
    public static Quaternion rotation;

    // estado do player
    public static float health, energy, energyPowerupTime;
    public static bool shield, knifeUnlocked, hasDynamite;
    public static int collectables;
    public static int minigamesDone;             // minijogos do nível 2 ganhos

    // saved = confirmado num checkpoint; pending = feito depois do último checkpoint
    private static HashSet<string> saved = new HashSet<string>();
    private static HashSet<string> pending = new HashSet<string>();

    public static void MarkDone(string id) { pending.Add(id); }
    public static bool IsDone(string id) { return saved.Contains(id) || pending.Contains(id); }
    public static void Commit() { saved.UnionWith(pending); pending.Clear(); }
    public static void DiscardPending() { pending.Clear(); }

    public static void ResetAll()
    {
        hasCheckpoint = false;
        sceneName = null;
        minigamesDone = 0;
        saved.Clear();
        pending.Clear();
    }

    // Corre sempre que dás Play no editor ou abres o jogo, mesmo sem Domain Reload
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLaunch()
    {
        ResetAll();
    }
}