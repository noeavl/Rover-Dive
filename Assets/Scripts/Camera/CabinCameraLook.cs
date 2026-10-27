using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mouse-look horizontal desde el asiento de la cabina (estilo FNAF).
/// La cámara gira con solo mover el mouse, sin clic. El cursor queda bloqueado y oculto
/// en el centro (mira central) y solo aparece al apuntar a un objeto interactuable.
/// El teclado se ignora a propósito.
/// </summary>
public class CabinCameraLook : MonoBehaviour
{
    [Tooltip("Grados de giro por píxel de desplazamiento del mouse.")]
    [SerializeField] private float sensitivity = 0.1f;

    [Tooltip("Distancia máxima (metros) a la que la mira detecta objetos interactuables.")]
    [SerializeField] private float maxInteractDistance = 3f;

    private float yaw;
    private float pitch; // Fijo por ahora; la rotación vertical llega en S1-02.
    private bool aimingAtInteractable;

    private void Awake()
    {
        Vector3 euler = transform.localEulerAngles;
        yaw = euler.y;
        pitch = euler.x;
    }

    private void OnEnable()
    {
        LockCursor();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Vuelve a bloquear el cursor al recuperar el foco (p. ej. tras pulsar Esc en el Editor).
        if (hasFocus && !aimingAtInteractable)
            LockCursor();
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        // Delta horizontal del mouse × sensibilidad. Mathf.Repeat mantiene el ángulo entre 0 y 360
        // para permitir giros completos sin que el valor crezca sin fin.
        yaw = Mathf.Repeat(yaw + mouse.delta.ReadValue().x * sensitivity, 360f);
        transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        UpdateCursorForInteractable();
    }

    // Muestra el cursor cuando la mira central apunta a un CabinInteractable y lo oculta al dejar de apuntarlo.
    private void UpdateCursorForInteractable()
    {
        Ray ray = new Ray(transform.position, transform.forward);
        bool hitInteractable = Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance)
            && hit.collider.GetComponentInParent<CabinInteractable>() != null;

        if (hitInteractable == aimingAtInteractable)
            return;

        aimingAtInteractable = hitInteractable;
        if (aimingAtInteractable)
            UnlockCursor(); // Aparece en el centro, justo sobre el objeto.
        else
            LockCursor();
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Dibuja la mira central (un punto blanco) mientras el cursor está oculto.
    private void OnGUI()
    {
        if (aimingAtInteractable)
            return;

        const float size = 4f;
        Rect dot = new Rect((Screen.width - size) / 2f, (Screen.height - size) / 2f, size, size);
        GUI.DrawTexture(dot, Texture2D.whiteTexture);
    }
}
