using UnityEngine;

/// <summary>
/// MURO INVISIBLE de un solo paso: Obby lo cruza una vez y se cierra atras de el, asi no puede volver (el final de la
/// persecucion del nivel 7). No se ve ni en el juego ni se puede agarrar de el; en el editor se ve celeste.
/// Uso: ponelo en un lugar angosto, con el BoxCollider2D tapando el paso de arriba a abajo. El collider es el muro.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SinRetorno : MonoBehaviour
{
    [Tooltip("Para que lado se pasa: 1 = a la derecha, -1 = a la izquierda. Para el otro lado no se vuelve.")]
    public int haciaDonde = 1;

    BoxCollider2D muro;
    Collider2D cuerpo;

    void Awake()
    {
        muro = GetComponent<BoxCollider2D>();
        muro.isTrigger = true;   // abierto
        muro.sharedMaterial = new PhysicsMaterial2D("Muro invisible") { friction = 0f };   // que no se quede pegado en el aire
        var obby = PlayerController2D.Actual;
        if (obby != null) cuerpo = obby.GetComponent<Collider2D>();
    }

    void FixedUpdate()
    {
        if (cuerpo == null) return;
        Bounds m = muro.bounds, o = cuerpo.bounds;
        float paso = haciaDonde >= 0 ? o.min.x - m.max.x : m.min.x - o.max.x;     // > 0: ya esta del otro lado
        float falta = haciaDonde >= 0 ? m.min.x - o.max.x : o.min.x - m.max.x;    // > 0: todavia no lo cruzo
        if (muro.isTrigger)
        {
            // recien lo cruzo, por la puerta (no por otro piso)
            if (paso > 0f && paso < 4f && o.max.y > m.min.y - 0.5f && o.min.y < m.max.y + 0.5f) muro.isTrigger = false;
        }
        else if (falta > 1f) muro.isTrigger = true;   // volvio a un checkpoint de antes: tiene que poder pasar de nuevo
    }

    void OnDrawGizmos()
    {
        if (!TryGetComponent(out BoxCollider2D c)) return;
        Bounds b = c.bounds;
        Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.25f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.9f);
        Gizmos.DrawWireCube(b.center, b.size);
        Vector3 punta = b.center + Vector3.right * (haciaDonde >= 0 ? 0.9f : -0.9f);   // la flecha: para donde se pasa
        Gizmos.DrawLine(b.center, punta);
        Gizmos.DrawSphere(punta, 0.1f);
    }
}
