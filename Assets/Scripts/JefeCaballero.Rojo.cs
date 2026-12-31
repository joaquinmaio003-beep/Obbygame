using System.Collections;
using UnityEngine;

// Parte de JefeCaballero: los golpes que SOLO usa con la ultima vida (rojo). Nunca repite el mismo dos veces seguidas:
// - MOLINETE: se retuerce, gira como un trompo hacia Obby con la espada estirada y termina mareado.
// - CLAVADA: salta, clava la espada y salen piedras por el piso para los dos lados (se saltan).
// - TAJO PARA ARRIBA: se agacha y sube con la espada (de cerca, o si Obby esta mas alto).
// - ESPADA TIRADA: la revolea, se clava en la pared (o en el piso) y el salta a buscarla. Cae como un pisoton.
// Los cuatro avisan titilando, igual que los demas. De los de antes solo le quedan el dash ida y vuelta y el pisoton.
// Las rocas las tira recien despues de Red Attacks golpes, justo antes de cansarse.
public partial class JefeCaballero
{
    [Header("Golpes en rojo (ultima vida)")]
    [Tooltip("3 cuadros preparando, 4 girando y 3 mareado.")]
    public Anim molinete;     // jefe_molinete
    [Tooltip("2 preparando, 2 en el aire, 3 clavada y 1 sacandola.")]
    public Anim clavada;      // jefe_clavada
    [Tooltip("2 preparando, 3 subiendo y 1 cayendo.")]
    public Anim tajo;         // jefe_tajo
    [Tooltip("2 por tirar, 1 soltandola, 1 agachado sin espada, 1 en el aire, 2 arrancandola y 1 con la espada arriba.")]
    public Anim lanza;        // jefe_lanza
    [Tooltip("La espada sola dando una vuelta (el primer cuadro mira derecho para adelante).")]
    public Sprite[] espadaVuela;   // jefe_vuela
    [Tooltip("Las piedras que corren por el piso con la clavada.")]
    public Sprite[] onda;     // jefe_onda
    [Tooltip("Cuanto mas rapido camina, gira y vuelve a atacar en rojo (1.2 = 20% mas). Los avisos no se acortan.")]
    public float redSpeed = 1.2f;
    [Tooltip("Cuantos golpes hace en rojo antes de tirar las rocas y cansarse.")]
    public int redAttacks = 10;
    [Tooltip("Molinete: velocidad con la que avanza girando, y segundos que gira.")]
    public float spinSpeed = 8.5f;
    public float spinTime = 1.2f;
    [Tooltip("Clavada: velocidad de las piedras y hasta donde llegan.")]
    public float waveSpeed = 10f;
    public float waveReach = 11f;
    [Tooltip("Espada tirada: velocidad, y hasta donde llega derecho (si no hay pared antes, se clava en el piso).")]
    public float throwSpeed = 17f;
    public float throwReach = 14f;
    [Tooltip("Tajo para arriba: cuanto sube, en unidades.")]
    public float risingHeight = 3.4f;

    bool TieneRojo => UltimaVida && Tiene(molinete) && molinete.frames.Length >= 10
                      && Tiene(clavada) && clavada.frames.Length >= 8 && Tiene(tajo) && tajo.frames.Length >= 6;
    bool TieneLanza => Tiene(lanza) && lanza.frames.Length >= 8 && espadaVuela != null && espadaVuela.Length > 0;

    float Apuro => UltimaVida ? redSpeed : 1f;

    int ultimoRojo = -1;
    static readonly int[] s_sirven = new int[6];

    // Elige entre los que sirven a esta distancia, sin repetir el anterior.
    IEnumerator AtaqueRojo()
    {
        yield return EsperarApoyado();
        Encarar();
        float dx = Mathf.Abs(player.position.x - transform.position.x), dy = ObbyPies() - PiesY;
        float cerca = col.bounds.extents.x + punchRange;
        bool aMiAltura = Mathf.Abs(dy) < 1.3f;
        int n = 0;
        if (dx <= cerca + 1.2f && dy < risingHeight + 1f) s_sirven[n++] = 0;     // tajo para arriba
        if (aMiAltura && dx < spinSpeed * spinTime) s_sirven[n++] = 1;            // molinete
        if (aMiAltura && dx > cerca * 0.6f && dx < waveReach) s_sirven[n++] = 2;  // clavada
        if (aMiAltura && dx > cerca + 4f) s_sirven[n++] = 3;                      // dash ida y vuelta
        if (dx > cerca + 1f && dx <= stompDistance) s_sirven[n++] = 4;            // pisoton (sin roca: esas van al final)
        if (TieneLanza && aMiAltura && dx > cerca + 1.5f) s_sirven[n++] = 5;      // espada tirada
        for (int i = 0; i < n; i++)
            if (s_sirven[i] == ultimoRojo) { s_sirven[i] = s_sirven[--n]; break; }
        if (n == 0) { ultimoRojo = -1; yield return Seguir(1.4f); yield break; }   // no llega con ninguno: se acerca

        int cual = s_sirven[Random.Range(0, n)];
        // los nuevos tienen preferencia: los viejos salen la mitad de las veces que les tocaria
        if ((cual == 3 || cual == 4) && Random.value < 0.5f)
            for (int i = 0; i < n; i++) if (s_sirven[i] != 3 && s_sirven[i] != 4) { cual = s_sirven[i]; break; }
        ultimoRojo = cual;
        if (cual == 0) yield return TajoParaArriba();
        else if (cual == 1) yield return Molinete();
        else if (cual == 2) yield return Clavada();
        else if (cual == 5) yield return EspadaTirada();
        else if (cual == 3) yield return DashIdaYVuelta();
        else yield return Pisoton();
    }

    // Unos cuadros de una animacion, como si fueran otra.
    static Anim Parte(Anim a, int desde, int cuantos, float fps)
    {
        var p = new Anim { frames = new Sprite[cuantos], fps = fps };
        System.Array.Copy(a.frames, desde, p.frames, 0, cuantos);
        return p;
    }

    IEnumerator Molinete()
    {
        Encarar();
        const float Aviso = 0.5f;   // no se acorta con la furia: hay que tener tiempo de verlo
        Poner(Parte(molinete, 0, 3, 3f / Aviso), false);
        yield return Avisar(Aviso);

        Poner(Parte(molinete, 3, 4, 22f), true);
        int hacia = dir;
        float zumba = 0f, estela = 0f;
        bool pego = false;
        for (float t = 0f; t < spinTime && !muerto; t += Time.deltaTime)
        {
            // arranca y frena de a poco; dobla apenas si Obby lo paso de largo
            float v = spinSpeed * redSpeed * Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((spinTime - t) / 0.2f);
            if (!enElAire && !Mover(hacia * v * Time.deltaTime))
            {
                hacia = -hacia;   // rebota en la pared
                if (cam != null) cam.Shake(0.15f, 0.12f);
                EnemigoFX.Polvo(sr.bounds, sr, 4);
            }
            if (t >= zumba) { zumba = t + 0.27f; Sonidos.PlayEn(swordSound, "jefe_espadazo", transform.position, Sonidos.EnPantalla, 0.7f); }
            if (t >= estela) { estela = t + 0.12f; Estela(); }
            if (!pego) pego = GolpearCaja(new Vector2(0f, 1.35f), new Vector2(col.bounds.size.x + 3.2f, 1.7f));
            yield return null;
        }
        if (muerto) yield break;

        // patina y queda mareado: el momento para alejarse
        Mirar(hacia);
        Poner(Parte(molinete, 7, 1, 1f), true);
        for (float t = 0f; t < 0.2f; t += Time.deltaTime) { Mover(hacia * 3f * (1f - t / 0.2f) * Time.deltaTime); yield return null; }
        Poner(Parte(molinete, 8, 2, 5f), true);
        yield return new WaitForSeconds(0.7f);
    }

    IEnumerator Clavada()
    {
        yield return EsperarApoyado();
        Encarar();
        const float Aviso = 0.5f;
        Poner(Parte(clavada, 0, 2, 2f / Aviso), false);
        yield return Avisar(Aviso);

        // un salto corto en el lugar, con la espada de punta
        Sonidos.PlayEn(jumpSound, "jefe_salta", transform.position, Sonidos.EnPantalla);
        velX = 0f;
        velY = Mathf.Sqrt(2f * gravity * 2.6f);
        enElAire = true;
        var sube = Parte(clavada, 2, 1, 1f);
        var baja = Parte(clavada, 3, 1, 1f);
        Poner(sube, true);
        for (float t = 0f; enElAire && t < 2f; t += Time.deltaTime)
        {
            if (velY < 0f && anim != baja) { Poner(baja, true); velY -= 6f; }   // baja mas de golpe
            yield return null;
        }
        if (muerto) yield break;

        // clavada
        Poner(Parte(clavada, 4, 3, 12f), false);
        Sonidos.PlayEn(stompSound, "jefe_pisoton", transform.position, Sonidos.EnPantalla);
        if (cam != null) cam.Shake(0.35f, 0.3f);
        float espada = col.bounds.center.x + dir * 1.5f;
        GolpearCaja(new Vector2(dir * 1.3f, 1.1f), new Vector2(1.8f, 2.2f));
        for (int s = -1; s <= 1; s += 2)
            OndaDePiedras.Lanzar(onda, new Vector2(espada + s * 0.6f, PiesY), s, waveSpeed, waveReach, Mathf.Abs(transform.lossyScale.x), groundLayer, sr.sortingOrder + 1);
        yield return new WaitForSeconds(0.75f);   // le cuesta sacarla
        Poner(Parte(clavada, 7, 1, 1f), true);
        yield return new WaitForSeconds(0.2f);
    }

    IEnumerator TajoParaArriba()
    {
        yield return EsperarApoyado();
        Encarar();
        const float Aviso = 0.42f;
        Poner(Parte(tajo, 0, 2, 2f / Aviso), false);
        yield return Avisar(Aviso);

        Encarar();
        Sonidos.PlayEn(swordSound, "jefe_espadazo", transform.position, Sonidos.EnPantalla);
        Sonidos.PlayEn(dashSound, "jefe_dash", transform.position, Sonidos.EnPantalla, 0.6f);
        EnemigoFX.Polvo(sr.bounds, sr, 5);
        velX = dir * 2.2f;
        velY = Mathf.Sqrt(2f * gravity * risingHeight);
        enElAire = true;
        Poner(Parte(tajo, 2, 3, 14f), false);
        bool pego = false;
        float estela = 0f;
        for (float t = 0f; enElAire && t < 3f; t += Time.deltaTime)
        {
            if (velY > 0f)   // pega solo mientras sube
            {
                if (t >= estela) { estela = t + 0.07f; Estela(); }
                if (!pego) pego = GolpearCaja(new Vector2(dir * 1f, 2f), new Vector2(col.bounds.size.x + 1.4f, 3.8f));
            }
            yield return null;
        }
        if (muerto) yield break;
        Poner(Parte(tajo, 5, 1, 1f), true);
        yield return new WaitForSeconds(0.5f);
    }

    SpriteRenderer espadaSuelta;   // la que tiro (se va con el si le ganas en el medio)

    IEnumerator EspadaTirada()
    {
        yield return EsperarApoyado();
        Encarar();
        const float Aviso = 0.5f;
        Poner(Parte(lanza, 0, 2, 2f / Aviso), false);
        yield return Avisar(Aviso);

        // sale a la altura del cuerpo de Obby: se salta o se pasa con el dash
        Poner(Parte(lanza, 2, 1, 1f), true);
        Sonidos.PlayEn(throwSound, "jefe_tira", transform.position, Sonidos.EnPantalla);
        Sonidos.PlayEn(swordSound, "jefe_espadazo", transform.position, Sonidos.EnPantalla);
        int lado = dir;
        float escala = Mathf.Abs(transform.lossyScale.x);
        Vector2 desde = new Vector2(col.bounds.center.x + lado * 1.6f, PiesY + 0.95f);
        var pared = Physics2D.Raycast(new Vector2(col.bounds.center.x, desde.y), new Vector2(lado, 0f), throwReach, groundLayer);
        bool enPared = pared.collider != null && Mathf.Abs(pared.normal.x) > 0.6f;
        Vector2 hasta = enPared ? new Vector2(pared.point.x - lado * 0.75f, desde.y)
                                : PisoDeLaArena(desde.x + lado * (throwReach - 2f), PiesY) + Vector2.up * 0.75f;

        espadaSuelta = new GameObject("Espada del jefe").AddComponent<SpriteRenderer>();
        espadaSuelta.sprite = espadaVuela[0];
        espadaSuelta.sortingLayerID = sr.sortingLayerID;
        espadaSuelta.sortingOrder = sr.sortingOrder + 1;
        espadaSuelta.flipX = lado < 0;
        espadaSuelta.color = sr.color;
        var tr = espadaSuelta.transform;
        tr.localScale = Vector3.one * escala;
        tr.position = desde;

        float largo = Vector2.Distance(desde, hasta), zumba = 0f;
        bool pego = false;
        for (float d = 0f; d < largo; d += throwSpeed * Time.deltaTime)
        {
            tr.position = Vector2.Lerp(desde, hasta, d / Mathf.Max(0.01f, largo));
            espadaSuelta.sprite = espadaVuela[(int)(d * 1.6f) % espadaVuela.Length];
            if (d >= zumba) { zumba = d + 3.5f; Sonidos.PlayEn(dashSound, "jefe_dash", tr.position, Sonidos.EnPantalla, 0.45f); }
            if (!pego && obbyVidas != null && obbyCol != null
                && new Bounds(new Vector3(tr.position.x, tr.position.y, obbyCol.bounds.center.z), new Vector3(1.5f, 0.9f, 10f)).Intersects(obbyCol.bounds))
            {
                pego = true;
                obbyVidas.Hurt(tr.position);
                HitStop.Congelar(hitStopOnObby);
            }
            yield return null;
        }

        // se clava: en la pared derecha, en el piso de punta
        tr.position = hasta;
        espadaSuelta.sprite = espadaVuela[enPared ? 0 : espadaVuela.Length / 4];
        Sonidos.PlayEn(null, "roca_impacto", hasta, Sonidos.EnPantalla, 0.7f);
        if (cam != null) cam.Shake(0.18f, 0.14f);
        for (int i = 0; i < 4; i++)
            NubePolvo.Lanzar(null, hasta + new Vector2(enPared ? lado * 0.7f : 0f, enPared ? 0f : -0.6f), new Vector2(-lado * Random.Range(0.3f, 1.2f), Random.Range(-0.3f, 0.9f)), 0.2f, 0.6f, 0.45f, 0.6f, 0, sr.sortingOrder);

        // la mira temblando un instante, se agacha y salta a buscarla
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 70f) * 7f * (1f - t / 0.3f));
            yield return null;
        }
        tr.rotation = Quaternion.identity;
        Poner(Parte(lanza, 3, 1, 1f), true);
        yield return Avisar(0.35f);

        Vector2 cae = PisoDeLaArena(hasta.x - lado * (enPared ? 1.5f : 1f), PiesY);
        const float T = 0.62f;
        if (showLandingMarks) MarcaDeCaida.Crear(cae, col.bounds.size.x + stompReach * 2f, T);
        Mirar(lado);
        velX = (cae.x - transform.position.x) / T;
        velY = (cae.y - PiesY + 0.5f * stompGravity * T * T) / T;
        enElAire = true;
        pisoteando = true;
        aplastoEsteSalto = false;
        Poner(Parte(lanza, 4, 1, 1f), true);
        Sonidos.PlayEn(jumpSound, "jefe_salta", transform.position, Sonidos.EnPantalla);
        for (float t = 0f; enElAire && t < 3f; t += Time.deltaTime) yield return null;
        pisoteando = false;

        // la agarra, tironea y sale
        Mirar(lado);
        GuardarEspada();
        Poner(Parte(lanza, 5, 2, 9f), true);
        yield return new WaitForSeconds(0.42f);
        Sonidos.PlayEn(swordSound, "jefe_espadazo", transform.position, Sonidos.EnPantalla, 0.6f);
        Poner(Parte(lanza, 7, 1, 1f), true);
        yield return new WaitForSeconds(0.3f);
    }

    void GuardarEspada()
    {
        if (espadaSuelta != null) Destroy(espadaSuelta.gameObject);
        espadaSuelta = null;
    }

    // Le pega a Obby si toca esta caja: 'medio' desde los pies del jefe.
    bool GolpearCaja(Vector2 medio, Vector2 tamano)
    {
        if (obbyVidas == null || obbyCol == null) return false;
        var caja = new Bounds(new Vector3(col.bounds.center.x + medio.x, PiesY + medio.y, obbyCol.bounds.center.z), new Vector3(tamano.x, tamano.y, 10f));
        if (!caja.Intersects(obbyCol.bounds)) return false;
        obbyVidas.Hurt(transform.position);
        HitStop.Congelar(hitStopOnObby);
        return true;
    }
}
