using System;

/// <summary>Boss encounter lifecycle for cross-domain consumers (analytics). Raised by BossArenaController.</summary>
public static class BossDomainEvents
{
    /// <summary>(bossId) when the boss spawns and the fight begins.</summary>
    public static event Action<string> EncounterStarted;

    /// <summary>(bossId) when the boss dies. Player defeat is PlayerStat.Died while an encounter is active.</summary>
    public static event Action<string> EncounterWon;

    public static void RaiseEncounterStarted(string bossId) => EncounterStarted?.Invoke(bossId);
    public static void RaiseEncounterWon(string bossId) => EncounterWon?.Invoke(bossId);
}
