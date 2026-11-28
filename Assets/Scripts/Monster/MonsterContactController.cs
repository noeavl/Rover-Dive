using UnityEngine;

/// <summary>
/// Contacto letal del monstruo (S5-04, GDD 16.9/17.2): cuando la hitbox normal toca el vehículo,
/// el intento termina por «Aplastamiento», sin importar la Reacción ni si hubo abolladura previa.
/// Mientras la hitbox está reducida por «Abollar cabina», el contacto se ignora.
/// </summary>
[DisallowMultipleComponent]
public class MonsterContactController : MonoBehaviour
{
    private MonsterHitbox hitbox;

    /// <summary>True desde que este contacto resolvió la derrota; evita repetirla.</summary>
    public bool ContactConsumed { get; private set; }

    private MonsterHitbox Hitbox => hitbox != null ? hitbox : (hitbox = GetComponentInChildren<MonsterHitbox>(true));

    /// <summary>Permite volver a detectar contacto (pruebas y reinicio de intento).</summary>
    public void ResetContact()
    {
        ContactConsumed = false;
    }

    public void OnTriggerEnter(Collider other)
    {
        if (ContactConsumed)
        {
            return;
        }

        MonsterHitbox current = Hitbox;
        if (current != null && current.IsReduced)
        {
            return;
        }

        VehicleMovementController movement = other.GetComponentInParent<VehicleMovementController>();
        if (movement == null)
        {
            return;
        }

        VehicleCabinDamage damage = movement.GetComponentInParent<VehicleCabinDamage>();
        if (damage == null)
        {
            damage = movement.GetComponentInChildren<VehicleCabinDamage>(true);
        }

        if (damage != null && damage.Crush())
        {
            ContactConsumed = true;
        }
    }
}