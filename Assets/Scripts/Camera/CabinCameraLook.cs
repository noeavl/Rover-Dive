using UnityEngine;               // API base de Unity (MonoBehaviour, Transform, Mathf, Quaternion, Cursor...).
using UnityEngine.InputSystem;   // Nuevo Input System: acceso directo al mouse.

/// <summary>
/// Mouse-look horizontal desde el asiento de la cabina (estilo FNAF).
/// La cámara gira con solo mover el mouse, sin clic. El cursor queda bloqueado y oculto
/// en el centro (mira central) y solo aparece al apuntar a un objeto interactuable.
/// El teclado se ignora a propósito.
/// </summary>
public class CabinCameraLook : MonoBehaviour // Componente que se coloca en la cámara del jugador.
{
    [Tooltip("Grados de giro por píxel de desplazamiento del mouse.")] // Texto de ayuda en el Inspector.
    [SerializeField] private float sensitivity = 0.1f; // Sensibilidad configurable: grados que gira la cámara por cada píxel de movimiento.

    [Tooltip("Distancia máxima (metros) a la que la mira detecta objetos interactuables.")] // Texto de ayuda en el Inspector.
    [SerializeField] private float maxInteractDistance = 3f; // Alcance del rayo de la mira central.

    private float yaw;   // Ángulo horizontal actual (giro hacia los lados), en grados.
    private float pitch; // Ángulo vertical actual; fijo por ahora, la rotación vertical llega en S1-02.
    private bool aimingAtInteractable; // true mientras la mira central apunta a un objeto interactuable.

    private void Awake() // Se ejecuta una vez al cargar el objeto, antes del primer frame.
    {
        Vector3 euler = transform.localEulerAngles; // Lee la rotación inicial de la cámara respecto al asiento.
        yaw = euler.y;   // Parte del giro horizontal que ya tenga la cámara en la escena.
        pitch = euler.x; // Conserva la inclinación vertical inicial.
    }

    private void OnEnable() // Se ejecuta al activar el componente.
    {
        LockCursor(); // Bloquea y oculta el cursor en el centro desde el inicio.
    }

    private void OnApplicationFocus(bool hasFocus) // Se ejecuta cuando la ventana del juego gana o pierde el foco.
    {
        if (hasFocus && !aimingAtInteractable) // Al volver a la ventana (p. ej. tras pulsar Esc en el Editor)...
            LockCursor(); // ...se vuelve a bloquear el cursor.
    }

    private void Update() // Se ejecuta una vez por frame.
    {
        Mouse mouse = Mouse.current; // Obtiene el mouse conectado (null si no hay ninguno).
        if (mouse == null) // Si no hay mouse...
            return; // ...no hay nada que hacer (el teclado nunca se lee).

        // Suma al ángulo el desplazamiento horizontal del mouse en este frame (delta en píxeles × sensibilidad).
        // Mathf.Repeat lo mantiene entre 0 y 360: giro libre de 360° sin que el número crezca sin fin.
        yaw = Mathf.Repeat(yaw + mouse.delta.ReadValue().x * sensitivity, 360f);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f); // Aplica la nueva rotación a la cámara (sin inclinar de lado).

        UpdateCursorForInteractable(); // Muestra u oculta el cursor según lo que apunte la mira.
    }

    private void UpdateCursorForInteractable() // Decide si el cursor debe aparecer sobre un objeto interactuable.
    {
        Ray ray = new Ray(transform.position, transform.forward); // Rayo que sale del centro de la cámara hacia donde mira.
        bool hitInteractable = Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance) // ¿Choca con algo dentro del alcance...
            && hit.collider.GetComponentInParent<CabinInteractable>() != null;            // ...que esté marcado como interactuable?

        if (hitInteractable == aimingAtInteractable) // Si no cambió el estado respecto al frame anterior...
            return; // ...no se toca el cursor.

        aimingAtInteractable = hitInteractable; // Guarda el nuevo estado.
        if (aimingAtInteractable) // Si ahora apunta a un interactuable...
            UnlockCursor(); // ...libera y muestra el cursor; aparece en el centro, justo sobre el objeto.
        else // Si dejó de apuntar a uno...
            LockCursor(); // ...vuelve a bloquear y ocultar el cursor.
    }

    private static void LockCursor() // Bloquea el cursor en el centro de la pantalla y lo oculta.
    {
        Cursor.lockState = CursorLockMode.Locked; // Fija el cursor al centro; el mouse solo produce delta.
        Cursor.visible = false; // Oculta el cursor del sistema.
    }

    private static void UnlockCursor() // Libera el cursor y lo hace visible.
    {
        Cursor.lockState = CursorLockMode.None; // El cursor puede moverse por la pantalla.
        Cursor.visible = true; // Muestra el cursor para poder hacer clic y arrastrar.
    }

    private void OnGUI() // Dibuja la interfaz inmediata de Unity cada frame.
    {
        if (aimingAtInteractable) // Con el cursor visible no se dibuja la mira.
            return; // Sale sin dibujar.

        const float size = 4f; // Tamaño en píxeles del punto de la mira.
        Rect dot = new Rect((Screen.width - size) / 2f, (Screen.height - size) / 2f, size, size); // Rectángulo centrado en pantalla.
        GUI.DrawTexture(dot, Texture2D.whiteTexture); // Dibuja la mira central como un punto blanco.
    }
}
