using UnityEngine;

/// <summary>
/// BOCA DE LA CUEVA. Cuando Obby la toca, los ultimos pasos los camina solo: entra derecho, se pierde en la sombra y
/// atras de la roca, y ahi recien lo agarra la meta. Asi nunca queda parado a la mitad mientras funde a negro.
/// Va en un collider Trigger, un poco antes de la meta (el CambiadorDeNivel).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class EntradaCueva : MonoBehaviour
{
    [Tooltip("Que tan rapido entra: 1 = corriendo.")]
    [Range(0.2f, 1f)] public float paso = 0.7f;
    [Tooltip("Para que lado se entra: 1 = derecha, -1 = izquierda.")]
    public int lado = 1;
    [Tooltip("Hasta donde camina (X): atras de la roca, donde ya no se lo ve.")]
    public float hastaX = 31.8f;

    PlayerController2D entrando;

    void OnTriggerEnter2D(Collider2D otro)
    {
        if (entrando != null) return;
        var obby = otro.GetComponentInParent<PlayerController2D>();
        if (obby == null || !obby.enabled) return;   // muerto no entra
        entrando = obby;
        obby.BloquearControl(this, true);
        obby.MoverSolo = lado * paso;
    }

    void Update()
    {
        if (entrando != null && (entrando.transform.position.x - hastaX) * lado >= 0f) entrando.MoverSolo = 0f;
    }

    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (c == null) return;
        Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.35f);
        Gizmos.DrawCube(c.bounds.center, c.bounds.size);
    }
}
