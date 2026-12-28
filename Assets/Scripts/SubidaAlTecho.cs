using System.Collections;
using UnityEngine;

/// <summary>
/// ARRANQUE DEL NIVEL 9 (el techo del tren): Obby aparece en el balconcito de atras del ultimo vagon, pega
/// ve al soldado de la baliza parado en el techo, que se escapa corriendo para el lado de la locomotora, pega un salto, se
/// sube y ahi se le devuelve el control y empieza la persecucion (TechoDelTren).
/// Como es un nivel aparte, si pierde las 3 vidas vuelve a empezar desde aca y no desde la cueva.
/// </summary>
public class SubidaAlTecho : MonoBehaviour
{
    [Tooltip("El balconcito de atras del tren, donde aparece.")]
    public Transform balcon;
    [Tooltip("Sobre el techo: hasta aca camina despues de subirse. Tambien es donde reaparece si se cae.")]
    public Transform techo;
    [Tooltip("La pelea: navecitas, soldados y carteles.")]
    public TechoDelTren pelea;
    [Tooltip("Segundos que se lo ve quieto en el balcon antes de saltar.")]
    public float espera = 0.9f;

    PlayerController2D obby;

    IEnumerator Start()
    {
        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby == null || balcon == null || techo == null || pelea == null)
        {
            Debug.LogWarning("SubidaAlTecho: falta Obby o alguno de los puntos.", this);
            yield break;
        }
        var rb = obby.GetComponent<Rigidbody2D>();
        var vidas = obby.GetComponent<PlayerRespawn>();

        obby.BloquearControl(this, true);
        obby.MoverSolo = 0f;
        Poner(rb, balcon.position);
        obby.ApoyarEnElPiso(4f);
        obby.MirarHacia(1);
        pelea.PonerCamara(CameraFollow2D.Principal);
        if (vidas != null) vidas.SetCheckpoint(techo.position, 1);
        // el soldado ya esta en el techo desde el primer momento y se escapa; si vuelve a empezar porque se murio, ya esta alla
        bool primera = vidas == null || !vidas.VieneDeMorir;
        if (primera) pelea.PonerSoldado(); else pelea.SoldadoListo();
        yield return new WaitForSeconds(espera);
        if (primera) yield return pelea.MostrarSoldado();

        // salta y, ya arriba del borde, avanza sobre el techo
        obby.SaltarSolo();
        float alto = techo.position.y - 0.05f, limite = Time.time + 2f;
        while (obby.transform.position.y < alto && Time.time < limite) yield return null;
        obby.MoverSolo = 0.5f;
        limite = Time.time + 2.5f;
        while (obby.transform.position.x < techo.position.x && Time.time < limite) yield return null;
        obby.MoverSolo = 0f;
        if (obby.transform.position.x < techo.position.x - 0.5f) Poner(rb, techo.position);   // por las dudas: arriba igual

        yield return new WaitForSeconds(0.2f);
        obby.BloquearControl(this, false);
        pelea.Empezar(obby);
    }

    /// <summary>Saltea el comienzo y la corrida: va directo al final. Lo usa el truco de prueba (TrucoTren).</summary>
    public void Saltear()
    {
        if (obby == null || pelea == null || pelea.Andando) return;
        StopAllCoroutines();
        obby.MoverSolo = 0f;
        obby.BloquearControl(this, false);
        pelea.Empezar(obby);
        pelea.GanarYa();
    }

    void Poner(Rigidbody2D rb, Vector3 donde)
    {
        donde.z = obby.transform.position.z;
        obby.transform.position = donde;
        rb.position = donde;
        rb.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    void OnDisable()
    {
        if (obby == null) return;
        obby.MoverSolo = 0f;
        obby.BloquearControl(this, false);
    }
}
