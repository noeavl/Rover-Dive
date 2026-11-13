using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Estilo retro de la cabina: solo cambia recursos gráficos (acabados y filtro de imagen).
/// </summary>
public class CabinRetroStyleTests
{
    private static readonly string[] LeverMaterials =
    {
        "M_Lever_Housing", "M_Lever_Bezel", "M_Lever_Handle", "M_Lever_Boot",
        "M_Lever_Slot", "M_Lever_YellowBadge", "M_Lever_Labels",
    };

    [OneTimeSetUp]
    public void ApplyStyle()
    {
        CabinRetroStyle.Apply();
    }

    private static Material Lever(string name) =>
        AssetDatabase.LoadAssetAtPath<Material>(CabinRetroStyle.LeverMaterialsDirectory + "/" + name + ".mat");

    [Test]
    public void LeverFinishes_AreMatteWithoutHighlights()
    {
        foreach (string name in LeverMaterials)
        {
            Material mat = Lever(name);
            Assert.IsNotNull(mat, name);
            Assert.LessOrEqual(mat.GetFloat("_Smoothness"), 0.3f, $"{name} debe ser mate.");
            Assert.LessOrEqual(mat.GetFloat("_Metallic"), 0.4f, $"{name} no debe verse cromado.");
            Assert.AreEqual(0f, mat.GetFloat("_SpecularHighlights"), $"{name} no debe tener brillos.");
        }
    }

    [Test]
    public void LeverFinishes_AreTexturedInsteadOfFlatColour()
    {
        foreach (string name in LeverMaterials)
            Assert.IsNotNull(Lever(name).GetTexture("_BaseMap"), $"{name} debe llevar una textura gastada.");
    }

    [Test]
    public void LeverFinishes_KeepTheGearLabelsTexture()
    {
        Assert.AreEqual("T_GearLever_Labels", Lever("M_Lever_Labels").GetTexture("_BaseMap").name,
            "Los rótulos R/N/1/2/3 deben seguir siendo legibles con su textura original.");
    }

    [Test]
    public void LeverFinishes_StillSupportTheHoverHighlight()
    {
        foreach (string name in LeverMaterials)
            Assert.IsTrue(Lever(name).HasProperty("_EmissionColor"), $"{name} debe poder resaltarse.");
    }

    [Test]
    public void ImageFilter_AddsGrainVignetteAndWarmDarkGrade()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CabinRetroStyle.VolumeProfilePath);
        Assert.IsNotNull(profile);

        Assert.IsTrue(profile.TryGet(out FilmGrain grain) && grain.active && grain.intensity.value > 0.2f, "Falta el grano.");
        Assert.IsTrue(profile.TryGet(out Vignette vignette) && vignette.active && vignette.intensity.value > 0.25f, "Falta la viñeta.");
        Assert.IsTrue(profile.TryGet(out ColorAdjustments color) && color.active, "Falta la corrección de color.");
        Assert.Less(color.postExposure.value, 0f, "La imagen debe quedar más oscura.");
        Assert.Less(color.saturation.value, 0f, "La imagen debe quedar menos saturada.");
        Assert.Greater(color.colorFilter.value.r, color.colorFilter.value.b, "El tono debe ser cálido.");
    }

    [Test]
    public void ImageFilter_EveryVolumeComponentIsStoredInsideTheProfileAsset()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CabinRetroStyle.VolumeProfilePath);
        foreach (VolumeComponent component in profile.components)
        {
            Assert.IsNotNull(component, "El perfil no debe tener componentes perdidos.");
            Assert.AreEqual(CabinRetroStyle.VolumeProfilePath, AssetDatabase.GetAssetPath(component));
        }
    }

    [Test]
    public void ImageFilter_RendersAtReducedResolution()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(CabinRetroStyle.RenderPipelineAssetPath);
        Assert.AreEqual(CabinRetroStyle.RenderScale, pipeline.renderScale, 1e-4f);
    }

    [Test]
    public void Apply_Twice_DoesNotDuplicateVolumeComponents()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CabinRetroStyle.VolumeProfilePath);
        int before = profile.components.Count;

        CabinRetroStyle.Apply();

        Assert.AreEqual(before, profile.components.Count);
    }
}
