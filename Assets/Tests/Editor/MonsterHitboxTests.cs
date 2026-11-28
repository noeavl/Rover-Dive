// Assets/Tests/Editor/MonsterHitboxTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-04 — La hitbox del monstruo es independiente de la malla: reducirla durante «Abollar cabina»
/// no encoge la silueta y el tamaño normal se restaura.
/// </summary>
public class MonsterHitboxTests
{
    private GameObject monster;

    [TearDown]
    public void TearDown()
    {
        if (monster != null)
        {
            Object.DestroyImmediate(monster);
        }
    }

    [Test]
    public void ReducedHitboxDoesNotShrinkTheSilhouette()
    {
        monster = MonsterBuilder.BuildMonsterHierarchy();
        Transform silhouette = monster.transform.Find(MonsterBuilder.SilhouetteName);
        Vector3 before = silhouette.localScale;
        MonsterHitbox hitbox = monster.GetComponentInChildren<MonsterHitbox>();

        hitbox.SetReduced(true);

        Assert.AreEqual(before, silhouette.localScale, "La malla visible no depende de la hitbox");
        Assert.IsTrue(hitbox.IsReduced);
    }

    [Test]
    public void NormalAndReducedSizesAreIndependent()
    {
        monster = MonsterBuilder.BuildMonsterHierarchy();
        MonsterHitbox hitbox = monster.GetComponentInChildren<MonsterHitbox>();
        BoxCollider collider = hitbox.GetComponent<BoxCollider>();

        hitbox.SetReduced(false);
        Vector3 normal = collider.size;
        hitbox.SetReduced(true);
        Vector3 reduced = collider.size;

        Assert.AreNotEqual(normal, reduced, "La hitbox reducida es más pequeña");
        hitbox.SetReduced(false);
        Assert.AreEqual(normal, collider.size, "Restaurar devuelve el tamaño normal exacto");
    }

    [Test]
    public void SetReducedIsIdempotent()
    {
        monster = MonsterBuilder.BuildMonsterHierarchy();
        MonsterHitbox hitbox = monster.GetComponentInChildren<MonsterHitbox>();

        hitbox.SetReduced(true);
        hitbox.SetReduced(true);

        Assert.IsTrue(hitbox.IsReduced);
    }
}