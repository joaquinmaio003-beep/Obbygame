using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Parte de BarcoHundido: LOS DOS FINALES. Capturado: Obby corre a la palanca, el pez entra y la red le cae encima;
// despues se escapa por la misma compuerta por la que entro y se va para la derecha.
// Comido: se acabo el tiempo, el pez rompe la compuerta y se lo traga. Las demas variables estan en BarcoHundido.cs
public partial class BarcoHundido
{
    IEnumerator Capturado()
    {
        if (vidas != null && !vidas.EmpezarFestejo()) yield break;   // desde aca nada lo lastima
        var quien = new CapturaDelPez();
        obby.BloquearControl(quien, true);
        Frenar();
        reloj.Ganar();
        yield return new WaitForSeconds(0.3f);   // la ultima pieza termina de encajar

        // 1) corre a la palanca, mientras el pez va a tomar envion
        var vuelve = StartCoroutine(VolverALaCompuerta());
        yield return Nadar(13f, HastaLaPalanca());
        obby.MirarHacia(1);
        yield return vuelve;

        // 2) el pez rompe la compuerta y entra: Obby ya esta tirando, y la red le cae apenas llega abajo
        Vector3 abajoDeLaRed = Lugar(97f, 366f) + Vector3.up * (pez.HastaAbajo + 0.1f);
        MirarDos(97f, 300f, 394f, 330f);
        StartCoroutine(EntraElPez(abajoDeLaRed));
        bool cayo = false;
        yield return Tirar(palancaTrampa, trampaBajada, "obby_palanca_agua", false, () => { cayo = true; StartCoroutine(CaeLaRed(abajoDeLaRed)); });
        while (!cayo) yield return null;
        yield return new WaitForSeconds(0.9f);

        // 3) lo mira un momento y se va por donde entro, por arriba del pez
        obby.MirarHacia(-1);
        yield return new WaitForSeconds(0.4f);
        camara.SoltarFoco();
        yield return Nadar(11f, Lugar(240f, 326f), Lugar(186f, 300f), Lugar(176f, 248f), Lugar(100f, 234f), Lugar(-14f, 238f));
        StartCoroutine(Desvanecer(afuera, 1f, 0.5f));
        PonerLuz(luzAfuera);
        yield return Nadar(11f, Lugar(-70f, 212f));
        anim.Dibujo.sortingOrder = afuera.sortingOrder + 2;   // ya afuera: pega la vuelta y cruza por delante del barco, para la derecha
        yield return Nadar(12f, Lugar(-40f, 166f), Lugar(110f, 146f));

        int actual = SceneManager.GetActiveScene().buildIndex;
        int siguiente = actual >= 0 && actual + 1 < SceneManager.sceneCountInBuildSettings ? actual + 1 : Mathf.Max(0, actual);
        Sonidos.Play(null, "nivel_completo");
        ScreenFader.Instance.CambiarDeNivel(siguienteEscena, siguiente, "", null, fundido, 0f);
        yield return Nadar(12f, Lugar(900f, 100f));   // sigue nadando a la derecha mientras se funde
    }

    IEnumerator EntraElPez(Vector3 abajoDeLaRed)
    {
        pez.Hacer(PezMonstruo.Gesto.Toma);
        yield return new WaitForSeconds(0.2f);
        pez.Hacer(PezMonstruo.Gesto.Embiste);
        yield return Llevar(pez.transform, AfueraDeLaCompuerta(pez.HastaAdelante), 0.3f);
        RomperCompuerta();
        Sonidos.Play(rugidoSound, "jefe_aviso");
        pez.Delante(true);
        pez.Hacer(PezMonstruo.Gesto.Abre);
        yield return Llevar(pez.transform, abajoDeLaRed + Vector3.left * 0.6f, 0.5f);
        StartCoroutine(Merodear(abajoDeLaRed));
    }

    // De donde termino de armar la trampa hasta la palanca, sin cruzar el piso del medio.
    Vector3[] HastaLaPalanca()
    {
        Vector3 palanca = Lugar(386f, 354f);
        return obby.transform.position.y > Lugar(0f, 300f).y ? new[] { Lugar(182f, 314f), palanca } : new[] { palanca };
    }

    float PixelX() => quieto.inverse.MultiplyPoint3x4(obby.transform.position).x * Pixeles;

    bool atrapado;

    IEnumerator Merodear(Vector3 medio)
    {
        Vector3 de = pez.transform.position;
        for (float t = 0f; !atrapado; t += Time.deltaTime)
        {
            Vector3 quiere = medio + new Vector3(Mathf.Sin(t * 2.2f) * 0.35f, Mathf.Sin(t * 3.1f) * 0.2f, 0f);
            pez.transform.position = Vector3.Lerp(de, quiere, Mathf.Clamp01(t / 0.5f));
            pez.Hacer(Mathf.Repeat(t, 1f) < 0.5f ? PezMonstruo.Gesto.Abre : PezMonstruo.Gesto.Nada);
            yield return null;
        }
    }

    // La red se suelta del techo, le cae encima y lo aplasta contra el piso. Queda forcejeando abajo.
    IEnumerator CaeLaRed(Vector3 medio)
    {
        Sonidos.Play(null, "red_tira");
        Transform r = redColgada.transform;
        Vector3 de = r.position;
        float piso = Lugar(0f, 366f).y;
        for (float t = 0f; t < 0.34f; t += Time.deltaTime)
        {
            float k = t / 0.34f;
            r.position = de + Vector3.down * (k * k * 5f) + Vector3.left * (k * 1.2f);   // se abre mientras cae
            r.localScale = Vector3.one * (1f + 0.3f * k);
            yield return null;
        }
        atrapado = true;
        redColgada.enabled = false;
        redCaida.enabled = true;
        float alto = redCaida.bounds.size.y;
        redCaida.transform.position = new Vector3(medio.x - 0.1f, piso + alto * 0.5f, 0f);
        redCaida.sortingOrder = pez.Orden + 1;
        pez.Hacer(PezMonstruo.Gesto.Atrapado);
        pez.transform.position = new Vector3(medio.x, piso + pez.HastaAbajo, pez.transform.position.z);
        Sonidos.Play(redSound, "red_atrapa");
        Sacudir(0.9f);
        Burbujear(medio, 22);

        Vector3 quieto = pez.transform.position, redQuieta = redCaida.transform.position;
        for (float t = 0f; ; t += Time.deltaTime)
        {
            float fuerza = Mathf.Repeat(t, 1.5f) < 0.6f ? 1f : 0.15f;   // tironea de a ratos
            var tiron = new Vector3(Mathf.Sin(t * 40f) * 0.06f, Mathf.Abs(Mathf.Sin(t * 23f)) * 0.08f, 0f) * fuerza;
            pez.transform.position = quieto + tiron;
            redCaida.transform.position = redQuieta + tiron * 0.7f;
            yield return null;
        }
    }

    IEnumerator Comido()
    {
        var quien = new PezComeAObby();
        obby.BloquearControl(quien, true);
        Frenar();
        reloj.Perder();
        obby.MirarHacia(compuerta.position.x < obby.transform.position.x ? -1 : 1);
        var signo = Signo();
        Sonidos.Play(null, "obby_susto");
        yield return new WaitForSeconds(0.35f);

        // 1) revienta la compuerta y entra con la boca abierta
        MirarLugar(110f, 300f);
        yield return VolverALaCompuerta();
        pez.Hacer(PezMonstruo.Gesto.Toma);
        yield return new WaitForSeconds(0.25f);
        pez.Hacer(PezMonstruo.Gesto.Embiste);
        yield return Llevar(pez.transform, AfueraDeLaCompuerta(pez.HastaAdelante), 0.3f);
        RomperCompuerta();
        Sonidos.Play(rugidoSound, "jefe_aviso");
        pez.Delante(true);
        pez.Mirar(1);
        Vector3 enLaBodega = Lugar(92f, 366f) + Vector3.up * (pez.HastaAbajo + 0.6f);
        yield return Llevar(pez.transform, enLaBodega, 0.5f);
        pez.Hacer(PezMonstruo.Gesto.Abre);

        // 2) al entrar el agua de golpe se arma una corriente que arrastra a Obby por los huecos, derecho a la boca
        camara.SoltarFoco();
        if (signo != null) Destroy(signo);
        if (enMano != null) { enMano.Soltar(); enMano = null; Peso(false); }
        PonerLuz(luzAdentro * 0.6f);
        Sonidos.Play(null, "roca_arrastra_agua");
        Vector3 o = enLaBodega + Vector3.right * pez.HastaLaBoca;
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        float vel = 5f, giro = 0f;
        foreach (Vector3 hasta in HastaLaBodega(o))
            while (true)
            {
                Vector3 d = hasta - obby.transform.position;
                d.z = 0f;
                vel = Mathf.MoveTowards(vel, 20f, 22f * Time.deltaTime);
                giro += vel * 42f * Time.deltaTime;
                anim.Giro = giro;
                float paso = vel * Time.deltaTime;
                if (hasta == o && d.magnitude < 4.5f) pez.Hacer(PezMonstruo.Gesto.Muerde);   // cierra justo cuando llega
                if (d.magnitude <= paso) { obby.transform.position = new Vector3(hasta.x, hasta.y, obby.transform.position.z); break; }
                obby.transform.position += d.normalized * paso;
                yield return null;
            }

        // 3) un bocado: se apaga el farol y quedan las burbujas
        anim.Giro = 0f;
        anim.SetVisible(false);
        farol.enabled = false;
        Sonidos.Play(mordidaSound, "aplastar");
        camara.Shake(0.4f, 0.25f);
        Burbujear(o, 16);
        if (vidas != null) vidas.Morir(Muerte.Comido);
        yield return new WaitForSeconds(0.15f);
        pez.Hacer(PezMonstruo.Gesto.Nada);   // se va tranquilo, con la boca cerrada
        yield return Llevar(pez.transform, pez.transform.position + Vector3.left * 1.5f, 1.6f);
    }

    // Por donde lo lleva la corriente desde donde este: siempre por las aberturas, nunca a traves de una pared.
    System.Collections.Generic.List<Vector3> HastaLaBodega(Vector3 boca)
    {
        var camino = new System.Collections.Generic.List<Vector3>();
        Vector3 l = quieto.inverse.MultiplyPoint3x4(obby.transform.position);
        float x = l.x * Pixeles, y = AltoDibujo - l.y * Pixeles;
        if (y < 134f) { camino.Add(Lugar(483f, 108f)); camino.Add(Lugar(483f, 168f)); }   // el puente
        if (y < 207f) { camino.Add(Lugar(408f, 178f)); camino.Add(Lugar(408f, 240f)); }   // la cabina
        if (y < 290f && x > 306f) { camino.Add(Lugar(344f, 262f)); camino.Add(Lugar(344f, 326f)); }   // arriba, adelante
        else if (y < 290f && x > 188f) camino.Add(Lugar(180f, 262f));   // arriba, atras
        camino.Add(boca);
        return camino;
    }

    // Burbujas que suben desde un lugar y se van.
    void Burbujear(Vector3 donde, int cuantas)
    {
        var b = FindFirstObjectByType<Burbujas>();
        if (b == null || b.dibujo == null) return;
        for (int i = 0; i < cuantas; i++) StartCoroutine(Burbuja(b.dibujo, donde + (Vector3)(Random.insideUnitCircle * 0.9f), Random.Range(0.5f, 1.3f)));
    }

    static IEnumerator Burbuja(Sprite dibujo, Vector3 p, float tamano)
    {
        var sr = new GameObject("Burbuja").AddComponent<SpriteRenderer>();
        sr.sprite = dibujo;
        sr.sortingOrder = 12;
        sr.transform.localScale = Vector3.one * tamano;
        float vel = Random.Range(1.5f, 3.5f), vida = Random.Range(0.8f, 1.6f), fase = Random.value * 6f;
        for (float t = 0f; t < vida; t += Time.deltaTime)
        {
            sr.transform.position = p + new Vector3(Mathf.Sin(t * 6f + fase) * 0.15f, vel * t, 0f);
            sr.color = new Color(1f, 1f, 1f, 1f - t / vida);
            yield return null;
        }
        Destroy(sr.gameObject);
    }
}
