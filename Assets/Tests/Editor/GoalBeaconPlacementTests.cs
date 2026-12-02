using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>HU A — El diamante vive en el centro de la meta de cada nivel (GDD 17.3).</summary>
public class GoalBeaconPlacementTests
{
    [Test]
    public void Mission1_HasOneBeacon_AtTheSingleExitCell()
    {
        LevelDefinition prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision1TutorialBuilder.PrefabPath);
        GoalBeacon[] beacons = prefab.GetComponentsInChildren<GoalBeacon>(true);
        Assert.AreEqual(1, beacons.Length, "un solo diamante por nivel");

        Vector3 p = beacons[0].transform.localPosition;
        Assert.AreEqual(6f, p.x, 0.01f, "columna 1 de celdas de 12 m (meta J1)");
        Assert.AreEqual(0f, p.y, 0.01f, "el tutorial fue aplanado: la salida está al nivel 0");
        Assert.AreEqual(78f, p.z, 0.01f, "fila J (seis celdas desde el sur) de la meta J1");

        Assert.AreEqual(LevelGeometryBuilder.GoalsName, beacons[0].transform.parent.name);
        Assert.AreEqual(GoalBeacon.DefaultHoverHeight,
            beacons[0].CenterWorld.y - beacons[0].AnchorWorld.y, 0.05f);
    }

    [Test]
    public void Mission2_HasOneBeacon_InTheMiddleOfTheSevenCellDoor()
    {
        LevelDefinition prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision2PlanoBuilder.PrefabPath);
        GoalBeacon[] beacons = prefab.GetComponentsInChildren<GoalBeacon>(true);
        Assert.AreEqual(1, beacons.Length);

        Vector3 p = beacons[0].transform.localPosition;
        Assert.AreEqual(150f, p.x, 0.01f, "centro de la puerta de siete celdas (cols 9–15)");
        Assert.AreEqual(0f, p.y, 0.01f);
        Assert.AreEqual(282f, p.z, 0.01f, "fila 23 (el segundo recorte quitó cinco filas)");
    }

    [Test]
    public void TheBeaconCarriesRealMaterials_SoThePrefabDoesNotDependOnShaderFind()
    {
        foreach (string path in new[]
                 {
                     LevelGeometryBuilder.DiamondMaterialPath,
                     LevelGeometryBuilder.EdgeMaterialPath,
                     LevelGeometryBuilder.HaloMaterialPath
                 })
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(material, "falta " + path);
        }

        Assert.AreEqual("RoverDive/GoalBeacon",
            AssetDatabase.LoadAssetAtPath<Material>(LevelGeometryBuilder.DiamondMaterialPath).shader.name);
        Assert.AreEqual("RoverDive/GoalBeaconHalo",
            AssetDatabase.LoadAssetAtPath<Material>(LevelGeometryBuilder.HaloMaterialPath).shader.name);
    }

    [Test]
    public void TheBeaconIsWiredWithTheVisibilityRule_AndHasNoCollider()
    {
        foreach (string path in new[] { Mision1TutorialBuilder.PrefabPath, Mision2PlanoBuilder.PrefabPath })
        {
            LevelDefinition prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            foreach (GoalBeacon beacon in prefab.GetComponentsInChildren<GoalBeacon>(true))
            {
                Assert.IsNotNull(beacon.GetComponent<GoalBeaconVisibility>(), path + ": falta la prioridad visual");
                Assert.IsEmpty(beacon.GetComponentsInChildren<Collider>(true), path);
            }
        }
    }
}