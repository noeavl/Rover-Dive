using UnityEngine;

/// <summary>
/// Solo para pruebas: al iniciar crea un panel de color por pared e interactuables con distintos ejes de drag
/// (horizontal, vertical) en las paredes Derecha, Atrás e Izquierda, copiando el material del primer
/// CabinInteractable de la escena. Se puede borrar cuando exista la cabina real.
/// </summary>
public static class CabinTestRig
{
    private static readonly Color[] WallColors =
    {
        new Color(0.25f, 0.4f, 0.8f),  // Frente
        new Color(0.3f, 0.7f, 0.35f),  // Derecha
        new Color(0.8f, 0.3f, 0.3f),   // Atrás
        new Color(0.8f, 0.65f, 0.2f),  // Izquierda
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Build()
    {
        CabinCameraLook look = Object.FindFirstObjectByType<CabinCameraLook>();
        CabinInteractable template = Object.FindFirstObjectByType<CabinInteractable>();
        if (look == null || template == null)
            return;

        Transform seat = look.transform.parent != null ? look.transform.parent : look.transform;
        Renderer rend = template.GetComponent<Renderer>();
        if (rend == null)
            rend = template.GetComponentInChildren<Renderer>();
        Material interactMat = rend != null ? rend.sharedMaterial : null;
        Vector3 origin = seat.position;
        Vector3 up = Vector3.up;
        Vector3[] forward = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        for (int i = 0; i < 4; i++)
        {
            Vector3 f = forward[i];
            Vector3 right = Vector3.Cross(up, f);

            // Panel de fondo para distinguir cada pared a simple vista.
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "TestWall_" + i;
            Object.Destroy(panel.GetComponent<Collider>());
            panel.transform.position = origin + f * 3.5f;
            panel.transform.rotation = Quaternion.LookRotation(f);
            panel.transform.localScale = new Vector3(6f, 4f, 0.05f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", WallColors[i] * 0.6f);
            panel.GetComponent<Renderer>().SetPropertyBlock(block);

            // Frente ya tiene su interactuable vertical; el resto recibe horizontal y/o vertical.
            if (i != 0)
            {
                Spawn(interactMat, origin + f * 2f - right * 0.8f, right, "Horizontal_" + i);
                Spawn(interactMat, origin + f * 2f + right * 0.8f, up, "Vertical_" + i);
            }
            else
            {
                Spawn(interactMat, origin + f * 2f + right * 0.8f, right, "Horizontal_" + i);
            }
        }
    }

    private static void Spawn(Material mat, Vector3 position, Vector3 axis, string name)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 0.3f;
        if (mat != null)
            go.GetComponent<Renderer>().sharedMaterial = mat;
        CabinInteractable interactable = go.AddComponent<CabinInteractable>();
        interactable.ConfigureDrag(axis, -0.3f, 0.3f);

        if (name.StartsWith("Horizontal"))
        {
            LeverSnapper snapper = go.AddComponent<LeverSnapper>();
            snapper.ConfigureNotches(new float[] { -0.15f, -0.05f, 0.05f, 0.15f });
        }
    }
}
