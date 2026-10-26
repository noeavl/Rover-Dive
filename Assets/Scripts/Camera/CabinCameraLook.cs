using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Giro de vista desde el asiento de la cabina (estilo FNAF).
/// Control exclusivo con mouse: mantener clic izquierdo y arrastrar.
/// El teclado se ignora a propósito.
/// </summary>
public class CabinCameraLook : MonoBehaviour
{
    [Tooltip("Grados de giro por píxel de desplazamiento del mouse.")]
    [SerializeField] private float sensitivity = 0.1f;

    private float yaw;
    private float pitch; // Fijo por ahora; la rotación vertical llega en S1-02.

    private void Awake()
    {
        Vector3 euler = transform.localEulerAngles;
        yaw = euler.y;
        pitch = euler.x;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.isPressed)
            return;

        // Sin límites: giro de 360°. Se normaliza para evitar que el valor crezca sin fin.
        yaw = Mathf.Repeat(yaw + mouse.delta.ReadValue().x * sensitivity, 360f);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
    }
}
