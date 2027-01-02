using System.Collections;
using UnityEngine;

// Parte de BarcoHundido: LA ENTRADA. Obby viene tranquilo, una sombra enorme cruza por el fondo, se da vuelta y el pez se
// le viene encima: huye mas rapido que el, entra, baja la palanca y el pez se estrella contra la compuerta cerrada.
// Las demas variables estan en BarcoHundido.cs
public partial class BarcoHundido
{
    const float Tranquilo = 3.4f, Huyendo = 15f, VelocidadDelPez = 9.5f;   // Obby le saca ventaja
    const float FrenaA = 36f;   // a cuantas unidades del barco se da cuenta

    IEnumerator Entrada()
    {
        var quien = new EntradaAlBarco();
        obby.BloquearControl(quien, true);
        PonerLuz(luzAfuera, true);
        Girar(abierta);
        if (topeCompuerta != null) topeCompuerta.enabled = false;
        Vector3 boca = Lugar(0f, 296f);
        pez.gameObject.SetActive(false);
        obby.MirarHacia(1);
        camara.SnapToTarget();

        // 1) viene nadando y por atras pasa algo enorme: el no lo ve
        float desde = Time.time;
        StartCoroutine(PasaPorAtras(1.3f));
        yield return Nadar(Tranquilo, new Vector3(boca.x - FrenaA, obby.transform.position.y + 0.6f, 0f));
        while (Time.time < desde + 4.4f) yield return null;

        // 2) algo sintio: se da vuelta, y ahi viene
        yield return new WaitForSeconds(0.35f);
        Vector3 aca = obby.transform.position;
        pez.gameObject.SetActive(true);
        pez.Delante(false);
        pez.Mirar(1);
        pez.Hacer(PezMonstruo.Gesto.Nada);
        pez.transform.position = aca + new Vector3(-pez.HastaAdelante - 15f, 0.4f, 0f);
        obby.MirarHacia(-1);
        huye = false;
        StartCoroutine(CamaraDeLaHuida());
        pez.Hacer(PezMonstruo.Gesto.Abre);
        StartCoroutine(Susto(0.35f));
        yield return Llevar(pez.transform, aca + new Vector3(-pez.HastaAdelante - 5.5f, 0.2f, 0f), 0.75f);

        // 3) apenas lo ve sale disparado: le saca ventaja, entra derecho por la compuerta y se tira a la palanca
        huye = true;
        StartCoroutine(Perseguir());
        StartCoroutine(AlLlegar(boca.x));
        yield return Nadar(Huyendo, boca, Lugar(60f, 310f));
        yield return Tirar(palancaCompuerta, compuertaBajada, "obby_palanca_naranja", true, () => StartCoroutine(CerrarCompuerta()));
        while (!cerrada) yield return null;
        obby.MirarHacia(-1);
        yield return new WaitForSeconds(0.5f);
        miraElBarco = false;
        sigueLaCamara = false;
        camara.SoltarFoco();
        yield return new WaitForSeconds(0.5f);
        obby.MirarHacia(1);
        obby.BloquearControl(quien, false);
        EmpezarReloj();
    }

    IEnumerator Susto(float espera)
    {
        yield return new WaitForSeconds(espera);
        var signo = Signo();
        Sonidos.Play(rugidoSound, "jefe_aviso");
        Sonidos.Play(null, "obby_susto");
        camara.Shake(0.3f, 0.07f);
        yield return new WaitForSeconds(0.8f);
        if (signo != null) Destroy(signo);
    }

    // Un poco antes de entrar se ve el barco por adentro, y la camara se queda mirando la compuerta: ahi pasa todo.
    IEnumerator AlLlegar(float bocaX)
    {
        while (obby.transform.position.x < bocaX - 7f) yield return null;
        StartCoroutine(Desvanecer(afuera, 0f, 0.45f));
        PonerLuz(luzAdentro);
        miraElBarco = true;
    }

    bool huye, miraElBarco, sigueLaCamara;

    // Una sola toma, pareja y siempre a la misma altura y distancia: se corre para atras para mostrar al pez, acompania la huida
    // y termina en la compuerta. Sin zoom: encuadrando a los dos se alejaba y se acercaba, y el fondo se descontrolaba.
    IEnumerator CamaraDeLaHuida()
    {
        if (mira == null) mira = new GameObject("Mira de la camara").transform;
        Vector3 p = camara.transform.position - (Vector3)camara.offset;
        float vel = 0f;
        mira.position = p;
        camara.Enfocar(mira, true);
        sigueLaCamara = true;
        while (sigueLaCamara)
        {
            float quiere = miraElBarco ? Lugar(35f, 0f).x : obby.transform.position.x - (huye ? 0f : 5f);   // huyendo queda un poco atras sola
            p.x = Mathf.SmoothDamp(p.x, quiere, ref vel, 0.25f);
            mira.position = p;
            yield return null;
        }
    }

    // La sombra cruza de derecha a izquierda, grande y borrosa, y todo tiembla apenas.
    IEnumerator PasaPorAtras(float espera)
    {
        yield return new WaitForSeconds(espera);
        if (sombraDelFondo == null) yield break;
        Transform s = sombraDelFondo.transform, c = camara.transform;
        float borde = Camera.main.orthographicSize * Camera.main.aspect + sombraDelFondo.bounds.extents.x + 0.5f;
        float y = obby.transform.position.y + 1f;
        sombraDelFondo.enabled = true;
        Sonidos.Play(null, "roca_arrastra_agua", 0.7f);
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            float k = t / 2.6f;
            s.position = new Vector3(c.position.x + Mathf.Lerp(borde, -borde, k), y + Mathf.Sin(k * 5f) * 0.4f, s.position.z);
            if (k > 0.25f && k < 0.75f) camara.Shake(0.1f, 0.025f);
            yield return null;
        }
        sombraDelFondo.enabled = false;
    }

    // Viene atras, pero Obby es mas rapido. Cuando la compuerta empieza a subir acelera para colarse, y se la lleva puesta ya cerrada.
    IEnumerator Perseguir()
    {
        float y = Lugar(0f, 292f).y, cerca = AfueraDeLaCompuerta(pez.HastaAdelante).x, v = VelocidadDelPez;
        Vector3 punta = Vector3.up * compuerta.GetComponent<SpriteRenderer>().sprite.bounds.size.y;
        yield return new WaitForSeconds(0.3f);   // ruge
        pez.Hacer(PezMonstruo.Gesto.Muerde);
        while (true)
        {
            bool sube = anguloCompuerta < abierta - 1f;
            if (sube) { v = Mathf.MoveTowards(v, 20f, 40f * Time.deltaTime); pez.Hacer(PezMonstruo.Gesto.Embiste); }
            Vector3 p = pez.transform.position;
            p.x += v * Time.deltaTime;
            p.y = Mathf.Lerp(p.y, y, 2.5f * Time.deltaTime);
            if (anguloCompuerta > 0f) p.x = Mathf.Min(p.x, Mathf.Min(compuerta.TransformPoint(punta).x - pez.HastaAdelante - 0.5f, cerca - 0.3f));   // que la compuerta no lo atraviese al subir
            else if (p.x >= cerca) { p.x = cerca; pez.transform.position = p; break; }
            pez.transform.position = p;
            yield return null;
        }
        golpeo = true;
        pez.Hacer(PezMonstruo.Gesto.Choca);   // se aplasta, queda mareado y se va para atras
        Vector3 de = pez.transform.position, a = AfueraDeLaCompuerta(pez.HastaAdelante + 3.5f);
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float k = 1f - (1f - t / 0.9f) * (1f - t / 0.9f);
            pez.transform.position = Vector3.Lerp(de, a, k) + Vector3.up * (Mathf.Sin(t * 14f) * 0.25f * (1f - k));
            yield return null;
        }
        pez.Hacer(PezMonstruo.Gesto.Nada);
    }

    bool cerrada;

    IEnumerator CerrarCompuerta()
    {
        Sonidos.Play(compuertaSound, "puerta_abre");
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            float k = t / 0.4f;
            Girar(abierta * (1f - k * k));
            yield return null;
        }
        Girar(0f);
        if (topeCompuerta != null) topeCompuerta.enabled = true;
        Sonidos.Play(null, "roca_impacto");
        camara.Shake(0.2f, 0.1f);
        while (!golpeo) yield return null;
        yield return Impacto(9f, 1.6f);
        cerrada = true;
    }

    bool golpeo;
}
