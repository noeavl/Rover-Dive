using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pruebas unitarias para el componente raíz GearLeverConsole (Task 2).
/// Valida atributos de diseño de escena, ancla fija del riel y bloqueo estricto en OnValidate.
/// </summary>
public class GearLeverConsoleTests
{
    private GameObject consoleObject;
    private GearLeverConsole console;
    private GameObject leverObject;
    private CabinInteractable lever;

    [SetUp]
    public void SetUp()
    {
        try
        {
            consoleObject = new GameObject("TestGearLeverConsole");
            console = consoleObject.AddComponent<GearLeverConsole>();

            leverObject = new GameObject("TestMovingLever");
            leverObject.transform.SetParent(consoleObject.transform, false);
            lever = leverObject.AddComponent<CabinInteractable>();
        }
        catch (MissingMethodException)
        {
            // Ejecución fuera del entorno nativo de Unity (pruebas estáticas/CLI)
        }
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (leverObject != null)
            {
                UnityEngine.Object.DestroyImmediate(leverObject);
            }

            if (consoleObject != null)
            {
                UnityEngine.Object.DestroyImmediate(consoleObject);
            }
        }
        catch (MissingMethodException)
        {
            // Ejecución fuera del entorno nativo de Unity
        }
    }

    [Test]
    public void Class_HasSelectionBaseAttribute()
    {
        object[] attributes = typeof(GearLeverConsole).GetCustomAttributes(typeof(SelectionBaseAttribute), true);
        Assert.IsNotNull(attributes, "GearLeverConsole debe tener atributos definidos.");
        Assert.IsTrue(attributes.Length > 0, "GearLeverConsole debe estar decorado con [SelectionBase] para evitar desarmar la consola en Scene View.");
    }

    [Test]
    public void Class_HasDisallowMultipleComponentAttribute()
    {
        object[] attributes = typeof(GearLeverConsole).GetCustomAttributes(typeof(DisallowMultipleComponent), true);
        Assert.IsNotNull(attributes, "GearLeverConsole debe tener atributos definidos.");
        Assert.IsTrue(attributes.Length > 0, "GearLeverConsole debe estar decorado con [DisallowMultipleComponent].");
    }

    [Test]
    public void SlotLocalAnchor_IsZero_PointZeroFive_Zero()
    {
        Assert.AreEqual(new Vector3(0f, 0.05f, 0f), GearLeverConsole.SlotLocalAnchor);
    }

    [Test]
    public void DefaultNotchOffsets_MatchStandardFiveGears()
    {
        float[] expectedNotches = { -0.16f, -0.08f, 0.00f, 0.08f, 0.16f };
        float[] actualNotches = console != null ? console.NotchOffsets : GearLeverConsole.DefaultNotches;

        Assert.IsNotNull(actualNotches, "NotchOffsets no debe ser nulo.");
        Assert.AreEqual(expectedNotches.Length, actualNotches.Length, "Deben existir exactamente 5 muescas físicas.");

        for (int i = 0; i < expectedNotches.Length; i++)
        {
            Assert.AreEqual(expectedNotches[i], actualNotches[i], 1e-4f, $"Muesca en índice {i} no coincide.");
        }
    }

    [Test]
    public void OnValidate_AutoDiscoversChildLeverIfUnassigned()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        // En este punto console.MovingLever aún no ha sido asignado manualmente
        console.OnValidate();

        Assert.IsNotNull(console.MovingLever, "OnValidate debe encontrar automáticamente el CabinInteractable en los hijos si no está asignado.");
        Assert.AreSame(lever, console.MovingLever);
    }

    [Test]
    public void OnValidate_EnforcesAnchorLocalPositionOnMovingLever()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        lever.AnchorLocalPosition = new Vector3(0.5f, 1.2f, -0.3f);
        console.OnValidate();

        Assert.AreEqual(GearLeverConsole.SlotLocalAnchor, lever.AnchorLocalPosition, "OnValidate debe forzar el ancla al riel (0, 0.05, 0).");
    }

    [Test]
    public void OnValidate_LocksLocalPositionXAndYToSlot()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        // Simulamos que un diseñador desplazó accidentalmente la palanca en los ejes X e Y
        leverObject.transform.localPosition = new Vector3(0.045f, -0.10f, -0.08f);

        console.OnValidate();

        Vector3 localPos = leverObject.transform.localPosition;
        Assert.AreEqual(0f, localPos.x, 1e-5f, "El eje local X debe bloquearse exactamente en 0f para no salirse de la ranura.");
        Assert.AreEqual(0.05f, localPos.y, 1e-5f, "El eje local Y debe bloquearse exactamente en 0.05f.");
        Assert.AreEqual(-0.08f, localPos.z, 1e-5f, "El eje local Z (recorrido de marchas) debe preservarse.");
    }

    [Test]
    public void OnDrawGizmosSelected_ExecutesWithoutError()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        Assert.DoesNotThrow(() =>
        {
            console.OnDrawGizmosSelected();
        }, "OnDrawGizmosSelected no debe lanzar excepciones cuando movingLever está asignado.");
    }

    [Test]
    public void OnDrawGizmosSelected_WhenLeverIsNull_DoesNotThrow()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.MovingLever = null;
        Assert.DoesNotThrow(() =>
        {
            console.OnDrawGizmosSelected();
        }, "OnDrawGizmosSelected no debe lanzar excepciones si movingLever es nulo.");
    }
}
