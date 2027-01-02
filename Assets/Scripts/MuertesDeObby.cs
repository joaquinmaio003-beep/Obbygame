using System.Collections;
using UnityEngine;

/// <summary>Que lo mato: cada una tiene su animacion. Normal = la explosion de siempre.</summary>
public enum Muerte { Normal, Sierra, Chato, Globo, Pincho, Dinamita, Taladro, Cartel, Algas, Clavado, Comido }

/// <summary>
/// LAS MUERTES DE OBBY segun que lo mato. Los dibujos estan en Resources/Dibujos/muerte_*. En todas lo ultimo que se
/// apaga es el farol, y al final se deshace en pixeles como todo lo que se rompe en el juego.
/// - Sierra: queda partido al medio, un ojo mira al otro, y se cae una mitad para cada lado.
/// - Chato: lo aplasto una roca, una caja o el jefe: queda plano en el piso y listo.
/// - Taladro: lo atropella: tambien queda plano, y le pasan las dos ruedas por encima.
/// - Pincho: el que toco (el de verdad) le rompe el pecho y la punta le sale por delante, apunte para donde
///   apunte. Se mira, se agarra, patalea y se afloja.
/// - Clavado: el pincho que cae se le clava en la cabeza (tambien es el de verdad): se lo quiere sacar, el peso lo
///   lleva para los costados y se desploma.
/// - Dinamita: hecho carbon, parpadea dos veces y se desarma en ceniza.
/// - Cartel (techo del tren): queda estampado y se va con el cartel, que pasa mas despacio (ver TechoDelTren.Cartel).
/// - Globo: abajo del agua, lo mate lo que lo mate (menos las algas y las rocas): se infla, sube y hace pop.
/// - Algas: lo exprimen hasta que sale disparado el farol.
/// La usa PlayerRespawn. No va en ningun objeto.
/// </summary>
public static class MuertesDeObby
{
    class Datos
    {
        public string nombre;
        public float[] tiempos;      // segundos de cada cuadro
        public Sprite[] cuadros;
        public int cuadroSonido = -1;
        public string sonido;        // de fabrica, al llegar a ese cuadro
        public bool quieto;          // no se cae: queda donde murio
        public bool alPiso;          // va derecho al piso y ya nada lo mueve (lo que lo aplasto le queda encima)
        public bool espera;          // si estaba en el aire, primero cae mostrando el cuadro 'cayendo'
        public int cayendo;
        public Vector3[] puntas;     // donde va la punta del pincho en cada cuadro, desde Obby (x, y) y cuanto se inclina (z)
    }

    const int OrdenMuerto = 20;      // por delante de la roca o la caja que lo aplasto
    const int Pop = 32;              // el cuadro donde el globo revienta
    const float SubeGlobo = 1.3f;
    const float AlPisoVel = 26f;     // unidades por segundo

    static readonly Datos sierra = new Datos
    {
        nombre = "sierra", cuadroSonido = 12, sonido = "obby_aterriza", espera = true, cayendo = 2,
        tiempos = new[] {
            0.04f, 0.04f, 0.17f, 0.33f, 0.08f, 0.11f, 0.06f, 0.05f, 0.05f, 0.05f, 0.04f, 0.04f, 0.05f, 0.05f, 0.17f, 0.08f,
            0.07f, 0.26f }
    };

    static readonly Datos globo = new Datos
    {
        nombre = "globo", cuadroSonido = 32, sonido = "globo_pop", quieto = true,
        tiempos = new[] {
            0.05f, 0.05f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.11f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.20f }
    };

    static readonly Datos pincho = new Datos
    {
        nombre = "pincho", cuadroSonido = 0, sonido = "pina_impacto", quieto = true,
        tiempos = new[] {
            0.05f, 0.06f, 0.09f, 0.17f, 0.48f, 0.08f, 0.33f, 0.09f, 0.09f, 0.09f, 0.09f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.30f, 0.24f, 0.08f, 0.09f, 0.06f, 0.06f, 0.38f }
    };

    static readonly Datos dinamita = new Datos
    {
        nombre = "dinamita", espera = true, cayendo = 1,
        tiempos = new[] {
            0.05f, 0.07f, 0.26f, 0.07f, 0.17f, 0.07f, 0.17f, 0.06f, 0.06f, 0.06f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f,
            0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.08f, 0.23f }
    };

    static readonly Datos chato = new Datos
    {
        nombre = "chato", cuadroSonido = 0, sonido = "aplastar", alPiso = true,
        tiempos = new[] {
            0.03f, 0.05f, 0.06f, 0.06f, 0.33f, 0.08f, 0.07f, 0.06f, 0.08f, 0.26f }
    };

    static readonly Datos taladro = new Datos
    {
        nombre = "taladro", cuadroSonido = 0, sonido = "aplastar", alPiso = true,
        tiempos = new[] {
            0.03f, 0.05f, 0.06f, 0.13f, 0.05f, 0.06f, 0.06f, 0.33f, 0.08f, 0.07f, 0.06f, 0.08f, 0.26f }
    };

    static readonly Datos clavado = new Datos
    {
        nombre = "clavado", cuadroSonido = 0, sonido = "pina_impacto", alPiso = true,
        tiempos = new[] {
            0.05f, 0.05f, 0.06f, 0.14f, 0.37f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.05f, 0.05f, 0.06f, 0.19f, 0.20f, 0.08f, 0.07f, 0.25f },
        puntas = new Vector3[] {
            new(0.000f, -0.094f, 0f), new(0.000f, -0.125f, 2f), new(0.000f, -0.031f, -1f), new(0.000f, 0.000f, 0f), new(0.000f, 0.000f, 0f),
            new(0.000f, 0.031f, 1.5f), new(0.000f, -0.031f, -1.5f), new(0.000f, 0.031f, 1.5f), new(0.000f, -0.031f, -1.5f), new(0.000f, 0.000f, 0f),
            new(0.031f, -0.004f, -5.9f), new(0.045f, -0.007f, -8.6f), new(0.027f, -0.011f, -5.3f), new(-0.014f, -0.015f, 2.6f), new(-0.052f, -0.019f, 10f),
            new(-0.058f, -0.023f, 11.1f), new(-0.022f, -0.026f, 4.2f), new(-0.017f, -0.078f, 4f), new(-0.017f, -0.125f, 6f), new(-0.014f, -0.156f, 8f),
            new(-0.014f, -0.156f, 7f), new(-0.003f, -0.156f, 10f), new(-0.003f, -0.156f, 10f), new(-0.003f, -0.156f, 10f), new(-0.003f, -0.156f, 10f) }
    };

    static readonly Datos cartel = new Datos
    {
        nombre = "cartel", cuadroSonido = 0, sonido = "pina_impacto",
        tiempos = new[] {
            0.05f, 0.05f, 0.05f, 0.05f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.06f }
    };

    static readonly Datos algas = new Datos
    {
        nombre = "algas", cuadroSonido = 8, sonido = "globo_pop", quieto = true,
        tiempos = new[] {
            0.08f, 0.10f, 0.08f, 0.10f, 0.08f, 0.10f, 0.08f, 0.21f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.06f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.06f, 0.22f }
    };

    static Datos De(Muerte como)
    {
        Datos d = como switch
        {
            Muerte.Sierra => sierra, Muerte.Chato => chato, Muerte.Globo => globo, Muerte.Pincho => pincho,
            Muerte.Dinamita => dinamita, Muerte.Taladro => taladro, Muerte.Cartel => cartel, Muerte.Algas => algas,
            Muerte.Clavado => clavado, _ => null
        };
        if (d == null) return null;
        if (d.cuadros == null || d.cuadros[0] == null)
        {
            d.cuadros = new Sprite[d.tiempos.Length];
            for (int i = 0; i < d.cuadros.Length; i++)
                d.cuadros[i] = Resources.Load<Sprite>("Dibujos/muerte_" + d.nombre + "_" + i.ToString("00"));
        }
        return d.cuadros[0] != null ? d : null;
    }

    /// <summary>Carga los dibujos al empezar el nivel, para que no haya un tironcito justo al morir.</summary>
    public static void Preparar(bool abajoDelAgua)
    {
        if (abajoDelAgua) { De(Muerte.Globo); De(Muerte.Algas); De(Muerte.Chato); return; }
        De(Muerte.Chato);
        De(Muerte.Dinamita);
        // estas solo donde hay con que
        if (SpikeHazard.Hay) De(Muerte.Pincho);
        if (FallingSpike.Hay) De(Muerte.Clavado);
        if (Object.FindFirstObjectByType<EnemigoSierra>(FindObjectsInactive.Include) != null) De(Muerte.Sierra);
        if (Object.FindFirstObjectByType<TechoDelTren>() != null) De(Muerte.Cartel);
        if (Object.FindFirstObjectByType<Taladro>() != null || Object.FindFirstObjectByType<TaladroRuta>() != null) De(Muerte.Taladro);
    }

    /// <summary>Tiene animacion propia (si no, va la explosion de siempre).</summary>
    public static bool Tiene(Muerte como) { return De(como) != null; }

    /// <summary>Muestra la muerte entera y termina cuando ya no queda nada de Obby. 'conQue' = el pincho que lo mato.</summary>
    public static IEnumerator Mostrar(Muerte como, PlayerAnimator anim, Rigidbody2D rb, Transform conQue)
    {
        Datos d = De(como);
        if (d == null || anim == null) yield break;
        var quieto = new[] { d.cuadros[d.cayendo] };
        anim.PlayDeath(quieto, new[] { 99f });
        anim.Dibujo.sortingOrder = OrdenMuerto;

        // primero a su lugar: al piso, o al pincho. Sin fisica, asi lo que lo mato no lo empuja para arriba
        bool enElPincho = como == Muerte.Pincho && conQue != null;
        var deArriba = d.puntas != null && conQue != null ? conQue.GetComponent<FallingSpike>() : null;
        if (deArriba != null) deArriba.Enganchar(true);
        Vector2 apunta = Vector2.up;
        SpriteRenderer punta = null, pecho = null;
        if (d.alPiso || enElPincho)
        {
            Transform obby = anim.transform;
            obby.SetParent(null, true);   // si iba arriba del taladro, que no se lo lleve
            Vector3 va = enElPincho ? Atravesado(conQue, obby.position, out apunta, out punta)
                       : EnElPiso(rb, como == Muerte.Clavado && conQue != null ? conQue.position.x : obby.position.x);
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            while ((obby.position - va).sqrMagnitude > 0.0001f)
            {
                obby.position = Vector3.MoveTowards(obby.position, va, AlPisoVel * Time.deltaTime);
                if (deArriba != null) EnLaCabeza(deArriba.transform, obby, d.puntas[0]);
                yield return null;
            }
        }
        else if (d.espera)
            for (float e = 0f; e < 1.2f && !Apoyado(rb); e += Time.deltaTime) yield return null;
        else if (d.quieto) rb.gravityScale = 0f;

        anim.PlayDeath(d.cuadros, d.tiempos);
        bool esGlobo = como == Muerte.Globo, frenado = d.quieto && rb.simulated;
        if (enElPincho)   // acompana un poco la inclinacion del pincho
        {
            float inclinado = Vector2.SignedAngle(Vector2.up, apunta);
            anim.Giro = Mathf.Abs(inclinado) < 100f ? inclinado * 0.35f : 0f;
            pecho = new GameObject("Pecho roto").AddComponent<SpriteRenderer>();
            pecho.sharedMaterial = anim.Dibujo.sharedMaterial;
            pecho.sortingOrder = OrdenMuerto + 1;
            pecho.transform.position = anim.transform.position + (Vector3)(MedioDelPecho(apunta) - apunta * 4.5f * Pixel);
        }

        float t = 0f, hasta = 0f;
        for (int i = 0; i < d.cuadros.Length; i++)
        {
            if (i == d.cuadroSonido) Sonidos.Play(null, d.sonido);
            if (pecho != null && i < 4) RomperPecho(i, pecho, punta, apunta);
            hasta += d.tiempos[i];
            while (t < hasta)
            {
                if (deArriba != null) EnLaCabeza(deArriba.transform, anim.transform, d.puntas[i]);
                if (frenado) rb.linearVelocity = esGlobo && i > 12 && i < Pop ? Vector2.up * SubeGlobo : Vector2.zero;
                yield return null;
                t += Time.deltaTime;
            }
        }
        EnemigoFX.Pixelar(anim.Dibujo, null);
        if (pecho != null) { EnemigoFX.Pixelar(pecho, null); Object.Destroy(pecho.gameObject); }
        if (punta != null) Object.Destroy(punta.gameObject);   // era una copia de la punta: el pincho sigue ahi
        anim.SetVisible(false);
        if (deArriba != null) deArriba.Enganchar(false);   // sin cabeza donde estar, cae al piso
        yield return new WaitForSeconds(0.35f);
    }

    // ---- donde queda ----

    static readonly RaycastHit2D[] s_golpes = new RaycastHit2D[16];

    const float Pixel = 1f / 32f;        // un pixel de Obby
    const float Asoma = 11f * Pixel;     // cuanto le sale por delante
    static readonly Sprite[] s_pecho = new Sprite[3];   // se raja, se abre, queda

    // Por donde le pasa el pincho, desde el centro de Obby: un poco mas abajo cuando viene de costado o de arriba, asi
    // la punta no le tapa los ojos.
    static Vector2 MedioDelPecho(Vector2 apunta) { return new Vector2(0f, -(0.5f + 2.5f * (1f - apunta.y)) * Pixel); }

    // El lugar de Obby para que el pincho le entre por atras y la punta le salga por el pecho. Si hay varios juntos, el
    // que tiene mas cerca. 'apunta' = para donde mira el pincho. 'punta' = su punta otra vez, por delante de Obby.
    static Vector3 Atravesado(Transform pincho, Vector3 obby, out Vector2 apunta, out SpriteRenderer punta)
    {
        pincho = SpikeHazard.ElMasCerca(obby, pincho);
        apunta = Vector2.up;
        punta = null;
        var dibujo = pincho.GetComponentInChildren<SpriteRenderer>();
        if (dibujo == null || dibujo.sprite == null) return obby;
        Vector2 alta = Extremo(dibujo.sprite, 1f);
        float vuelta = dibujo.flipY ? -1f : 1f;
        apunta = ((Vector2)dibujo.transform.TransformVector(new Vector3(0f, vuelta, 0f))).normalized;
        punta = PuntaAdelante(dibujo, alta);
        Vector2 lugar = (Vector2)dibujo.transform.TransformPoint(new Vector3(alta.x, alta.y * vuelta, 0f)) - MedioDelPecho(apunta) - apunta * (Asoma * 0.5f);
        return new Vector3(lugar.x, lugar.y, obby.z);
    }

    // La punta del mismo pincho, recortada de su dibujo y puesta exactamente en el mismo lugar.
    static SpriteRenderer PuntaAdelante(SpriteRenderer pincho, Vector2 alta)
    {
        Sprite s = pincho.sprite;
        if (s.packed) return null;
        int arriba = Mathf.Clamp(Mathf.RoundToInt(alta.y * s.pixelsPerUnit + s.pivot.y), 1, (int)s.rect.height);
        int filas = Mathf.Clamp(Mathf.RoundToInt(Asoma * s.pixelsPerUnit / Mathf.Abs(pincho.transform.lossyScale.y)), 1, arriba);
        var trozo = new Rect(s.rect.x, s.rect.y + arriba - filas, s.rect.width, filas);
        var eje = new Vector2(s.pivot.x / trozo.width, (s.pivot.y - (arriba - filas)) / filas);
        var r = new GameObject("Punta del pincho").AddComponent<SpriteRenderer>();
        r.transform.SetParent(pincho.transform, false);
        r.sprite = Sprite.Create(s.texture, trozo, eje, s.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false);
        r.sharedMaterial = pincho.sharedMaterial;
        r.color = pincho.color;
        r.flipX = pincho.flipX;
        r.flipY = pincho.flipY;
        r.sortingOrder = OrdenMuerto + 2;
        r.enabled = false;   // aparece cuando se le abre el pecho
        return r;
    }

    // Los primeros cuadros: se raja, se abre (saltan pedacitos y sale la punta) y queda abierto.
    static void RomperPecho(int cuadro, SpriteRenderer pecho, SpriteRenderer punta, Vector2 apunta)
    {
        int k = Mathf.Min(cuadro, 2);
        if (s_pecho[k] == null) s_pecho[k] = Resources.Load<Sprite>("Dibujos/muerte_pecho_0" + k);
        pecho.sprite = s_pecho[k];
        if (cuadro != 1) return;
        if (punta != null) punta.enabled = true;
        for (int i = 0; i < 16; i++)
        {
            Color c = i % 3 == 0 ? new Color(0.72f, 0.69f, 0.67f) : i % 3 == 1 ? new Color(0.25f, 0.23f, 0.23f) : Color.black;
            Vector2 vel = apunta * Random.Range(1f, 4f) + Random.insideUnitCircle * 3f + Vector2.up * 1.5f;
            PixelVolador.Lanzar(CinematicaTren.PixelBlanco, pecho.sharedMaterial, c, pecho.sortingLayerID, OrdenMuerto + 3,
                                pecho.transform.position, Vector3.one * Random.Range(0.05f, 0.1f), vel, Random.Range(0.5f, 0.9f));
        }
    }

    // El punto mas alto (1) o mas bajo (-1) del dibujo.
    static Vector2 Extremo(Sprite s, float lado)
    {
        Vector2 mejor = Vector2.zero;
        float gana = float.MinValue, suma = 0f;
        int cuantos = 0;
        foreach (var v in s.vertices)
        {
            float y = v.y * lado;
            if (y > gana + 0.02f) { gana = y; suma = 0f; cuantos = 0; mejor = v; }
            if (y >= gana - 0.02f) { suma += v.x; cuantos++; }
        }
        if (cuantos > 0) mejor.x = suma / cuantos;
        return mejor;
    }

    // Pone el pincho que cayo con la punta metida en la cabeza de Obby, para donde este mirando.
    static void EnLaCabeza(Transform pincho, Transform obby, Vector3 donde)
    {
        var dibujo = pincho.GetComponent<SpriteRenderer>();
        if (dibujo == null || dibujo.sprite == null) return;
        float mira = Mathf.Sign(obby.lossyScale.x);
        pincho.rotation = Quaternion.Euler(0f, 0f, donde.z * mira);
        Vector3 punta = obby.position + new Vector3(donde.x * mira, donde.y, 0f);
        Vector3 falta = punta - pincho.TransformPoint(Extremo(dibujo.sprite, -1f));
        falta.z = 0f;
        pincho.position += falta;
    }

    // Parado en el piso de verdad, en esa X. Lo que lo aplasta no cuenta como piso.
    static Vector3 EnElPiso(Rigidbody2D rb, float x)
    {
        Vector3 donde = rb.transform.position;
        var cuerpo = rb.GetComponent<Collider2D>();
        if (cuerpo == null) return donde;
        Bounds b = cuerpo.bounds;
        float corrido = x - donde.x, menor = float.MaxValue;
        for (int lado = -1; lado <= 1; lado++)
        {
            Vector2 desde = new Vector2(b.center.x + corrido + lado * (b.extents.x - 0.02f), b.center.y);
            menor = Mathf.Min(menor, HastaElPiso(desde, 14f, cuerpo, true));
        }
        donde.x = x;
        if (menor < float.MaxValue) donde.y -= menor - b.extents.y;
        return donde;
    }

    static bool Apoyado(Rigidbody2D rb)
    {
        var cuerpo = rb.GetComponent<Collider2D>();
        if (cuerpo == null) return true;
        Bounds b = cuerpo.bounds;
        for (int lado = -1; lado <= 1; lado++)
            if (HastaElPiso(new Vector2(b.center.x + lado * (b.extents.x - 0.02f), b.center.y), b.extents.y + 0.08f, cuerpo, false) < float.MaxValue) return true;
        return false;
    }

    static float HastaElPiso(Vector2 desde, float largo, Collider2D cuerpo, bool sinLoQueAplasta)
    {
        var filtro = new ContactFilter2D { useTriggers = false };
        filtro.SetLayerMask(LayerMask.GetMask("Grounded"));
        int n = Physics2D.Raycast(desde, Vector2.down, filtro, s_golpes, largo);
        float menor = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = s_golpes[i];
            if (h.collider == cuerpo || h.distance <= 0.0001f || h.distance >= menor) continue;
            if (sinLoQueAplasta && Aplasta(h.collider)) continue;
            menor = h.distance;
        }
        return menor;
    }

    static bool Aplasta(Collider2D c)
    {
        return PushableBox.Es(c) || c.GetComponentInParent<TaladroRuta>() != null || c.GetComponentInParent<Taladro>() != null
            || c.GetComponentInParent<RocaGrande>() != null || c.GetComponentInParent<FallingSpike>() != null
            || c.GetComponentInParent<JefeCaballero>() != null;
    }
}
