using System.Collections;
using UnityEngine;

// Parte de CinematicaFinalTren: EL BOTE. Obby cae arriba de un bote salvavidas que tiene una red de pesca tirada en el
// medio: queda enredado, el bote se da vuelta y se va para el fondo adentro de la red (se desenreda en el nivel del agua).
// Si 'bote' queda vacio, se zambulle derecho como antes. Las demas variables estan en CinematicaFinalTren.cs
public partial class CinematicaFinalTren
{
    [Header("El bote")]
    [Tooltip("El bote con la red adentro, flotando donde va a caer. Vacio = cae derecho al agua.")]
    public SpriteRenderer bote;
    [Tooltip("El mismo bote sin la red.")]
    public Sprite boteVacio;
    public AudioClip golpeBote;

    const float ArribaDelBote = 0.6f;   // del centro del bote al centro de Obby parado encima
    const float DeCabezaEnLaRed = 0.6f, SeEndereza = 0.25f;   // cae clavado, pataleando, y se da vuelta
    const float Forcejea = 2.1f, Vuelca = 0.55f;

    bool enredado;
    Vector3 boteQuieto;               // donde flota, respecto de la tierra
    float boteGiro;
    bool boteConObby;

    // Se mece en el agua (mientras no lo maneja la caida). Dado vuelta queda flotando asi.
    void FlotarBote()
    {
        if (bote == null || boteConObby) return;
        bote.transform.localPosition = boteQuieto + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * 0.05f);
        bote.transform.localRotation = Quaternion.Euler(0f, 0f, boteGiro + Mathf.Sin(Time.time * 1.7f) * 2.5f);
    }

    // Donde aterriza: arriba del bote (la tierra todavia avanza un poquito cuando salta) o en el agua.
    Vector3 DondeCae => bote == null ? obbyCae.position
        : tierraFinal + boteQuieto + Vector3.up * ArribaDelBote;

    IEnumerator CaerEnElBote()
    {
        boteConObby = true;
        Transform b = bote.transform;
        Vector3 centro = tierraFinal + boteQuieto;

        // el golpe: el bote se hunde, salta agua a los costados y la red se le cierra encima
        Sonidos.Play(golpeBote, "bote_golpe");
        Sonidos.Play(null, "red_atrapa");
        camara.Shake(0.3f, 0.16f);
        if (boteVacio != null) bote.sprite = boteVacio;
        Salpicar(centro + Vector3.left * 0.7f, 12);
        Salpicar(centro + Vector3.right * 0.7f, 12);
        enredado = true;
        anim.Dibujo.sortingOrder = bote.sortingOrder + 1;
        anim.Inclinado = 0f;

        // queda de cabeza pataleando, se endereza y forcejea: el bote se mueve cada vez mas
        Vector3 camDesde = camaraFinal.position, camHasta = new Vector3(centro.x + 1.5f, centro.y + 2.4f, camDesde.z);
        float giro = 0f;
        for (float t = 0f; t < Forcejea; t += Time.deltaTime)
        {
            float hundido = -0.45f * Mathf.Sin(9f * t) * Mathf.Exp(-3f * t);
            giro = Mathf.Sin(t * 7f) * (3f + 9f * t);
            b.SetPositionAndRotation(centro + Vector3.up * hundido, Quaternion.Euler(0f, 0f, giro));
            obby.transform.position = b.position + b.rotation * Vector3.up * ArribaDelBote;
            float deCabeza = 165f * (1f - Mathf.SmoothStep(0f, 1f, (t - DeCabezaEnLaRed) / SeEndereza));
            anim.Pose = ObbyEnredado.Forcejeando(deCabeza > 90f ? 18f : 13f);
            anim.Giro = giro + deCabeza;
            camara.MoverSala(Vector3.Lerp(camDesde, camHasta, Mathf.SmoothStep(0f, 1f, t / Forcejea)));
            yield return null;
        }

        // se pasa de rosca: el bote se da vuelta y lo tira al agua
        Vector3 de = obby.transform.position, a = centro + new Vector3(-1.2f, -0.45f, 0f);
        float giroObby = anim.Giro;
        for (float t = 0f; t < Vuelca; t += Time.deltaTime)
        {
            float k = t / Vuelca;
            b.SetPositionAndRotation(centro + Vector3.down * (0.2f * Mathf.Sin(k * Mathf.PI)), Quaternion.Euler(0f, 0f, Mathf.Lerp(giro, 180f, k * k)));
            obby.transform.position = Vector3.Lerp(de, a, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.5f);
            anim.Giro = Mathf.Lerp(giroObby, 110f, k);
            anim.Pose = ObbyEnredado.Forcejeando(16f);
            yield return null;
        }
        obby.transform.position = a;
        boteGiro = 180f;
        boteConObby = false;
    }

    // Bajando enredado: se va dando vueltas despacio y forcejea de a ratos.
    void BajarEnredado()
    {
        anim.Inclinado = 0f;
        anim.Giro = Mathf.MoveTowards(anim.Giro, Mathf.Sin(Time.time * 1.7f) * 14f, 130f * Time.deltaTime);
        anim.Pose = ObbyEnredado.Forcejeando(9f);
    }
}
