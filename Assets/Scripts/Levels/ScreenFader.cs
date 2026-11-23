using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fundido a negro de pantalla completa (S4-08). Es una capa negra por encima de todo que solo bloquea el
/// mouse mientras se ve. No muestra textos, títulos ni créditos (decisión de PM).
/// </summary>
[DisallowMultipleComponent]
public class ScreenFader : MonoBehaviour
{
    private CanvasGroup group;

    /// <summary>Opacidad del negro: 0 = juego visible, 1 = negro total.</summary>
    public float Alpha
    {
        get => Group.alpha;
        set
        {
            float alpha = Mathf.Clamp01(value);
            Group.alpha = alpha;
            Group.blocksRaycasts = alpha > 0.001f;
        }
    }

    private CanvasGroup Group
    {
        get
        {
            if (group == null)
            {
                Build();
            }

            return group;
        }
    }

    private void Build()
    {
        var canvasGO = new GameObject("ScreenFader_Canvas");
        canvasGO.transform.SetParent(transform, false);
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        group = canvasGO.AddComponent<CanvasGroup>();
        group.interactable = false;

        var imageGO = new GameObject("Negro");
        imageGO.transform.SetParent(canvasGO.transform, false);
        Image image = imageGO.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = true;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        group.alpha = 0f;
        group.blocksRaycasts = false;
    }
}
