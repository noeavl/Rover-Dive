using UnityEngine;

/// <summary>
/// Marca del monstruo para la pantalla del Sensor Trasero (S3-08): solo señala su posición.
/// <see cref="RearSensorScreenView"/> lo resuelve en la escena y pinta el marcador azul, en tiempo real,
/// únicamente si cae dentro de la cobertura trasera; este componente no tiene IA, collider ni efectos propios.
/// Desde S5-07 lo lleva el monstruo real (prefab <c>Resources/Monsters/Monstruo</c>, colocado por
/// <see cref="LevelThreatsInstaller"/> en la Misión 2); el monstruo simulado de S3 se retiró.
/// </summary>
public class RearSensorMonster : MonoBehaviour
{
}
