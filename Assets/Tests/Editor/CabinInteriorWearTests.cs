using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07 — Desgaste y decoración de la cabina: óxido localizado en juntas y esquinas, tornillos, pintura
/// saltada, roces alrededor de consolas/manivela/palanca y tuberías en el techo. Todo es decorativo (sin
/// colliders) y se mantiene fuera del barrido del foco colgante.
/// </summary>
public class CabinInteriorWearTests
{
    private GameObject cabin;

    [TearDown]
    public void TearDown()
    {
        if (cabin != null)
        {
            Object.DestroyImmediate(cabin);
            cabin = null;
        }
    }

    [Test]
    public void Wear_IsPresentButNeverBlocksControlsOrScreens()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();
        Assert.IsNotEmpty(cabin.transform.Find("Trim/Joints").GetComponentsInChildren<Renderer>());
        Assert.IsNotEmpty(cabin.transform.Find("Trim/Bolts").GetComponentsInChildren<Renderer>());
        Assert.IsNotEmpty(cabin.transform.Find("Decor/Scuffs").GetComponentsInChildren<Renderer>());
        foreach (Collider c in cabin.GetComponentsInChildren<Collider>(true))
            Assert.IsTrue(c.transform.IsChildOf(cabin.transform.Find("Structure")));
    }

    [Test]
    public void WearAndDecor_GroupsCarryNoColliders()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();

        foreach (string group in new[] { "Trim/Joints", "Trim/Bolts", "Decor/Pipes", "Decor/Scuffs" })
        {
            Transform node = cabin.transform.Find(group);
            Assert.IsNotNull(node, group + " debe existir.");
            Assert.IsEmpty(node.GetComponentsInChildren<Collider>(true),
                group + " es decoración: no debe llevar colliders.");
        }
    }

    [Test]
    public void Decor_StaysClearOfTheLampSwingEnvelope()
    {
        cabin = CabinInteriorBuilder.BuildHierarchy();

        // El foco cuelga de (0, 1.95, 0.9) con 1.55 m de varilla y 25° de barrido: la varilla alcanza
        // ~0.66 m horizontales; se exige 0.85 m de holgura para el cuerpo de la lámpara.
        Vector2 axis = new Vector2(CabinInteriorInfo.LampAnchorLocal.x, CabinInteriorInfo.LampAnchorLocal.z);
        const float clearance = 0.85f;

        foreach (string group in new[] { "Decor/Pipes", "Decor/Scuffs", "Trim/Joints", "Trim/Bolts" })
        {
            Transform node = cabin.transform.Find(group);
            foreach (Renderer renderer in node.GetComponentsInChildren<Renderer>(true))
            {
                Bounds b = renderer.bounds;
                if (b.max.y < 0.3f || b.min.y > CabinInteriorInfo.LampAnchorLocal.y)
                    continue;

                float dx = Mathf.Max(b.min.x - axis.x, Mathf.Max(0f, axis.x - b.max.x));
                float dz = Mathf.Max(b.min.z - axis.y, Mathf.Max(0f, axis.y - b.max.z));
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                Assert.Greater(distance, clearance,
                    $"'{renderer.name}' invade el barrido del foco (distancia {distance:0.00} m).");
            }
        }
    }
}
