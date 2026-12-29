using System.Collections;
using UnityEngine;

/// <summary>
/// Taladro que apunta para abajo. Obby se puede parar arriba, en la tapa (es una plataforma).
/// Cada tanto (5 segundos) prende fuego por arriba y BAJA: si Obby esta parado encima mientras
/// hay fuego, se quema y pierde una vida. La PUNTA (la parte de abajo) lastima siempre al que la toque.
/// El fuego y la punta MATAN a los enemigos que agarren.
/// Abajo se apaga, vuelve solo a su lugar y empieza de nuevo.
///
/// Setup:
/// - GameObject con SpriteRenderer (taladro_00) + un Collider2D (Box o Polygon, uno solo) + este script
///   (el Rigidbody2D se agrega solo).
/// - El collider ajustado a la forma del taladro.
/// - Idle Frame = taladro_00 (sin fuego). Fire Frames = taladro_baja_00 a 07 (los demas, en Cuadros).
/// Solo se puede parar ENCIMA: de costado y de abajo se atraviesa (asi al bajar no aplasta a Obby).
///
/// HORIZONTAL: girale la Rotation Z del Transform y avanza para donde apunta la punta.
/// Z = 90 -> va a la DERECHA, Z = -90 -> va a la IZQUIERDA (0 = baja, 180 = sube). El fuego sale
/// por atras, la punta lastima adelante y Obby se puede parar arriba igual.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public partial class Taladro : MonoBehaviour
{
    [Header("Cuadros")]
    [Tooltip("Quieto, sin fuego (taladro_00).")]
    public Sprite idleFrame;
    [Tooltip("Con fuego arriba, en orden (taladro_01 a 04).")]
    public Sprite[] fireFrames;
    [Tooltip("Cuadros por segundo del fuego.")]
    public float fireFps = 10f;
    [Tooltip("Arriba, esperando (en loop): la mecha gira despacito. Vacio = el cuadro quieto.")]
    public Sprite[] quieto;
    public float quietoFps = 5f;
    [Tooltip("Por bajar (en loop): tiembla, larga humo y titila el cartel. Vacio = no avisa.")]
    public Sprite[] aviso;
    public float avisoFps = 14f;
    [Tooltip("Apagado abajo y volviendo a su lugar (en loop): la mecha gira al reves. Vacio = el cuadro quieto.")]
    public Sprite[] vuelve;
    public float vuelveFps = 9f;

    [Header("Ciclo")]
    [Tooltip("Segundos quieto arriba antes de bajar (ahi Obby se puede parar tranquilo).")]
    public float waitTime = 5f;
    [Tooltip("De esos segundos, cuantos avisa antes de bajar (solo se ve: todavia no quema).")]
    public float avisa = 0.9f;
    [Tooltip("Cuanto avanza (unidades): para abajo, o de costado si esta girado.")]
    public float dropDistance = 3f;
    [Tooltip("Velocidad al bajar.")]
    public float dropSpeed = 4f;
    [Tooltip("Segundos que se queda abajo antes de volver.")]
    public float bottomWait = 0.5f;
    [Tooltip("Velocidad al volver a su lugar.")]
    public float returnSpeed = 2f;

    [Header("Activacion")]
    [Tooltip("Opcional: un objeto vacio en la escena. El taladro no arranca hasta que Obby pasa ese punto (de costado); ahi baja de una. Vacio = arranca solo desde el principio. Al volver al checkpoint se vuelve a armar.")]
    public Transform activarEn;

    [Header("Fuego")]
    [Tooltip("Hasta que altura sobre la tapa quema (el alto del fuego). Se escala con el objeto.")]
    public float burnHeight = 0.5625f;
    [Tooltip("Sonido al prender el fuego (opcional).")]
    public AudioClip fireSound;
    [Tooltip("Hasta que distancia de la camara se escucha el fuego. De la mitad para afuera se va apagando; mas lejos no suena. 0 = suena en todo el nivel.")]
    public float soundDistance = 14f;

    [Header("Punta")]
    [Tooltip("Centro de la zona de la punta que lastima (relativo al taladro; se escala con el objeto).")]
    public Vector2 tipOffset = new Vector2(-0.0625f, -0.47f);
    [Tooltip("Tamano de la zona de la punta que lastima.")]
    public Vector2 tipSize = new Vector2(0.7f, 0.75f);

    [Header("Luz del fuego")]
    [Tooltip("El fuego ilumina alrededor (luz naranja que parpadea) mientras esta prendido.")]
    public bool fireLight = true;
    public Color fireLightColor = new Color(1f, 0.55f, 0.15f, 1f);
    public float fireLightIntensity = 1.3f;
    [Tooltip("Radio de la luz, en unidades.")]
    public float fireLightRadius = 3f;

    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    Vector2 inicio;
    bool fuego;          // hay fuego arriba: quema
    float animT;
    int cuadro = -1;
    static readonly Collider2D[] s_buf = new Collider2D[16];
    static readonly WaitForFixedUpdate s_pasoFisica = new WaitForFixedUpdate();

    // luz del fuego: se prende y apaga suave con el fuego
    UnityEngine.Rendering.Universal.Light2D luz;
    float prendido;       // 0 apagado .. 1 fuego entero
    float semilla;        // para que cada taladro parpadee distinto

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();

        rb.bodyType = RigidbodyType2D.Kinematic;   // lo mueve el script
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Solo se para ENCIMA: de costado y de abajo se atraviesa. Si fuera solido por todos
        // lados, al bajar podria aplastar a Obby contra el piso y trabarlo.
        var efector = GetComponent<PlatformEffector2D>();
        if (efector == null) efector = gameObject.AddComponent<PlatformEffector2D>();
        efector.useOneWay = true;
        efector.rotationalOffset = -transform.eulerAngles.z;   // girado (horizontal): se para igual por ARRIBA
        col.usedByEffector = true;

        // tiene que contar como piso para que Obby pueda saltar desde arriba
        int capa = LayerMask.NameToLayer("Grounded");
        if (capa >= 0) gameObject.layer = capa;

        inicio = rb.position;
        if (idleFrame == null) idleFrame = sr.sprite;

        semilla = Random.value * 100f;
        CrearLuz();
    }

    // La luz del fuego, como hija: baja y sube con el taladro.
    void CrearLuz()
    {
        ZonaFuego(col.bounds, out Vector2 centro, out _);
        Vector3 centroFuego = new Vector3(centro.x, centro.y, transform.position.z);

        if (fireLight)
        {
            luz = Luces.Punto(transform, centroFuego, fireLightColor, 0f, fireLightRadius, "Luz del fuego");
            luz.enabled = false;
        }
    }

    // Para donde avanza: la punta (abajo del dibujo). Girado, va de costado.
    Vector2 Adelante => -(Vector2)transform.up;

    // El fuego: pegado a la parte de ATRAS (la tapa), del ancho del taladro.
    void ZonaFuego(Bounds b, out Vector2 centro, out Vector2 tam)
    {
        float alto = burnHeight * Mathf.Abs(transform.lossyScale.y);
        Vector2 atras = transform.up;
        if (Mathf.Abs(atras.y) >= Mathf.Abs(atras.x))   // derecho (o dado vuelta): fuego arriba o abajo
        {
            centro = new Vector2(b.center.x, atras.y > 0f ? b.max.y + alto * 0.5f : b.min.y - alto * 0.5f);
            tam = new Vector2(b.size.x, alto);
        }
        else                                            // acostado: fuego a un costado
        {
            centro = new Vector2(atras.x > 0f ? b.max.x + alto * 0.5f : b.min.x - alto * 0.5f, b.center.y);
            tam = new Vector2(alto, b.size.y);
        }
    }

    // La punta, girada con el taladro.
    void ZonaPunta(out Vector2 centro, out Vector2 tam)
    {
        Vector3 e = transform.lossyScale;
        centro = transform.TransformPoint(tipOffset);
        Vector3 t = transform.rotation * new Vector3(tipSize.x * Mathf.Abs(e.x), tipSize.y * Mathf.Abs(e.y), 0f);
        tam = new Vector2(Mathf.Abs(t.x), Mathf.Abs(t.y));
    }

    // Prende y apaga suave la luz con el fuego. Parpadea como llama.
    void ActualizarLuz()
    {
        prendido = Mathf.MoveTowards(prendido, fuego ? 1f : 0f, Time.deltaTime / 0.15f);
        bool algo = prendido > 0.001f;

        if (luz != null)
        {
            luz.enabled = algo;
            float llama = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 9f, semilla);
            luz.intensity = fireLightIntensity * prendido * llama;
        }
    }

    void Start()
    {
        obby = FindFirstObjectByType<PlayerRespawn>();
        // de que lado del punto de activacion arranca Obby: se activa cuando lo cruza
        if (activarEn != null && obby != null)
            ladoInicial = obby.transform.position.x < activarEn.position.x ? -1 : 1;
        StartCoroutine(Ciclo());
    }

    PlayerRespawn obby;
    int ladoInicial;

    // Obby ya paso el punto de activacion (o no hay punto)
    bool Activado()
    {
        if (activarEn == null || obby == null || ladoInicial == 0) return true;
        int lado = obby.transform.position.x < activarEn.position.x ? -1 : 1;
        return lado != ladoInicial;
    }

    IEnumerator Ciclo()
    {
        // con punto de activacion: espera escondido a que Obby llegue y baja de una
        bool primera = activarEn != null;
        if (primera) { PonerFuego(false); while (!Activado()) yield return null; }

        while (true)
        {
            // 1) quieto arriba: Obby se puede parar tranquilo
            PonerFuego(false);
            if (!primera)
            {
                float previo = Tiene(aviso) ? Mathf.Clamp(avisa, 0f, waitTime) : 0f;
                yield return new WaitForSeconds(waitTime - previo);
                if (previo > 0f)
                {
                    Animar(aviso, avisoFps);
                    yield return new WaitForSeconds(previo);
                }
            }
            primera = false;

            // Obby muerto: no baja sobre el cuerpo (espera arriba hasta que reaparece)
            while (obby != null && obby.EstaMuerto) yield return null;

            // 2) prende el fuego y BAJA (si Obby esta encima, se quema)
            PonerFuego(true);
            if (fireSound != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(fireSound, Sonidos.Volumen(transform.position, soundDistance));   // solo cerca: lejos no suena (escondido en el techo si: avisa)
            bajando = true;
            yield return Mover(inicio + Adelante * dropDistance, dropSpeed);
            bajando = false;

            // 3) abajo se apaga un toque
            PonerFuego(false);
            Animar(vuelve, vuelveFps);
            yield return new WaitForSeconds(bottomWait);

            // 4) vuelve a su lugar
            yield return Mover(inicio, returnSpeed);
        }
    }

    IEnumerator Mover(Vector2 destino, float velocidad)
    {
        while ((rb.position - destino).sqrMagnitude > 0.0001f)
        {
            rb.MovePosition(Vector2.MoveTowards(rb.position, destino, velocidad * Time.fixedDeltaTime));
            yield return s_pasoFisica;   // reutilizado: antes creaba uno nuevo en cada paso mientras se movia
        }
    }

    void PonerFuego(bool prendido)
    {
        fuego = prendido;
        if (prendido) Animar(fireFrames, fireFps); else Animar(quieto, quietoFps);
    }

    static bool Tiene(Sprite[] s) => s != null && s.Length > 0;

    // Pone estos cuadros en loop (vacio = se queda en el cuadro quieto).
    void Animar(Sprite[] lista, float fps)
    {
        cuadros = lista;
        cuadrosFps = fps;
        animT = 0f;
        cuadro = -1;
        if (!Tiene(lista) && idleFrame != null) sr.sprite = idleFrame;
    }
    Sprite[] cuadros;
    float cuadrosFps;

    // la animacion de ahora, en loop
    void Update()
    {
        ActualizarLuz();
        if (!Tiene(cuadros)) return;
        animT += Time.deltaTime;
        int n = (int)(animT * cuadrosFps) % cuadros.Length;
        if (n != cuadro)
        {
            cuadro = n;
            if (cuadros[n] != null) sr.sprite = cuadros[n];
        }
    }

    void FixedUpdate()
    {
        if (fuego) Quemar();
        PuntaPega();   // la parte de abajo lastima siempre: bajando, quieta abajo, volviendo o arriba
        Romper();      // si tiene "Romper Estructuras": rompe lo que atraviesa al bajar
        PolvoAlBajar(); // al bajar cae polvo del techo cerca
    }

    // Zona del fuego, arriba de la tapa (mientras hay fuego).
    void Quemar()
    {
        ZonaFuego(col.bounds, out Vector2 centro, out Vector2 tam);
        Golpear(centro, tam);
    }

    // Zona de la punta, la parte de adelante (lastima siempre).
    void PuntaPega()
    {
        ZonaPunta(out Vector2 centro, out Vector2 tam);
        Golpear(centro, tam);
    }

    void Golpear(Vector2 centro, Vector2 tam) { GolpearEn(centro, tam, rb); }

    /// <summary>
    /// Todo lo que este en esa zona: Obby pierde una vida (una sola vez; despues queda invulnerable
    /// un rato, lo maneja PlayerRespawn) y los enemigos mueren. propio = el cuerpo del que pega
    /// (no se golpea a si mismo). toca (opcional): solo lo que esa forma toca de verdad.
    /// Lo usan los dos taladros.
    /// </summary>
    internal static void GolpearEn(Vector2 centro, Vector2 tam, Rigidbody2D propio, System.Func<Bounds, bool> toca = null)
    {
        var filtro = new ContactFilter2D();
        filtro.NoFilter();   // incluye triggers: los enemigos tienen el collider en trigger
        int n = Physics2D.OverlapBox(centro, tam, 0f, filtro, s_buf);
        bool obbyGolpeado = false;
        for (int i = 0; i < n; i++)
        {
            var c = s_buf[i];
            // Obby y los enemigos siempre tienen Rigidbody2D: el piso, las paredes y el propio taladro
            // se saltean sin buscarles nada (la punta pasa todo el ciclo tocando alguno)
            if (c == null || c.attachedRigidbody == null || c.attachedRigidbody == propio) continue;
            if (toca != null && !toca(c.bounds)) continue;
            if (!obbyGolpeado)
            {
                var resp = c.GetComponentInParent<PlayerRespawn>();
                if (resp != null) { resp.Hurt(centro); obbyGolpeado = true; continue; }
            }
            var enemigo = c.GetComponentInParent<IStunnable>();
            if (enemigo != null) enemigo.Defeat();
        }
    }

    // Recorrido (hasta donde baja) y zona del fuego, para ubicarlo facil en la escena.
    void OnDrawGizmosSelected()
    {
        Vector3 desde = Application.isPlaying ? (Vector3)inicio : transform.position;
        Vector3 hasta = desde + (Vector3)(Adelante * dropDistance);
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(desde, hasta);
        Gizmos.DrawWireSphere(hasta, 0.15f);

        // punto de activacion: linea vertical donde Obby lo despierta
        if (activarEn != null)
        {
            Vector3 p = activarEn.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(p + Vector3.down * 6f, p + Vector3.up * 6f);
            Gizmos.DrawLine(p, desde);
        }

        var c = GetComponent<Collider2D>();
        if (c == null) return;
        ZonaFuego(c.bounds, out Vector2 fc, out Vector2 ft);
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.8f);
        Gizmos.DrawWireCube(fc, ft);

        // zona de la punta que lastima
        ZonaPunta(out Vector2 pc, out Vector2 pt);
        Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.8f);
        Gizmos.DrawWireCube(pc, pt);
    }
}
