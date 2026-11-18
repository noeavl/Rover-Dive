using UnityEngine;

/// <summary>
/// Target provisional del monstruo para la pantalla del Sensor Trasero (S3-08): solo marca la
/// posición del monstruo. <see cref="RearSensorScreenView"/> lo resuelve en la escena y pinta el
/// marcador azul únicamente si cae dentro de la cobertura trasera; este componente no tiene IA,
/// collider ni efectos propios. Se adelanta de S3-09 para poder ver el efecto del GDD.
/// </summary>
public class RearSensorMonster : MonoBehaviour
{
}
