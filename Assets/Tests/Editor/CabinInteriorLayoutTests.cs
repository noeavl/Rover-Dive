// Assets/Tests/Editor/CabinInteriorLayoutTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S6-07: las constantes de layout de la cabina conservan la altura actual (4 m piso-techo) y estrechan
/// el habitáculo, y el localizador <see cref="CabinInteriorInfo.Find"/> encuentra el prefab entre los hijos
/// del asiento. Estas cifras son el contrato que consumen el resto de tareas de la serie.
/// </summary>
public class CabinInteriorLayoutTests
{
    [Test]
    public void Layout_PreservesHeightAndNarrowsTheCabin()
    {
        Assert.AreEqual(-2f, CabinInteriorInfo.FloorY, 1e-4f);
        Assert.AreEqual(2f, CabinInteriorInfo.CeilingY, 1e-4f);
        Assert.LessOrEqual(CabinInteriorInfo.HalfWidth * 2f, 3.8f);
        Assert.LessOrEqual(CabinInteriorInfo.FrontZ - CabinInteriorInfo.RearZ, 4.4f);
        Assert.AreEqual(new Vector3(0f, 1.95f, 0.9f), CabinInteriorInfo.LampAnchorLocal);
    }

    [Test]
    public void Find_ReturnsTheCabinAmongTheSeatChildren()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_Test");
        try
        {
            GameObject cabin = new GameObject(CabinInteriorInfo.RootName);
            cabin.transform.SetParent(seat.transform, false);

            Assert.AreSame(cabin.transform, CabinInteriorInfo.Find(seat.transform));
        }
        finally
        {
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void Find_ReturnsNullWhenTheSeatHasNoCabin()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_Test");
        try
        {
            Assert.IsNull(CabinInteriorInfo.Find(seat.transform));
        }
        finally
        {
            Object.DestroyImmediate(seat);
        }
    }

    [Test]
    public void Exists_MirrorsFind()
    {
        GameObject seat = new GameObject("PlayerSeat_S6-07_Test");
        try
        {
            Assert.IsFalse(CabinInteriorInfo.Exists(seat.transform));

            GameObject cabin = new GameObject(CabinInteriorInfo.RootName);
            cabin.transform.SetParent(seat.transform, false);

            Assert.IsTrue(CabinInteriorInfo.Exists(seat.transform));
        }
        finally
        {
            Object.DestroyImmediate(seat);
        }
    }
}