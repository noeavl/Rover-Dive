// Assets/Tests/Editor/GearLeverMountTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Montaje de la palanca de marchas en la ranura: base, buje, collar y pernos que la agarran a la
/// consola sin mover ni tapar las piezas existentes.
/// </summary>
public class GearLeverMountTests
{
    [Test]
    public void EnsureLeverMount_IsIdempotent()
    {
        var moving = new GameObject("Moving_Lever");
        try
        {
            GearLeverBuilder.EnsureLeverMount(moving.transform);
            GearLeverBuilder.EnsureLeverMount(moving.transform);

            Assert.AreEqual(1, moving.GetComponentsInChildren<Transform>().Count(t => t.name == "Lever_Mount"),
                "El montaje no debe duplicarse al sincronizar dos veces.");
        }
        finally
        {
            Object.DestroyImmediate(moving);
        }
    }

    [Test]
    public void BuildConsoleHierarchy_HasLeverMountAtTheSlot()
    {
        GameObject console = null;
        try
        {
            console = GearLeverBuilder.BuildConsoleHierarchy();
            Transform moving = console.transform.Find("Moving_Lever");
            Transform mount = moving.Find("Lever_Mount");

            Assert.IsNotNull(mount, "la palanca necesita su montaje en la ranura");
            Assert.IsNotNull(mount.Find("Mount_Base"), "Mount_Base debe existir");
            Assert.IsNotNull(mount.Find("Mount_Sleeve"), "Mount_Sleeve debe existir");
            Assert.IsNotNull(mount.Find("Mount_Collar"), "Mount_Collar debe existir");
            Assert.AreEqual(0, mount.GetComponentsInChildren<Collider>().Length,
                "el montaje no debe bloquear el arrastre");

            Assert.AreEqual("M_Lever_Housing",
                mount.Find("Mount_Sleeve").GetComponent<Renderer>().sharedMaterial.name);
            Assert.AreEqual("M_Lever_Bezel",
                mount.Find("Mount_Collar").GetComponent<Renderer>().sharedMaterial.name);

            float baseTop = moving.localPosition.y + mount.Find("Mount_Base").localPosition.y + 0.007f;
            Assert.That(baseTop, Is.InRange(0.020f, 0.035f),
                "la base del montaje debe apoyarse en la ranura/bezel, no flotar");

            Assert.AreEqual(-0.025f, moving.Find("Position_Pointer").localPosition.x, 1e-4f,
                "el montaje no mueve el puntero existente");
        }
        finally
        {
            if (console != null) Object.DestroyImmediate(console);
        }
    }
}
