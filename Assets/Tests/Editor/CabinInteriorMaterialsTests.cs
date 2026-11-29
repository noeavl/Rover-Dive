using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// S6-07: los materiales de la cabina son URP Lit, mates, opacos y con texturas de baja resolución
/// reutilizadas del set de tuberías. Se crean una sola vez y se exponen como una lista para el builder.
/// </summary>
public class CabinInteriorMaterialsTests
{
    [Test]
    public void Materials_AreUrpLowResMatteAndOpaque()
    {
        CabinInteriorMaterials.EnsureCreated();
        foreach (Material m in CabinInteriorMaterials.All)
        {
            Assert.IsTrue(m.shader.name.StartsWith("Universal Render Pipeline"));
            Assert.LessOrEqual(m.GetFloat("_Smoothness"), 0.2f);
            Assert.AreEqual(0f, m.GetFloat("_Metallic"), 1e-4f);
            Assert.IsNull(m.GetTexture("_BumpMap"));
            Texture tex = m.GetTexture("_BaseMap");
            if (tex != null) Assert.LessOrEqual(tex.width, 128);
        }
    }

    [Test]
    public void All_ExposesTheSevenCabinFinishes()
    {
        CabinInteriorMaterials.EnsureCreated();

        IReadOnlyList<Material> all = CabinInteriorMaterials.All;
        Assert.IsNotNull(all);
        Assert.AreEqual(7, all.Count);

        Assert.AreSame(CabinInteriorMaterials.Wall, all[0]);
        Assert.AreSame(CabinInteriorMaterials.Floor, all[1]);
        Assert.AreSame(CabinInteriorMaterials.Ceiling, all[2]);
        Assert.AreSame(CabinInteriorMaterials.Trim, all[3]);
        Assert.AreSame(CabinInteriorMaterials.Rust, all[4]);
        Assert.AreSame(CabinInteriorMaterials.Scuff, all[5]);
        Assert.AreSame(CabinInteriorMaterials.Pipe, all[6]);
    }

    [Test]
    public void EnsureCreated_IsIdempotent()
    {
        CabinInteriorMaterials.EnsureCreated();
        Material wall = CabinInteriorMaterials.Wall;

        CabinInteriorMaterials.EnsureCreated();

        Assert.AreSame(wall, CabinInteriorMaterials.Wall);
    }

    [Test]
    public void Materials_AreStoredUnderTheCabinFolder()
    {
        CabinInteriorMaterials.EnsureCreated();
        foreach (Material m in CabinInteriorMaterials.All)
        {
            string path = AssetDatabase.GetAssetPath(m);
            Assert.IsTrue(path.StartsWith(CabinInteriorMaterials.MaterialsDirectory),
                $"{m.name} debe guardarse en {CabinInteriorMaterials.MaterialsDirectory} (está en {path}).");
        }
    }
}