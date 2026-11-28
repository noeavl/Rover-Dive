using UnityEngine;

/// <summary>
/// Hitbox del monstruo (S5-04, GDD 16.6/16.9): un volumen de contacto independiente de la malla
/// visible. «Abollar cabina» reduce temporalmente su tamaño para que el acercamiento no provoque una
/// derrota involuntaria; al terminar se restaura. La silueta nunca cambia de escala.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class MonsterHitbox : MonoBehaviour
{
    [Tooltip("Tamaño normal del volumen de contacto (m).")]
    [SerializeField] private Vector3 normalSize = new Vector3(2f, 3f, 2f);

    [Tooltip("Tamaño reducido durante «Abollar cabina» (m).")]
    [SerializeField] private Vector3 reducedSize = new Vector3(1f, 1.5f, 1f);

    private BoxCollider hitbox;

    /// <summary>Tamaño normal del volumen de contacto (m).</summary>
    public Vector3 NormalSize
    {
        get => normalSize;
        set => normalSize = value;
    }

    /// <summary>Tamaño reducido del volumen de contacto (m).</summary>
    public Vector3 ReducedSize
    {
        get => reducedSize;
        set => reducedSize = value;
    }

    /// <summary>True mientras la hitbox está reducida.</summary>
    public bool IsReduced { get; private set; }

    private void Awake()
    {
        hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
        Apply(false);
    }

    /// <summary>Reduce o restaura la hitbox. No toca la malla visible.</summary>
    public void SetReduced(bool reduced)
    {
        Apply(reduced);
    }

    private void Apply(bool reduced)
    {
        IsReduced = reduced;
        if (hitbox == null)
        {
            hitbox = GetComponent<BoxCollider>();
        }

        if (hitbox != null)
        {
            hitbox.size = reduced ? reducedSize : normalSize;
        }
    }
}