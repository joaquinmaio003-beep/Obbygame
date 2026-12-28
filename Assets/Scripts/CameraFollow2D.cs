using UnityEngine;

/// <summary>
/// Camara que sigue al jugador con suavizado y se queda dentro de los limites
/// del mapa (para no mostrar el vacio de afuera). Va en la Main Camera.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    static CameraFollow2D s_principal;
    /// <summary>La camara del nivel (la de la Main Camera), o null si no hay. Se busca una sola vez por nivel.</summary>
    public static CameraFollow2D Principal
    {
        get
        {
            if (s_principal == null && Camera.main != null) s_principal = Camera.main.GetComponent<CameraFollow2D>();
            return s_principal;
        }
    }

    public Transform target;
    [Tooltip("Cuanto mas alto, mas rapido llega al objetivo.")]
    public float smooth = 8f;
    public Vector2 offset = new Vector2(0f, 1.5f);

    [Header("Fondo (para no mostrar el fondo de Unity)")]
    [Tooltip("SpriteRenderer del fondo/parallax. Si lo asignas, la camara se limita a la ALTURA " +
             "de ese fondo (no se sale por arriba ni por abajo). El parallax ya cubre el horizontal.")]
    public SpriteRenderer background;

    [Header("Limites del mapa (X)")]
    [Tooltip("Si esta activo, la camara no se pasa de estos bordes horizontales.")]
    public bool useBounds = true;
    [Tooltip("Borde izquierdo del nivel (X).")]
    public float minX = -20f;
    [Tooltip("Borde derecho del nivel (X).")]
    public float maxX = 20f;
    [Tooltip("Borde de abajo del nivel (Y). Solo se usa si NO asignaste un fondo arriba.")]
    public float minY = -5f;
    [Tooltip("Borde de arriba del nivel (Y). Solo se usa si NO asignaste un fondo arriba.")]
    public float maxY = 15f;
    [Tooltip("La camara nunca muestra lo que esta fuera de los bloques pintados del nivel (los tilemaps de la capa Grounded): ni a los costados, ni arriba, ni abajo. Calcula los bordes sola. Para los niveles de cueva (en el bosque taparia el cielo). Con esto, Min Y no se usa.")]
    public bool limitarALosTiles = false;

    [Header("Zoom")]
    [Tooltip("Cuanto se acerca en momentos clave (meta, muerte). 0.85 = 15% mas cerca.")]
    public float closeZoom = 0.85f;
    [Tooltip("Cuanto se aleja al caer de muy alto (se ve adonde vas a caer). 1.12 = 12% mas lejos.")]
    public float fallZoom = 1.12f;
    [Tooltip("Segundos cayendo antes de empezar a alejarse. Un salto comun cae unos 0.4 seg: no cuenta.")]
    public float fallZoomDelay = 0.45f;
    [Tooltip("Que tan rapido cambia el zoom.")]
    public float zoomSpeed = 3f;

    [Header("Cinematicas")]
    [Tooltip("Suavizado cuando la camara se va a mirar otra cosa (ej: la sierra que aparece). Mas bajo = paneo mas lento.")]
    public float focusSmooth = 4f;

    [Header("Ambiente")]
    [Tooltip("Hojas cayendo por delante del fondo. La camara las agrega sola; para ajustarlas (cantidad, colores, velocidad) agrega vos el componente Hojas Cayendo a la camara.")]
    public bool fallingLeaves = true;

    Camera cam;
    float shakeTime;
    float shakeIntensity;
    Rigidbody2D targetRb;
    float baseSize;          // el tamano que le pusiste a la camara (zoom normal)
    float zoomActual = 1f;
    float zoomFijo;          // > 0: acercada a proposito (meta, muerte); 0 = libre
    float tiempoCayendo;
    Transform foco;          // si no es null, mira a esto en vez de al jugador (cinematica)

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (target != null) targetRb = target.GetComponent<Rigidbody2D>();

        // hojas que caen: se agregan solas, salvo que ya haya un Hojas Cayendo puesto a mano
        if (fallingLeaves && FindFirstObjectByType<HojasCayendo>() == null)
            gameObject.AddComponent<HojasCayendo>();
    }

    /// <summary>Se acerca un poco (llegar a la meta, morir). Queda asi hasta SoltarZoom.</summary>
    public void Acercar() { zoomFijo = closeZoom; }

    /// <summary>Vuelve al zoom normal.</summary>
    public void SoltarZoom() { zoomFijo = 0f; }

    /// <summary>La camara deja de seguir al jugador y se va a mirar esto (cinematica). Hasta SoltarFoco.
    /// 'deCerca' = lo sigue rapido (algo que vuela, como una roca).</summary>
    public void Enfocar(Transform t, bool deCerca = false) { foco = t; foco2 = null; focoRapido = deCerca; }

    /// <summary>Mira a los dos a la vez: se pone en el medio y se aleja lo que haga falta para que entren.</summary>
    public void EnfocarDos(Transform a, Transform b) { foco = a; foco2 = b; focoRapido = false; }

    /// <summary>La camara vuelve a seguir al jugador.</summary>
    public void SoltarFoco() { foco = null; foco2 = null; focoRapido = false; }

    // ---- sala cerrada (el vagon por dentro) ----
    Bounds sala;
    bool enSala;

    /// <summary>Entra a un lugar cerrado: se acerca a 'tamano' y no muestra mas alla de sus costados.
    /// Queda asi hasta que se cargue el nivel de nuevo.</summary>
    public void EntrarASala(Bounds lugar, float tamano)
    {
        if (cam == null) cam = GetComponent<Camera>();
        sala = lugar;
        enSala = true;
        baseSize = tamano;
        zoomActual = 1f;
        cam.orthographicSize = tamano;
        SnapToTarget();
    }

    /// <summary>En una sala: la camara queda centrada aca (para los paneos de una cinematica).</summary>
    public void MoverSala(Vector3 centro) { sala.center = new Vector3(centro.x, centro.y, 0f); }

    Transform foco2;     // con EnfocarDos: el otro que tiene que entrar en cuadro
    bool focoRapido;
    [Tooltip("Cuanto se puede alejar como mucho para que entren dos cosas en cuadro (cinematicas).")]
    public float maxTwoShotZoom = 1.8f;

    void LateUpdate()
    {
        if (target == null) return;
        if (cam == null) cam = GetComponent<Camera>();
        ActualizarZoom();   // antes de ubicarla: los limites dependen de cuanto se ve

        float suave = foco != null ? (focoRapido ? Mathf.Max(smooth, 12f) : focusSmooth) : smooth;
        Vector3 pos = Vector3.Lerp(transform.position, TargetPosition(), suave * Time.deltaTime);
        pos = ClampToBounds(pos);

        // temblor (unscaledDeltaTime: anda aunque el juego este pausado)
        if (shakeTime > 0f)
        {
            shakeTime -= Time.unscaledDeltaTime;
            pos = Sacudir(pos, Random.insideUnitCircle * shakeIntensity);
        }

        transform.position = pos;
    }

    // Corre la camara por el temblor SIN pasarse de los limites del mapa (en el fondo de un pozo se veia
    // el fondo de Unity). Si para ese lado no hay lugar, tiembla para el otro: se siente igual de fuerte.
    // En una sala cerrada (el vagon) la camara esta clavada y afuera se ve el tren: ahi tiembla libre.
    Vector3 Sacudir(Vector3 pos, Vector2 golpe)
    {
        if (enSala) return pos + (Vector3)(golpe * Mathf.Clamp(baseSize / 12f, 0.25f, 0.5f));   // mas cerca se ve el doble de fuerte: mas suave
        Vector3 p = pos + (Vector3)golpe;
        Vector3 q = ClampToBounds(p);
        if (!Mathf.Approximately(q.x, p.x)) p.x = pos.x - golpe.x;
        if (!Mathf.Approximately(q.y, p.y)) p.y = pos.y - golpe.y;
        return ClampToBounds(p);
    }

    // Zoom suave: acercada si alguien lo pidio (meta, muerte); si no, se aleja un poco
    // cuando Obby lleva un rato cayendo, y vuelve sola.
    void ActualizarZoom()
    {
        if (cam == null || !cam.orthographic) return;
        if (baseSize <= 0f) baseSize = cam.orthographicSize;

        float objetivo = 1f;
        if (foco != null && foco2 != null)
        {
            // los dos en cuadro, con un margen alrededor
            Vector2 d = foco.position - foco2.position;
            float alto = Mathf.Max(Mathf.Abs(d.y) * 0.5f + 3f, (Mathf.Abs(d.x) * 0.5f + 3f) / Mathf.Max(0.1f, cam.aspect));
            objetivo = Mathf.Clamp(alto / baseSize, 1f, maxTwoShotZoom);
        }
        else if (zoomFijo > 0f) objetivo = zoomFijo;
        else if (targetRb != null && !enSala)
        {
            if (targetRb.linearVelocity.y < -2f) tiempoCayendo += Time.deltaTime;
            else tiempoCayendo = 0f;
            float k = Mathf.Clamp01((tiempoCayendo - fallZoomDelay) / 0.4f);
            objetivo = Mathf.Lerp(1f, fallZoom, k);
        }

        // unscaled: sigue andando aunque el juego este congelado (pantalla de carga)
        zoomActual = Mathf.Lerp(zoomActual, objetivo, 1f - Mathf.Exp(-zoomSpeed * Time.unscaledDeltaTime));

        float size = baseSize * zoomActual;
        // alejandose, nunca mas alto que el fondo (arriba o abajo se veria el vacio de Unity)
        if (background != null) size = Mathf.Min(size, Mathf.Max(baseSize, background.bounds.extents.y));
        cam.orthographicSize = size;
    }

    Vector3 TargetPosition()
    {
        Transform t = foco != null ? foco : target;   // en una cinematica mira a otra cosa
        Vector3 p = t.position;
        if (foco != null && foco2 != null) p = (foco.position + foco2.position) * 0.5f;   // en el medio de los dos
        return new Vector3(p.x + offset.x,
                           p.y + offset.y,
                           transform.position.z);
    }

    // aplica los limites del mapa a una posicion
    Vector3 ClampToBounds(Vector3 pos)
    {
        if (cam == null || !cam.orthographic) return pos;

        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        if (enSala)   // mas chica que la pantalla en un eje: queda centrada
        {
            pos.x = ClampAxis(pos.x, sala.min.x + halfW, sala.max.x - halfW, sala.center.x);
            pos.y = ClampAxis(pos.y, sala.min.y + halfH, sala.max.y - halfH, sala.center.y);
            return pos;
        }

        // limite horizontal (solo si Use Bounds)
        if (useBounds)
            pos.x = ClampAxis(pos.x, minX + halfW, maxX - halfW, (minX + maxX) * 0.5f);

        // limite vertical:
        if (background != null)
        {
            // la camara no se sale de la ALTURA del fondo (arriba ni abajo) -> nunca se ve el fondo de Unity
            Bounds bb = background.bounds;
            pos.y = ClampAxis(pos.y, bb.min.y + halfH, bb.max.y - halfH, bb.center.y);
        }
        else if (!limitarALosTiles)
        {
            // sin fondo asignado: bloquea abajo con minY, arriba libre
            float floorY = minY + halfH;
            if (pos.y < floorY) pos.y = floorY;
        }

        // los bloques pintados del nivel: nunca se ve lo que esta afuera
        if (limitarALosTiles && LimitesDeLosTiles(out Bounds t))
        {
            pos.x = ClampAxis(pos.x, t.min.x + halfW, t.max.x - halfW, t.center.x);
            pos.y = ClampAxis(pos.y, t.min.y + halfH, t.max.y - halfH, t.center.y);
        }

        // pozos negros: no muestra lo que hay debajo del fondo de un pozo que esta a la vista. Si
        // Obby esta mas abajo que ese pozo (otro piso de la cueva), ese pozo no cuenta.
        float obbyY = target != null ? target.position.y : pos.y;
        foreach (var pozo in PozoNegro.Todos)
        {
            if (pozo == null) continue;
            Bounds b = pozo.Limites;
            if (b.max.x < pos.x - halfW || b.min.x > pos.x + halfW) continue;   // no esta a la vista
            if (obbyY < b.min.y) continue;
            float piso = b.min.y + halfH;
            if (pos.y < piso) pos.y = piso;
        }

        return pos;
    }

    /// <summary>Encaja la camara de una en el objetivo (sin barrer). Llamalo al respawnear.</summary>
    public void SnapToTarget()
    {
        if (target == null) return;
        if (cam == null) cam = GetComponent<Camera>();
        transform.position = ClampToBounds(TargetPosition());
    }

    /// <summary>Sacude la camara un ratito (muerte/golpe).</summary>
    public void Shake(float duration = 0.25f, float intensity = 0.15f)
    {
        shakeTime = Mathf.Max(shakeTime, duration);
        shakeIntensity = intensity;
    }

    // Hasta donde llegan los bloques pintados (tilemaps de la capa Grounded), en el mundo. Se calcula
    // una vez: los que rompe el taladro no lo achican.
    bool tilesMedidos, hayTiles;
    Bounds tiles;
    bool LimitesDeLosTiles(out Bounds b)
    {
        if (!tilesMedidos)
        {
            tilesMedidos = true;
            int capa = LayerMask.NameToLayer("Grounded");
            foreach (var tm in FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsSortMode.None))
            {
                if (tm.gameObject.layer != capa) continue;
                tm.CompressBounds();
                if (tm.cellBounds.size.x <= 0 || tm.cellBounds.size.y <= 0) continue;
                Bounds lb = tm.localBounds;
                Vector3 a = tm.transform.TransformPoint(lb.min), z = tm.transform.TransformPoint(lb.max);
                var w = new Bounds((a + z) * 0.5f, new Vector3(Mathf.Abs(z.x - a.x), Mathf.Abs(z.y - a.y), 0f));
                if (hayTiles) tiles.Encapsulate(w); else { tiles = w; hayTiles = true; }
            }
        }
        b = tiles;
        return hayTiles;
    }

    // Limita el valor; si el mapa es mas chico que la vista, centra en ese eje.
    float ClampAxis(float v, float lo, float hi, float mid)
    {
        if (lo > hi) return mid;
        return Mathf.Clamp(v, lo, hi);
    }

    // Dibuja el rectangulo de limites en la escena (amarillo) para ubicarlos facil.
    void OnDrawGizmosSelected()
    {
        if (!useBounds) return;
        Gizmos.color = Color.yellow;
        Vector3 bl = new Vector3(minX, minY, 0f);
        Vector3 br = new Vector3(maxX, minY, 0f);
        Vector3 tr = new Vector3(maxX, maxY, 0f);
        Vector3 tl = new Vector3(minX, maxY, 0f);
        Gizmos.DrawLine(bl, br);
        Gizmos.DrawLine(br, tr);
        Gizmos.DrawLine(tr, tl);
        Gizmos.DrawLine(tl, bl);
    }
}
