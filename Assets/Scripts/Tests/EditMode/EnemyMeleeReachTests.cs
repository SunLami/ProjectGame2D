using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class EnemyMeleeReachTests
{
    // Every directional hitbox must reach past the solid body on its side: the body pushes the player out,
    // so a hitbox hidden inside or below it can never land (Slime2 regression).
    [Test]
    public void Slime2HitboxesReachPlayerTouchingItsBody()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Slime2.prefab");
        var body = prefab.GetComponent<CircleCollider2D>();
        Vector2 origin = prefab.transform.position;
        Vector2 centre = (Vector2)body.transform.TransformPoint(body.offset) - origin;
        float radius = body.radius * Mathf.Max(prefab.transform.lossyScale.x, prefab.transform.lossyScale.y);

        foreach (UniversalEnemyAttackHitbox hitbox in prefab.GetComponentsInChildren<UniversalEnemyAttackHitbox>(true))
        {
            var polygon = hitbox.GetComponent<PolygonCollider2D>();
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector2 point in polygon.points)
            {
                Vector2 world = (Vector2)polygon.transform.TransformPoint(point + polygon.offset) - origin;
                min = Vector2.Min(min, world);
                max = Vector2.Max(max, world);
            }

            switch (hitbox.name)
            {
                case "Up": Assert.Greater(max.y, centre.y + radius + 0.1f, hitbox.name); break;
                case "Down": Assert.Less(min.y, centre.y - radius - 0.1f, hitbox.name); break;
                case "Left":
                    Assert.Less(min.x, centre.x - radius - 0.1f, hitbox.name);
                    Assert.IsTrue(min.y < centre.y && max.y > centre.y, hitbox.name);
                    break;
                case "Right":
                    Assert.Greater(max.x, centre.x + radius + 0.1f, hitbox.name);
                    Assert.IsTrue(min.y < centre.y && max.y > centre.y, hitbox.name);
                    break;
            }
        }
    }

    [TestCase(10, "+10 EXP")]
    [TestCase(125, "+125 EXP")]
    public void ExperienceTextShowsTheGrantedAmount(int amount, string expected)
        => Assert.AreEqual(expected, ExperiencePopup.Format(amount));
}
