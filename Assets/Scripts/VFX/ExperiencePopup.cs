using UnityEngine;

/// <summary>Grants experience for a world action (kill, harvest) and shows "+N EXP" rising from where
/// it happened. Presentation never changes the amount. Quest and debug experience skip the text.</summary>
public static class ExperiencePopup
{
    private static readonly Color TextColor = new(0.45f, 0.85f, 1f);
    private const float HeightAboveSource = 1.9f;

    public static string Format(int amount) => $"+{amount} EXP";

    public static void Grant(int amount, Vector3 sourcePosition)
    {
        PlayerStat stat = PlayerStat.Instance;
        if (amount <= 0 || stat == null)
            return;

        stat.AddExperience(amount);
        // The TextMeshPro outline instantiates a renderer material, so Play Mode only.
        if (!Application.isPlaying)
            return;

        DamageNumber number = DamageNumber.Spawn(
            (Vector2)sourcePosition + Vector2.up * HeightAboveSource, Format(amount), TextColor, 0.9f);
        number.name = "ExperiencePopup";
        number.RiseStraight(2f, 1.4f);
    }
}
