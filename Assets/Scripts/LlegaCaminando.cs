using System.Collections;
using UnityEngine;

/// <summary>
/// LLEGADA CAMINANDO. Al empezar el nivel Obby entra solo, desde donde este puesto el Player (fuera de la pantalla),
/// camina hasta 'Hasta X' y ahi se le da el control. Si el nivel arranca de nuevo porque se murio, ya aparece adentro.
/// Tambien pone la luz de dia que entra por la boca (nivel 5: viene del bosque).
/// </summary>
public class LlegaCaminando : MonoBehaviour
{
    [Tooltip("Hasta donde camina solo (X). Desde ahi lo maneja el jugador, y ahi vuelve si se cae antes del primer checkpoint.")]
    public float hastaX = -54.6f;
    [Tooltip("Que tan rapido camina: 1 = corriendo.")]
    [Range(0.2f, 1f)] public float paso = 0.55f;

    [Tooltip("Pared invisible para que no se vuelva para atras y se salga de la pantalla (X). Aparece cuando ya entro.")]
    public float topeX = -65.3f;

    [Header("Luz de afuera (esta en la posicion de este objeto)")]
    public Color colorLuz = new Color(0.86f, 1f, 0.68f, 1f);
    [Tooltip("0 = sin luz.")]
    public float intensidad = 1.3f;
    public float radio = 9f;

    PlayerController2D obby;

    IEnumerator Start()
    {
        if (intensidad > 0f) Luces.Punto(transform, transform.position, colorLuz, intensidad, radio, "Luz de afuera");
        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby == null) yield break;
        var vidas = obby.GetComponent<PlayerRespawn>();
        var camara = CameraFollow2D.Principal;

        float lado = Mathf.Sign(hastaX - obby.transform.position.x);
        var adentro = new Vector3(hastaX, obby.transform.position.y, obby.transform.position.z);
        if (vidas != null) vidas.SetCheckpoint(adentro, int.MinValue + 1);   // menos que cualquier checkpoint de verdad
        if (vidas != null && vidas.VieneDeMorir)
        {
            obby.transform.position = adentro;
            Physics2D.SyncTransforms();
            if (camara != null) camara.SnapToTarget();
            PonerTope(lado);
            yield break;
        }

        if (camara != null) camara.SnapToTarget();
        obby.BloquearControl(this, true);
        obby.MoverSolo = lado * paso;
        for (float t = 0f; t < 8f && (hastaX - obby.transform.position.x) * lado > 0f; t += Time.deltaTime) yield return null;
        Soltar();
        PonerTope(lado);
    }

    // No va en la capa del piso: asi no se puede agarrar ni trepar de una pared que no se ve.
    void PonerTope(float lado)
    {
        var go = new GameObject("Tope (invisible)");
        go.transform.position = new Vector3(topeX - lado * 0.5f, transform.position.y, 0f);
        go.AddComponent<BoxCollider2D>().size = new Vector2(1f, 12f);
    }

    void Soltar()
    {
        if (obby == null) return;
        obby.MoverSolo = 0f;
        obby.BloquearControl(this, false);
    }

    void OnDisable() { Soltar(); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(new Vector3(hastaX, transform.position.y - 2f, 0f), new Vector3(hastaX, transform.position.y + 2f, 0f));
    }
}
