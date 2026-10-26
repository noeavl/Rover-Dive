using UnityEngine;               // API base de Unity (MonoBehaviour, Transform, Mathf, Quaternion...).
using UnityEngine.InputSystem;   // Nuevo Input System: acceso directo al mouse.

/// <summary>
/// Giro de vista desde el asiento de la cabina (estilo FNAF).
/// Control exclusivo con mouse y sin clic: al acercar el cursor a un borde lateral
/// de la pantalla, la cámara gira hacia ese lado. El teclado se ignora a propósito.
/// </summary>
public class CabinCameraLook : MonoBehaviour // Componente que se coloca en la cámara del jugador.
{
    [Tooltip("Ancho de cada zona de giro en los bordes, como fracción del ancho de pantalla (0.2 = 20%).")] // Ayuda en el Inspector.
    [Range(0.05f, 0.5f)] // Limita el valor en el Inspector a un rango razonable.
    [SerializeField] private float edgeZone = 0.2f; // Qué tan cerca del borde debe estar el cursor para empezar a girar.

    [Tooltip("Velocidad máxima de giro en grados por segundo, con el cursor pegado al borde.")] // Ayuda en el Inspector.
    [SerializeField] private float maxTurnSpeed = 120f; // Velocidad de giro cuando el cursor toca el borde.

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
        if (mouse == null || !Application.isFocused) // Si no hay mouse o la ventana del juego no está activa...
            return; // ...no se gira la cámara (así también se ignora cualquier tecla).

        float x = mouse.position.ReadValue().x / Screen.width; // Posición horizontal del cursor de 0 (izquierda) a 1 (derecha).
        if (x < 0f || x > 1f) // Si el cursor está fuera de la ventana del juego...
            return; // ...no se gira, para no dar vueltas sin control.

        float direction = 0f; // -1 = girar a la izquierda, +1 = a la derecha, 0 = no girar.
        if (x < edgeZone) // El cursor está en la zona del borde izquierdo.
            direction = -(1f - x / edgeZone); // Cuanto más cerca del borde, más cerca de -1 (gira más rápido).
        else if (x > 1f - edgeZone) // El cursor está en la zona del borde derecho.
            direction = 1f - (1f - x) / edgeZone; // Cuanto más cerca del borde, más cerca de +1.

        // Suma el giro de este frame (dirección × velocidad × tiempo del frame).
        // Mathf.Repeat lo mantiene entre 0 y 360: giro libre de 360° sin que el número crezca sin fin.
        yaw = Mathf.Repeat(yaw + direction * maxTurnSpeed * Time.deltaTime, 360f);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f); // Aplica la nueva rotación a la cámara (sin inclinar de lado).
    }
}
