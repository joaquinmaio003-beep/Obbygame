using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Taladro horizontal: la maquina con el taladro adelante. Espera quieto hasta que se activa y ahi
/// arranca: recorre su ruta para adelante ROMPIENDO en pixeles los bloques que toca la punta (solo
/// adelante, donde esta el taladro). Con "Ida Y Vuelta" vuelve marcha atras por el tunel que hizo,
/// sin romper, y repite; sin eso llega al final y se queda (para una persecucion).
/// La punta lastima a Obby y mata a los enemigos. Obby se puede subir arriba y lo lleva
/// (de costado y de abajo se atraviesa).
/// Al volver al checkpoint los bloques vuelven y el taladro vuelve a su lugar a esperar.
///
/// Setup: arrastra Prefab/TaladroRuta al nivel.
/// - El collider del cuerpo (Polygon, en el objeto) y el de la "Punta" (hijo, Polygon en trigger)
///   se editan con Edit Collider para darles la forma justa. La punta es la que lastima y rompe.
/// - Mira para el lado del primer punto de la ruta (el dibujo se da vuelta solo).
/// - "Fin de la ruta" (hijo): hasta donde va. Se pueden agregar mas puntos a Ruta, en orden.
/// - "Activar aca" (hijo): arranca cuando Obby cruza esa linea de costado. Vacio = arranca solo.
///   O con "Al Aterrizar Obby": arranca cuando Obby toca el piso.
/// - Escondido adentro de la roca (se dibuja detras de los bloques) aparece de la nada.
/// Ojo: los bloques que rompe tienen que tener su propio collider (un Tilemap con Tilemap
/// Collider 2D). Si la roca tiene colliders hechos a mano, el tunel queda con una pared invisible.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public partial class TaladroRuta : MonoBehaviour
{
    [Header("Cuadros")]
    [Tooltip("Andando: las ruedas y el taladro girando (taladro_horizontal_00, 02, 03, 04).")]
    public Sprite[] cuadros;
    public float fps = 10f;
    [Tooltip("Quieto: sube y baja (taladro_horizontal_00 y 01).")]
    public Sprite[] quieto;
    public float fpsQuieto = 4f;
    float animQuieto;

    [Header("Ruta")]
    [Tooltip("Puntos por los que pasa, en orden, desde donde esta puesto.")]
    public Transform[] ruta;
    [Tooltip("Prendido: llega al final, vuelve marcha atras y repite. Apagado: llega al final y se queda ahi (persecucion).")]
    public bool idaYVuelta = true;
    [Tooltip("Velocidad para adelante (rompiendo). Obby corre a 9.")]
    public float velocidad = 3f;
    [Tooltip("Velocidad marcha atras.")]
    public float velocidadVuelta = 2f;
    [Tooltip("Segundos quieto en cada punta de la ruta.")]
    public float espera = 0.6f;
    [Tooltip("Apoya las ruedas en el piso de verdad (donde camina Obby): cada punto de la ruta baja o sube hasta el piso que tenga abajo. Los que estan adentro de la roca toman la altura del punto apoyado mas cercano. Asi no queda hundido ni flotando, ni sube o baja de a poco mientras anda.")]
    public bool alinearAlPiso = true;

    [Header("Activacion")]
    [Tooltip("Opcional: arranca cuando Obby cruza esta linea (de costado). Vacio = arranca solo desde el principio. Al volver al checkpoint se vuelve a armar.")]
    public Transform activarEn;
    [Tooltip("Arranca cuando Obby toca el piso (ej: cae de arriba al empezar el nivel). Si esta prendido, no usa Activar En.")]
    public bool alAterrizarObby = false;
    [Tooltip("Con Al Aterrizar Obby: cuanto tiene que caer Obby desde donde empieza el nivel (unidades). Asi no arranca apenas empezas ni con un salto en el lugar. Al volver al checkpoint arranca apenas toca el piso.")]
    public float caidaMinima = 3f;

    [Header("Taladro")]
    [Tooltip("La punta (hijo con un Polygon Collider 2D en trigger): lastima siempre y rompe lo que toca al ir para adelante.")]
    public PolygonCollider2D punta;

    static readonly List<TaladroRuta> todos = new();
    static readonly Collider2D[] s_buf = new Collider2D[16];
    static readonly WaitForFixedUpdate s_pasoFisica = new WaitForFixedUpdate();

    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    PlayerRespawn obby;
    PlayerController2D obbyPc;
    Vector2[] puntos;          // donde lo pusiste + los de la ruta (fijos: los hijos se mueven con el)
    int mira = 1;              // 1 = derecha, -1 = izquierda
    float activarX;
    float alturaInicial = float.PositiveInfinity;   // donde estaba Obby al empezar: tiene que caer desde ahi
    int ladoInicial;
    bool moviendo, rompiendo;
    int sentidoAnim = 1;
    float animT, animVel = 1f, ultimoGolpe = -1f;
    Vector2[] puntaLocal, puntaMundo;   // la forma de la punta (en el mundo se recalcula cada paso)
    Vector2[] cuerpoLocal, cuerpoMundo; // la forma del cuerpo (el Polygon Collider del objeto)
    System.Func<Bounds, bool> tocaParaRomper;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();

        rb.bodyType = RigidbodyType2D.Kinematic;   // lo mueve el script
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Solo se para ENCIMA: de costado y de abajo se atraviesa (no aplasta a Obby contra la pared)
        var efector = GetComponent<PlatformEffector2D>();
        if (efector == null) efector = gameObject.AddComponent<PlatformEffector2D>();
        efector.useOneWay = true;
        col.usedByEffector = true;
        int capa = LayerMask.NameToLayer("Grounded");   // piso: Obby salta desde arriba
        if (capa >= 0) gameObject.layer = capa;

        // la ruta queda fija en el mundo (los puntos son hijos y se moverian con el)
        var lista = new List<Vector2> { rb.position };
        if (ruta != null) foreach (var t in ruta) if (t != null) lista.Add(t.position);
        puntos = lista.ToArray();
        if (activarEn != null) activarX = activarEn.position.x;

        mira = CalcularMira(puntos);
        if (mira < 0) DarVuelta();
        if (punta != null)
        {
            punta.isTrigger = true;
            puntaLocal = punta.GetPath(0);
            for (int i = 0; i < puntaLocal.Length; i++) puntaLocal[i] += punta.offset;
            puntaMundo = new Vector2[puntaLocal.Length];
        }
        if (col is PolygonCollider2D cuerpo)
        {
            cuerpoLocal = cuerpo.GetPath(0);   // ya espejado si mira a la izquierda
            for (int i = 0; i < cuerpoLocal.Length; i++) cuerpoLocal[i] += cuerpo.offset;
            cuerpoMundo = new Vector2[cuerpoLocal.Length];
        }
        tocaParaRomper = TocaParaRomper;
        if (cuadros != null && cuadros.Length > 0 && cuadros[0] != null) sr.sprite = cuadros[0];
        CrearFoco();
        CrearFarol();
        CrearMotor();
    }

    // Mira para el lado del primer punto que no esta justo arriba o abajo.
    static int CalcularMira(Vector2[] p)
    {
        for (int i = 1; i < p.Length; i++)
            if (Mathf.Abs(p[i].x - p[0].x) > 0.01f) return p[i].x < p[0].x ? -1 : 1;
        return 1;
    }

    // El dibujo mira a la derecha: para la izquierda se espeja el dibujo y los colliders
    // (no con escala negativa: Obby se sube arriba y quedaria dado vuelta).
    void DarVuelta()
    {
        sr.flipX = true;
        Espejar(col);
        if (punta != null)
        {
            var lp = punta.transform.localPosition;
            punta.transform.localPosition = new Vector3(-lp.x, lp.y, lp.z);
            Espejar(punta);
        }
    }

    static void Espejar(Collider2D c)
    {
        c.offset = new Vector2(-c.offset.x, c.offset.y);
        if (c is PolygonCollider2D poly)
            for (int k = 0; k < poly.pathCount; k++)
            {
                var pts = poly.GetPath(k);
                for (int i = 0; i < pts.Length; i++) pts[i].x = -pts[i].x;
                poly.SetPath(k, pts);
            }
    }

    void OnEnable()  { if (!todos.Contains(this)) todos.Add(this); }
    void OnDestroy() { todos.Remove(this); }

    void Start()
    {
        obby = FindFirstObjectByType<PlayerRespawn>();
        obbyPc = FindFirstObjectByType<PlayerController2D>();
        if (alinearAlPiso) ApoyarEnElPiso();   // en Start: los colliders del nivel ya estan todos
        ArmarActivacion();
        if (obbyPc != null) alturaInicial = obbyPc.transform.position.y;
        StartCoroutine(Ciclo());
    }

    // de que lado de la linea de activacion esta Obby: arranca cuando la cruza
    void ArmarActivacion()
    {
        ladoInicial = 0;
        if (activarEn != null && obby != null)
            ladoInicial = obby.transform.position.x < activarX ? -1 : 1;
    }

    bool Activado()
    {
        // tiene que caer al piso: tocar el suelo mas abajo de donde empezo (no apenas arranca el nivel)
        if (alAterrizarObby)
            return obbyPc != null && obbyPc.IsGrounded
                && obbyPc.transform.position.y <= alturaInicial - caidaMinima;
        if (activarEn == null || obby == null || ladoInicial == 0) return true;
        int lado = obby.transform.position.x < activarX ? -1 : 1;
        return lado != ladoInicial;
    }

    IEnumerator Ciclo()
    {
        while (!Activado()) yield return null;
        if (cinematica && !cinematicaVista) yield return Encender();   // TaladroRuta.Cinematica.cs
        motorPrendido = true;
        if (puntos.Length < 2) yield break;   // sin ruta: se queda quieto

        while (true)
        {
            // para adelante, rompiendo lo que toca la punta
            for (int i = 1; i < puntos.Length; i++) yield return Mover(puntos[i], velocidad, true);
            if (!idaYVuelta) yield break;   // persecucion: llego al final y se queda
            yield return new WaitForSeconds(espera);
            // marcha atras por el tunel, sin romper
            for (int i = puntos.Length - 2; i >= 0; i--) yield return Mover(puntos[i], velocidadVuelta, false);
            yield return new WaitForSeconds(espera);
        }
    }

    IEnumerator Mover(Vector2 destino, float vel, bool adelante)
    {
        moviendo = true; rompiendo = adelante; sentidoAnim = adelante ? 1 : -1; animVel = 1f;
        while ((rb.position - destino).sqrMagnitude > 0.0001f)
        {
            rb.MovePosition(Vector2.MoveTowards(rb.position, destino, vel * Time.fixedDeltaTime));
            yield return s_pasoFisica;
        }
        moviendo = false; rompiendo = false;
    }

    // ruedas y taladro girando mientras anda (marcha atras, al reves); quieto sube y baja
    void Update()
    {
        ActualizarMotor();   // TaladroRuta.Motor.cs
        if (!moviendo)
        {
            if (quieto == null || quieto.Length == 0) return;
            animQuieto += Time.deltaTime;
            var q = quieto[(int)(animQuieto * fpsQuieto) % quieto.Length];
            if (q != null) sr.sprite = q;
            return;
        }
        if (cuadros == null || cuadros.Length == 0) return;
        animT += Time.deltaTime * sentidoAnim * animVel;
        int n = cuadros.Length;
        int i = ((int)Mathf.Floor(animT * fps) % n + n) % n;
        if (cuadros[i] != null) sr.sprite = cuadros[i];
    }

    void FixedUpdate()
    {
        if (punta == null) return;
        ActualizarPunta();
        Golpear();
        if (rompiendo) Romper();
    }

    // ---- la forma de la punta y del cuerpo ----

    void ActualizarPunta()
    {
        var t = punta.transform;
        for (int i = 0; i < puntaLocal.Length; i++) puntaMundo[i] = t.TransformPoint(puntaLocal[i]);
        if (cuerpoLocal != null)
            for (int i = 0; i < cuerpoLocal.Length; i++) cuerpoMundo[i] = transform.TransformPoint(cuerpoLocal[i]);
    }

    static Bounds Caja(Vector2[] forma)
    {
        Vector2 min = forma[0], max = forma[0];
        foreach (var p in forma) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        return new Bounds((min + max) * 0.5f, max - min);
    }
    Bounds CajaPunta() => Caja(puntaMundo);

    bool TocaPunta(Bounds b) => Toca(puntaMundo, b);

    // Lo que rompe al ir para adelante: lo que toca la punta o el cuerpo (asi el tunel tiene la
    // forma de toda la maquina y la chimenea no queda metida adentro de la roca), menos el piso
    // donde apoyan las ruedas.
    bool TocaParaRomper(Bounds b)
    {
        if (b.center.y < rb.position.y + 0.3f) return false;   // el piso de abajo no se rompe
        return Toca(puntaMundo, b) || (cuerpoMundo != null && Toca(cuerpoMundo, b));
    }

    // Esa forma (el dibujo de verdad, no su caja) toca esta caja?
    static bool Toca(Vector2[] forma, Bounds b)
    {
        Vector2 a = b.min, z = b.max;
        Vector2 c1 = a, c2 = new Vector2(z.x, a.y), c3 = z, c4 = new Vector2(a.x, z.y);
        if (Dentro(forma, c1) || Dentro(forma, c2) || Dentro(forma, c3) || Dentro(forma, c4) || Dentro(forma, b.center)) return true;
        int n = forma.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p = forma[i], q = forma[(i + 1) % n];
            if (p.x >= a.x && p.x <= z.x && p.y >= a.y && p.y <= z.y) return true;   // una esquina de la forma adentro
            if (Cruza(p, q, c1, c2) || Cruza(p, q, c2, c3) || Cruza(p, q, c3, c4) || Cruza(p, q, c4, c1)) return true;
        }
        return false;
    }

    static bool Dentro(Vector2[] forma, Vector2 p)
    {
        bool adentro = false;
        int n = forma.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector2 a = forma[i], b = forma[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                adentro = !adentro;
        }
        return adentro;
    }

    static bool Cruza(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
    {
        float d1 = Lado(q1, q2, p1), d2 = Lado(q1, q2, p2), d3 = Lado(p1, p2, q1), d4 = Lado(p1, p2, q2);
        return ((d1 > 0f) != (d2 > 0f)) && ((d3 > 0f) != (d4 > 0f));
    }
    static float Lado(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

    // Rompe lo que toca la punta y el cuerpo (no el piso).
    void Romper()
    {
        Bounds caja = CajaPunta();
        if (cuerpoMundo != null) caja.Encapsulate(Caja(cuerpoMundo));
        int rotas = Taladro.RomperArea(caja.min, caja.max, tocaParaRomper);
        if (rotas > 0 && Time.time - ultimoGolpe > 0.2f)
        {
            ultimoGolpe = Time.time;
            Taladro.EfectoRomper(CajaPunta().center, rb, volumenRomper);
        }
    }

    // La punta: Obby pierde una vida (una vez; despues queda invulnerable un rato) y los enemigos mueren.
    void Golpear()
    {
        Bounds caja = CajaPunta();
        var filtro = new ContactFilter2D();
        filtro.NoFilter();   // incluye triggers: los enemigos tienen el collider en trigger
        int n = Physics2D.OverlapBox(caja.center, caja.size, 0f, filtro, s_buf);
        bool obbyGolpeado = false;
        for (int i = 0; i < n; i++)
        {
            var c = s_buf[i];
            if (c == null || c.attachedRigidbody == null || c.attachedRigidbody == rb) continue;
            if (!TocaPunta(c.bounds)) continue;   // en la caja pero no en el triangulo: no pega
            if (!obbyGolpeado)
            {
                var resp = c.GetComponentInParent<PlayerRespawn>();
                if (resp != null) { resp.Hurt(caja.center); obbyGolpeado = true; continue; }
            }
            var enemigo = c.GetComponentInParent<IStunnable>();
            if (enemigo != null) enemigo.Defeat();
        }
    }

    // --- llevar a Obby parado encima (como la plataforma movil) ---
    void OnCollisionEnter2D(Collision2D c)
    {
        if (c.transform.GetComponent<PlayerController2D>() == null) return;
        for (int i = 0; i < c.contactCount; i++)
            if (c.GetContact(i).normal.y < -0.5f) { c.transform.SetParent(transform, true); return; }
    }

    void OnCollisionExit2D(Collision2D c)
    {
        if (c.transform.parent == transform && c.transform.GetComponent<PlayerController2D>() != null)
            c.transform.SetParent(null, true);
    }

    /// <summary>Todos vuelven a su lugar a esperar a Obby (al volver al checkpoint).</summary>
    public static void ResetAll()
    {
        foreach (var t in todos)
            if (t != null && t.isActiveAndEnabled) t.Reiniciar();
    }

    void Reiniciar()
    {
        StopAllCoroutines();
        TerminarCinematica();   // si se cayo en plena cinematica: le devuelve el control y la camara
        // si Obby estaba arriba, que no viaje con el taladro
        foreach (var p in GetComponentsInChildren<PlayerController2D>()) p.transform.SetParent(null, true);
        moviendo = false; rompiendo = false; animT = 0f; animVel = 1f;
        motorPrendido = false; encendiendo = false;   // vuelve a esperar apagado
        rb.position = puntos[0];
        transform.position = new Vector3(puntos[0].x, puntos[0].y, transform.position.z);
        if (cuadros != null && cuadros.Length > 0 && cuadros[0] != null) sr.sprite = cuadros[0];
        // se arma desde donde reaparecio Obby: si ya habia pasado la linea, espera a que la vuelva a cruzar
        ArmarActivacion();
        alturaInicial = float.PositiveInfinity;   // ya cayo una vez: ahora arranca apenas toca el piso
        StartCoroutine(Ciclo());
    }

    // Cada punto de la ruta se apoya en el piso que tiene abajo (el collider donde camina Obby:
    // el dibujo de los bloques no siempre llega al borde). Los que estan adentro de la roca no
    // encuentran piso: toman la altura del punto apoyado mas cercano si estan casi a la misma.
    static readonly RaycastHit2D[] s_piso = new RaycastHit2D[16];
    void ApoyarEnElPiso()
    {
        var filtro = new ContactFilter2D { useTriggers = false };
        var apoyado = new bool[puntos.Length];
        for (int i = 0; i < puntos.Length; i++)
        {
            int n = Physics2D.Raycast(puntos[i] + Vector2.up * 1.5f, Vector2.down, filtro, s_piso, 3f);
            for (int k = 0; k < n; k++)
            {
                var h = s_piso[k];
                if (h.collider == null || h.distance <= 0f) continue;          // arranco adentro de algo
                if (h.collider.attachedRigidbody == rb) continue;               // el mismo taladro
                var otro = h.collider.attachedRigidbody;
                if (otro != null && otro.bodyType != RigidbodyType2D.Static) continue;   // Obby, enemigos, rocas
                if (h.normal.y < 0.7f) continue;                                // pared, no piso
                puntos[i].y = h.point.y; apoyado[i] = true; break;
            }
        }
        for (int i = 0; i < puntos.Length; i++)
        {
            if (apoyado[i]) continue;
            int mejor = -1;
            for (int j = 0; j < puntos.Length; j++)
                if (apoyado[j] && Mathf.Abs(puntos[j].y - puntos[i].y) < 0.5f &&
                    (mejor < 0 || Mathf.Abs(puntos[j].x - puntos[i].x) < Mathf.Abs(puntos[mejor].x - puntos[i].x)))
                    mejor = j;
            if (mejor >= 0) puntos[i].y = puntos[mejor].y;
        }
        rb.position = puntos[0];
        transform.position = new Vector3(puntos[0].x, puntos[0].y, transform.position.z);
    }

    // Ruta y linea de activacion, para ubicarlo facil en la escena (los colliders los dibuja Unity).
    void OnDrawGizmosSelected()
    {
        Vector2[] p = puntos;
        if (!Application.isPlaying || p == null)
        {
            var lista = new List<Vector2> { transform.position };
            if (ruta != null) foreach (var t in ruta) if (t != null) lista.Add(t.position);
            p = lista.ToArray();
        }
        Gizmos.color = Color.yellow;
        for (int i = 0; i + 1 < p.Length; i++) Gizmos.DrawLine(p[i], p[i + 1]);
        foreach (var q in p) Gizmos.DrawWireSphere(q, 0.2f);

        if (activarEn != null && !alAterrizarObby)
        {
            Vector3 a = activarEn.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(a + Vector3.down * 6f, a + Vector3.up * 6f);
        }
    }
}
