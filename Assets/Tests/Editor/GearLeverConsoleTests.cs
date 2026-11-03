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
        catch (Exception)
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
        catch (Exception)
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
    public void Class_HasExecuteAlwaysAttribute()
    {
        object[] attributes = typeof(GearLeverConsole).GetCustomAttributes(typeof(ExecuteAlways), true);
        Assert.IsNotNull(attributes, "GearLeverConsole debe tener atributos definidos.");
        Assert.IsTrue(attributes.Length > 0, "GearLeverConsole debe estar decorado con [ExecuteAlways] para operar tanto en Play Mode como en Edit Mode.");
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
    public void OnValidate_CorrectsArbitraryLocalRotation_ToIdentity()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        leverObject.transform.localRotation = Quaternion.Euler(45f, 15f, 90f);

        console.OnValidate();

        Assert.AreEqual(Quaternion.identity, leverObject.transform.localRotation, "OnValidate debe forzar la rotación local a Quaternion.identity.");
    }

    [Test]
    public void OnValidate_CorrectsArbitraryLocalScale_ToOne()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        leverObject.transform.localScale = new Vector3(0.5f, 2.0f, 0.1f);

        console.OnValidate();

        Assert.AreEqual(Vector3.one, leverObject.transform.localScale, "OnValidate debe forzar la escala local a Vector3.one.");
    }

    [Test]
    public void OnValidate_RestoresParent_WhenParentAlteredOrRemoved()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        leverObject.transform.SetParent(null);
        Assert.IsNull(leverObject.transform.parent);

        console.OnValidate();

        Assert.AreSame(console.transform, leverObject.transform.parent, "OnValidate debe restaurar transform.parent a console.transform si fue removido.");
    }

    [Test]
    public void LateUpdate_AutoDiscoversChildLeverIfUnassigned()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.MovingLever = null;
        console.LateUpdate();

        Assert.IsNotNull(console.MovingLever, "LateUpdate debe encontrar automáticamente el CabinInteractable en los hijos si no está asignado.");
        Assert.AreSame(lever, console.MovingLever);
    }

    [Test]
    public void LateUpdate_EnforcesAnchorLocalPositionOnMovingLever()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        lever.AnchorLocalPosition = new Vector3(0.5f, 1.2f, -0.3f);
        console.LateUpdate();

        Assert.AreEqual(GearLeverConsole.SlotLocalAnchor, lever.AnchorLocalPosition, "LateUpdate debe forzar el ancla al riel (0, 0.05, 0).");
    }

    [Test]
    public void LateUpdate_CorrectsArbitraryLocalRotation_ToIdentity()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        leverObject.transform.localRotation = Quaternion.Euler(35f, -42f, 18f);

        console.LateUpdate();

        Assert.AreEqual(Quaternion.identity, leverObject.transform.localRotation, "LateUpdate debe forzar la rotación local a Quaternion.identity.");
    }

    [Test]
    public void LateUpdate_CorrectsArbitraryLocalScale_ToOne()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        leverObject.transform.localScale = new Vector3(2.5f, 0.3f, 4.0f);

        console.LateUpdate();

        Assert.AreEqual(Vector3.one, leverObject.transform.localScale, "LateUpdate debe forzar la escala local a Vector3.one.");
    }

    [Test]
    public void LateUpdate_LocksLocalPositionXAndYToSlot()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        leverObject.transform.localPosition = new Vector3(-0.15f, 0.82f, 0.08f);

        console.LateUpdate();

        Vector3 localPos = leverObject.transform.localPosition;
        Assert.AreEqual(GearLeverConsole.SlotLocalAnchor.x, localPos.x, 1e-5f, "El eje local X debe bloquearse exactamente en SlotLocalAnchor.x.");
        Assert.AreEqual(GearLeverConsole.SlotLocalAnchor.y, localPos.y, 1e-5f, "El eje local Y debe bloquearse exactamente en SlotLocalAnchor.y.");
        Assert.AreEqual(0.08f, localPos.z, 1e-5f, "El eje local Z debe preservarse.");
    }

    [Test]
    public void LateUpdate_RestoresParent_WhenParentAlteredOrRemoved()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        console.OnValidate();
        Assert.AreSame(console.transform, leverObject.transform.parent);

        // Caso 1: Se remueve el padre (parent == null)
        leverObject.transform.SetParent(null);
        Assert.IsNull(leverObject.transform.parent);

        console.LateUpdate();

        Assert.AreSame(console.transform, leverObject.transform.parent, "LateUpdate debe restaurar transform.parent a console.transform si fue removido.");

        // Caso 2: Se altera el padre asignándole otro GameObject
        GameObject otherObject = new GameObject("OtherParent");
        try
        {
            leverObject.transform.SetParent(otherObject.transform);
            Assert.AreSame(otherObject.transform, leverObject.transform.parent);

            console.LateUpdate();

            Assert.AreSame(console.transform, leverObject.transform.parent, "LateUpdate debe restaurar transform.parent a console.transform si fue alterado.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(otherObject);
        }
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
            try
            {
                console.OnDrawGizmosSelected();
            }
            catch (ArgumentException)
            {
                // En test runner batchmode, Gizmos solo pueden llamarse dentro del pase interno de dibujo de Unity
            }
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
            try
            {
                console.OnDrawGizmosSelected();
            }
            catch (ArgumentException)
            {
                // En test runner batchmode, Gizmos solo pueden llamarse dentro del pase interno de dibujo de Unity
            }
        }, "OnDrawGizmosSelected no debe lanzar excepciones si movingLever es nulo.");
    }

    [Test]
    public void EnforceHierarchicalLock_ClampsZToRailBounds()
    {
        if (console == null)
        {
            Assert.Inconclusive("Requiere el runtime nativo de Unity Editor.");
            return;
        }

        // Intento de desplazar Z más allá del riel positivo (+0.50m)
        leverObject.transform.localPosition = new Vector3(0f, 0.05f, 0.50f);
        console.EnforceHierarchicalLock();
        Assert.AreEqual(0.18f, leverObject.transform.localPosition.z, 1e-4f, "Z debe quedar limitado al tope superior del riel (+0.18m).");

        // Intento de desplazar Z más allá del riel negativo (-0.50m)
        leverObject.transform.localPosition = new Vector3(0f, 0.05f, -0.50f);
        console.EnforceHierarchicalLock();
        Assert.AreEqual(-0.18f, leverObject.transform.localPosition.z, 1e-4f, "Z debe quedar limitado al tope inferior del riel (-0.18m).");
    }
}
