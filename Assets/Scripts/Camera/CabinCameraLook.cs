using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mouse-look (horizontal libre, vertical limitado por maxPitch) desde el asiento de la cabina (estilo FNAF).
/// La cámara gira con solo mover el mouse, sin clic. El cursor queda bloqueado y oculto en el centro;
/// la mira central resalta el CabinInteractable que tenga enfrente. El teclado se ignora a propósito.
/// </summary>
public class CabinCameraLook : MonoBehaviour
{
    [Tooltip("Grados de giro por píxel de desplazamiento del mouse.")]
    [SerializeField] private float sensitivity = 0.1f;

    [Tooltip("Distancia máxima (metros) a la que la mira detecta objetos interactuables.")]
    [SerializeField] private float maxInteractDistance = 3f;

    [Tooltip("Ángulo máximo (grados) que se puede mirar hacia arriba y hacia abajo.")]
    [SerializeField, Range(1f, 89f)] private float maxPitch = 80f;

    private float yaw;
    private float pitch; // Positivo = mirando hacia abajo (convención de Unity).
    private CabinInteractable hovered;
    private CabinInteractable dragged;

    private void Awake()
    {
        Vector3 euler = transform.localEulerAngles;
        yaw = euler.y;
        pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), -maxPitch, maxPitch);
    }

    private void OnEnable()
    {
        LockCursor();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Vuelve a bloquear el cursor al recuperar el foco (p. ej. tras pulsar Esc en el Editor).
        if (hasFocus)
            LockCursor();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        Vector2 delta = mouse.delta.ReadValue();

        // Solo se inicia un drag sobre el objeto resaltado por la mira; la cámara se suspende hasta soltar.
        if (dragged == null && mouse.leftButton.wasPressedThisFrame && hovered != null)
            dragged = hovered;

        if (dragged != null)
        {
            if (mouse.leftButton.isPressed)
            {
                dragged.Drag(delta, GetComponent<Camera>());
                return; // Cámara y hover congelados durante el drag.
            }
            dragged = null; // Soltó el clic: la cámara responde de inmediato en este mismo frame.
        }

        // Delta horizontal del mouse × sensibilidad. Mathf.Repeat mantiene el ángulo entre 0 y 360
        // para permitir giros completos sin que el valor crezca sin fin.
        yaw = Mathf.Repeat(yaw + delta.x * sensitivity, 360f);
        // Mouse hacia arriba (delta.y > 0) resta pitch = mirar arriba; el clamp evita ver techo/piso. Sin snap.
        pitch = Mathf.Clamp(pitch - delta.y * sensitivity, -maxPitch, maxPitch);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        UpdateHover();
    }

    // El raycast sale del centro de la cámara; si una pared u obstáculo se interpone, no hay resaltado.
    private void UpdateHover()
    {
        Ray ray = new Ray(transform.position, transform.forward);
        CabinInteractable target = Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance)
            ? hit.collider.GetComponentInParent<CabinInteractable>()
            : null;

        if (target == hovered)
            return;

        if (hovered != null)
            hovered.SetHighlighted(false);

        hovered = target;

        if (hovered != null)
            hovered.SetHighlighted(true);
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Dibuja la mira central (un punto blanco) en el centro de la pantalla.
    private void OnGUI()
    {
        const float size = 4f;
        Rect dot = new Rect((Screen.width - size) / 2f, (Screen.height - size) / 2f, size, size);
        GUI.DrawTexture(dot, Texture2D.whiteTexture);
    }
}
