using UnityEngine;               // API base de Unity (MonoBehaviour, Transform, Mathf, Quaternion...).
using UnityEngine.InputSystem;   // Nuevo Input System: acceso directo al mouse.

/// <summary>
/// Giro de vista desde el asiento de la cabina (estilo FNAF).
/// Control exclusivo con mouse: mantener clic izquierdo y arrastrar.
/// El teclado se ignora a propósito.
/// </summary>
public class CabinCameraLook : MonoBehaviour // Componente que se coloca en la cámara del jugador.
{
    [Tooltip("Grados de giro por píxel de desplazamiento del mouse.")] // Texto de ayuda en el Inspector.
    [SerializeField] private float sensitivity = 0.1f; // Cuántos grados gira la cámara por cada píxel que se mueve el mouse.

    private float yaw;   // Ángulo horizontal actual (giro hacia los lados), en grados.
    private float pitch; // Ángulo vertical actual; fijo por ahora, la rotación vertical llega en S1-02.

    private void Awake() // Se ejecuta una vez al cargar el objeto, antes del primer frame.
    {
        Vector3 euler = transform.localEulerAngles; // Lee la rotación inicial de la cámara respecto al asiento.
        yaw = euler.y;   // Parte del giro horizontal que ya tenga la cámara en la escena.
        pitch = euler.x; // Conserva la inclinación vertical inicial.
    }

    private void Update() // Se ejecuta una vez por frame.
    {
        Mouse mouse = Mouse.current; // Obtiene el mouse conectado (null si no hay ninguno).
        if (mouse == null || !mouse.leftButton.isPressed) // Si no hay mouse o no se mantiene el clic izquierdo...
            return; // ...no se gira la cámara (así también se ignora cualquier tecla).

        // Suma al ángulo el desplazamiento horizontal del mouse en este frame (píxeles × sensibilidad).
        // Mathf.Repeat lo mantiene entre 0 y 360: giro libre de 360° sin que el número crezca sin fin.
        yaw = Mathf.Repeat(yaw + mouse.delta.ReadValue().x * sensitivity, 360f);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f); // Aplica la nueva rotación a la cámara (sin inclinar de lado).
    }
}
