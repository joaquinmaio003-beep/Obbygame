using System.Collections;
using UnityEngine;

// Parte de BarcoHundido: LOS GOLPES DE AFUERA. El pez embiste la compuerta, el techo o la proa, el barco se mece, choca con las rocas de abajo
// y llueve oxido. Las demas variables estan en BarcoHundido.cs
public partial class BarcoHundido
{
    // Un golpe fuerte: el barco entero se corre para donde le pegaron, se inclina y vuelve balanceandose.
    void Sacudir(float fuerza) { Sacudir(fuerza, Vector2.right, 1f); }

    // hacia: para donde va el golpe. inclina: 1 = se levanta de atras, -1 = se levanta de adelante.
    void Sacudir(float fuerza, Vector2 hacia, float inclina)
    {
        golpeHacia = hacia;
        golpeInclina = inclina;
        mecerT = 0f;
        mecerFuerza = fuerza * sacudon;
        toco = 0;
        Sonidos.Play(golpeSound, "roca_grande_cae");
        Sonidos.Play(null, "roca_impacto");
        Sonidos.Play(null, "plataforma_cruje", 0.8f);
        camara.Shake(0.35f, 0.06f + 0.12f * fuerza);
        LlueveOxido(Mathf.RoundToInt(12f * fuerza));
    }

    void Mecerse()
    {
        if (mecerT > 3f) return;
        mecerT += Time.deltaTime;
        float k = mecerFuerza * Mathf.Exp(-2.4f * mecerT);
        if (mecerT > 3f) k = 0f;
        var giro = Quaternion.Euler(0f, 0f, -1.3f * golpeInclina * k * Mathf.Sin(mecerT * 7.5f));
        Vector3 eje = Lugar(347f, 379f);
        float salto = Mathf.Abs(Mathf.Sin(mecerT * 7.5f));   // salta sobre las rocas y vuelve a caer
        transform.SetPositionAndRotation(eje + giro * (basePos - eje) + new Vector3(0.4f * golpeHacia.x * k * Mathf.Sin(mecerT * 8f), 0.3f * k * salto + 0.35f * golpeHacia.y * k * Mathf.Sin(mecerT * 16f), 0f), giro);
        int golpes = (int)(mecerT * 7.5f / Mathf.PI);
        if (golpes > toco && k > 0.08f) { toco = golpes; ChocarRocas(k); }
    }
    int toco;
    Vector2 golpeHacia = Vector2.right;
    float golpeInclina = 1f;

    // El casco pega contra las rocas de abajo: salta piedra y suena.
    void ChocarRocas(float fuerza)
    {
        if (apoyos == null || apoyos.Length == 0) return;
        Sonidos.Play(null, "roca_golpe_agua", Mathf.Clamp01(0.3f + fuerza));
        foreach (var a in apoyos)
        {
            if (a == null) continue;
            for (int i = 0; i < 4 + (int)(5f * fuerza); i++)
            {
                Color c = i % 3 == 0 ? new Color(0.55f, 0.58f, 0.69f) : i % 3 == 1 ? new Color(0.35f, 0.36f, 0.44f) : new Color(0.2f, 0.21f, 0.25f);
                PixelVolador.Lanzar(CinematicaTren.PixelBlanco, null, c, 0, 5, a.position + Vector3.right * Random.Range(-1f, 1f), Vector3.one * Random.Range(0.09f, 0.2f),
                                    new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(1f, 3.5f)) * Mathf.Clamp(fuerza, 0.5f, 1.3f), Random.Range(0.5f, 0.9f));
            }
        }
    }

    // Con los golpes se desprende oxido de los techos.
    void LlueveOxido(int cuantos)
    {
        for (int i = 0; i < cuantos; i++)
        {
            float x = obby.transform.position.x + Random.Range(-9f, 9f);
            float y = Lugar(0f, i % 2 == 0 ? 214f : 299f).y;
            if (x < Lugar(20f, 0f).x || x > Lugar(600f, 0f).x) continue;
            Color c = i % 3 == 0 ? new Color(0.95f, 0.39f, 0.12f) : new Color(0.38f, 0.15f, 0.13f);
            PixelVolador.Lanzar(CinematicaTren.PixelBlanco, null, c, 0, 5, new Vector3(x, y, 0f), Vector3.one * (i % 2 == 0 ? 0.09f : 0.13f),
                                new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-1f, 0f)), Random.Range(0.6f, 1f));
        }
    }

    Vector3 AfueraDeLaCompuerta(float lejos) => Lugar(10f, 292f) + Vector3.left * lejos;

    // Los lados del barco donde pega: 0 = la compuerta (atras), 1 = el techo (arriba de donde anda Obby), 2 = la proa (adelante).
    void Lado(int cual, out Vector3 lejos, out Vector3 cerca, out Vector2 hacia, out int mira)
    {
        if (cual == 1)
        {
            bool enElPuente = obby.transform.position.y > Lugar(0f, 207f).y;
            cerca = Lugar(enElPuente ? 485f : Mathf.Clamp(PixelX(), 110f, 265f), enElPuente ? 50f : 192f) + Vector3.up * (pez.HastaAbajo - 0.2f);
            lejos = cerca + new Vector3(0f, 4.5f, 0f);
            hacia = Vector2.down;
            mira = obby.transform.position.x < cerca.x ? -1 : 1;
        }
        else if (cual == 2)
        {
            cerca = Lugar(630f, 285f) + Vector3.right * pez.HastaAdelante;
            lejos = cerca + Vector3.right * 4f;
            hacia = Vector2.left;
            mira = -1;
        }
        else
        {
            cerca = AfueraDeLaCompuerta(pez.HastaAdelante);
            lejos = AfueraDeLaCompuerta(pez.HastaAdelante + 3.5f);
            hacia = Vector2.right;
            mira = 1;
        }
    }

    // Mientras corre el tiempo el pez da vueltas por atras del barco y pega cada vez de un lado distinto, cada vez mas seguido.
    IEnumerator Golpear()
    {
        int lado = 0;
        while (jugando)
        {
            float k = 1f - Mathf.Clamp01(falta / segundos);
            lado = falta < 4.5f ? 0 : (lado + Random.Range(1, 3)) % 3;   // nunca dos veces el mismo; al final, a la compuerta: por ahi entra
            Lado(lado, out Vector3 lejos, out Vector3 cerca, out Vector2 hacia, out int mirando);
            yield return Viajar(lejos, Mathf.Max(Mathf.Lerp(2.1f, 0.5f, k), Vector2.Distance(pez.transform.position, lejos) / 32f), true);
            if (!jugando) yield break;
            pez.Mirar(mirando);
            if (lado == 0) { yield return EmbestirCompuerta(k); continue; }
            pez.Hacer(PezMonstruo.Gesto.Abre);
            for (float t = 0f; t < 0.26f; t += Time.deltaTime)
            {
                pez.transform.position = Vector3.Lerp(lejos, cerca, (t / 0.26f) * (t / 0.26f));
                yield return null;
                if (!jugando) yield break;
            }
            pez.transform.position = cerca;
            float fuerza = 0.75f + 0.4f * k;
            Sacudir(fuerza, hacia, lado == 2 || cerca.x < Lugar(347f, 0f).x ? -1f : 1f);
            if (lado == 2) Oxido(12, 585f, -1f);
            else LlueveOxido(16);
            StartCoroutine(SacudirAObby(1f + 0.4f * k, hacia));
            Burbujear(cerca + (Vector3)hacia * (lado == 1 ? pez.HastaAbajo : pez.HastaAdelante), 6);
        }
    }

    // A la compuerta le pega distinto: retrocede temblando de bronca, se lanza de cabeza, se aplasta contra la chapa, la empuja y sale mareado.
    IEnumerator EmbestirCompuerta(float k)
    {
        Vector3 lejos = pez.transform.position, atras = lejos + Vector3.left * 2.5f, cerca = AfueraDeLaCompuerta(pez.HastaAdelante);
        float carrera = Mathf.Lerp(0.5f, 0.3f, k);
        pez.Hacer(PezMonstruo.Gesto.Toma);
        for (float t = 0f; t < carrera; t += Time.deltaTime)
        {
            float q = Mathf.SmoothStep(0f, 1f, t / carrera);
            pez.transform.position = Vector3.Lerp(lejos, atras, q) + new Vector3(Mathf.Sin(t * 70f) * 0.07f, Mathf.Sin(t * 57f) * 0.07f, 0f) * q;
            yield return null;
            if (!jugando) yield break;
        }
        pez.Hacer(PezMonstruo.Gesto.Embiste);
        for (float t = 0f; t < 0.22f; t += Time.deltaTime)
        {
            pez.transform.position = Vector3.Lerp(atras, cerca, (t / 0.22f) * (t / 0.22f));
            yield return null;
            if (!jugando) yield break;
        }
        pez.Hacer(PezMonstruo.Gesto.Choca);
        StartCoroutine(Impacto(3f + 3f * k, 0.85f + 0.4f * k));
        StartCoroutine(SacudirAObby(1f + 0.4f * k, Vector2.right));
        Burbujear(Lugar(20f, 300f), 8);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)   // sigue haciendo fuerza, hundido en la chapa
        {
            pez.transform.position = cerca + Vector3.right * (0.4f * Mathf.Exp(-5f * t)) + Vector3.up * (Mathf.Sin(t * 60f) * 0.05f);
            yield return null;
            if (!jugando) yield break;
        }
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)   // se despega mareado
        {
            pez.transform.position = Vector3.Lerp(cerca, lejos, Mathf.SmoothStep(0f, 1f, t / 0.3f)) + Vector3.up * (Mathf.Sin(t * 14f) * 0.2f);
            yield return null;
            if (!jugando) yield break;
        }
    }

    // La chapa se comba para adentro, rebota y vuelve a quedar derecha.
    static readonly int[] Combada = { 0, 0, 1, 0, 1, 2, 3, 2 };
    IEnumerator Abollar()
    {
        var sr = compuerta.GetComponent<SpriteRenderer>();
        if (derecha == null) derecha = sr.sprite;
        if (compuertaGolpeada == null || compuertaGolpeada.Length < 4) yield break;
        int turno = ++abolladas;
        foreach (int i in Combada)
        {
            sr.sprite = compuertaGolpeada[i];
            yield return new WaitForSeconds(0.05f);
            if (turno != abolladas) yield break;   // le pego de nuevo
        }
        sr.sprite = derecha;
    }
    Sprite derecha;
    int abolladas;

    // El pez va nadando de un lado a otro, por atras del barco.
    IEnumerator Viajar(Vector3 hasta, float dura, bool soloJugando)
    {
        Vector3 de = pez.transform.position;
        hasta.z = de.z;
        pez.Delante(false);
        pez.Hacer(PezMonstruo.Gesto.Nada);
        if (Mathf.Abs(hasta.x - de.x) > 4f) pez.Mirar(hasta.x < de.x ? -1 : 1);
        for (float t = 0f; t < dura && (jugando || !soloJugando); t += Time.deltaTime)
        {
            pez.transform.position = Vector3.Lerp(de, hasta, Mathf.SmoothStep(0f, 1f, t / dura)) + Vector3.up * (Mathf.Sin(t * 3f) * 0.3f * (1f - t / dura));
            yield return null;
        }
        if (jugando || !soloJugando) pez.transform.position = hasta;
    }

    // Para los dos finales: este donde este, vuelve frente a la compuerta a tomar envion.
    IEnumerator VolverALaCompuerta()
    {
        Vector3 lejos = AfueraDeLaCompuerta(pez.HastaAdelante + 3.5f);
        yield return Viajar(lejos, Mathf.Clamp(Vector2.Distance(pez.transform.position, lejos) / 50f, 0.25f, 1f), false);
        pez.Mirar(1);
    }

    // El golpe lo zarandea: salta y se tambalea. Es solo el dibujo: sigue nadando igual y para donde quiera.
    IEnumerator SacudirAObby(float fuerza, Vector2 hacia)
    {
        for (float t = 0f; t < 0.55f && jugando; t += Time.deltaTime)
        {
            float k = fuerza * Mathf.Exp(-5f * t);
            Vector2 costado = new Vector2(-hacia.y, hacia.x);
            anim.Sacudida = hacia * (0.28f * k * Mathf.Cos(t * 26f)) + costado * (0.16f * k * Mathf.Sin(t * 34f));
            anim.Giro = (hacia.x < 0f ? 20f : -20f) * k * Mathf.Sin(t * 22f);
            yield return null;
        }
        anim.Sacudida = Vector2.zero;
        anim.Giro = 0f;
    }

    // La compuerta se sacude y salta oxido.
    IEnumerator Impacto(float grados, float fuerza)
    {
        Sacudir(fuerza);
        Oxido(14);
        StartCoroutine(Abollar());
        for (float t = 0f; t < 0.45f && compuerta.gameObject.activeSelf; t += Time.deltaTime)
        {
            Girar(-grados * Mathf.Exp(-8f * t) * Mathf.Cos(t * 45f));
            yield return null;
        }
        if (compuerta.gameObject.activeSelf) Girar(0f);
    }

    void Oxido(int cuantos, float x = 12f, float haciaX = 1f)
    {
        for (int i = 0; i < cuantos; i++)
        {
            Color c = i % 3 == 0 ? new Color(0.95f, 0.39f, 0.12f) : i % 3 == 1 ? new Color(0.38f, 0.15f, 0.13f) : new Color(0.34f, 0.31f, 0.36f);
            PixelVolador.Lanzar(CinematicaTren.PixelBlanco, null, c, 0, 5, Lugar(x, Random.Range(225f, 360f)), Vector3.one * 0.1f,
                                new Vector2(haciaX * Random.Range(0.5f, 3f), Random.Range(0f, 2.5f)), Random.Range(0.5f, 0.9f));
        }
    }

    // El pez la revienta: la compuerta se deshace en pixeles.
    void RomperCompuerta()
    {
        Sacudir(1.7f);
        Sonidos.Play(null, "plataforma_rompe");
        if (compuerta.TryGetComponent(out SpriteRenderer sr)) EnemigoFX.Pixelar(sr, null, 1.4f);
        Oxido(18);
        if (topeCompuerta != null) topeCompuerta.enabled = false;
        compuerta.gameObject.SetActive(false);
    }
}
