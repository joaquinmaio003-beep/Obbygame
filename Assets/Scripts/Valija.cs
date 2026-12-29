using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// VALIJA del tren: un lugar donde Obby agarra una valija y la tira. Al lado aparece la tecla E; con E la
/// levanta arriba de la cabeza y con el boton de ataque la revolea (igual que la roca grande del jefe).
/// Si le pega a un enemigo lo deja aturdido, como la piedra. Se rompe en pixeles al pegar o al caer, y al rato aparece otra
/// en el mismo lugar.
///
/// Uso: arrastra el prefab Prefab/Valija a donde quieras. Cae sola hasta el piso que tenga abajo.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Valija : MonoBehaviour, ICargable
{
    [Tooltip("Los dibujos de las valijas. Cada vez que aparece una, sale otra al azar.")]
    public Sprite[] dibujos;

    [Header("Tiro")]
    [Tooltip("Velocidad para adelante al tirarla.")]
    public float velocidad = 15f;
    [Tooltip("Cuanto sale para arriba.")]
    public float haciaArriba = 3f;
    public float gravedad = 18f;
    [Tooltip("Tildado: elimina al enemigo. Destildado: lo deja aturdido, como la piedra.")]
    public bool mata = false;

    [Header("Volver a aparecer")]
    [Tooltip("Segundos hasta que aparece otra en su lugar. 0 = no vuelve.")]
    public float reaparece = 5f;
    [Tooltip("Que tan cerca tiene que estar Obby para agarrarla.")]
    public float alcance = 0.35f;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip agarrarSound;
    public AudioClip tirarSound;
    public AudioClip romperSound;

    enum Estado { EnSuLugar, Cargada, Envion, Volando, Rota }   // Envion: ya la esta tirando, todavia en las manos

    static readonly List<Valija> todas = new();
    static readonly Collider2D[] s_toca = new Collider2D[16];

    Estado estado;
    SpriteRenderer sr, tecla;
    Vector3 lugar;          // donde aparece
    float apoyada;          // altura en la que quedo apoyada
    static float s_saltoHasta;
    Vector2 vel;
    float vuelveEn;
    int ultimo = -1, orden;
    RockThrower obby;
    PlayerAnimator animObby;
    float sale;             // cuando deja las manos
    Collider2D cuerpoObby;
    PlayerController2D control;
    LayerMask piso;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        orden = sr.sortingOrder;
        lugar = transform.position;
        piso = LayerMask.GetMask("Grounded");
    }

    void OnEnable() { todas.Add(this); }
    void OnDisable()
    {
        todas.Remove(this);
        if (obby != null) obby.SoltarRocaGrande(this);
        if (tecla != null) Destroy(tecla.gameObject);
    }

    void Start()
    {
        obby = FindFirstObjectByType<RockThrower>();
        if (obby != null)
        {
            cuerpoObby = obby.GetComponent<Collider2D>();
            control = obby.GetComponent<PlayerController2D>();
            animObby = obby.GetComponent<PlayerAnimator>();
        }
        Aparecer();
    }

    /// <summary>El traqueteo del tren: las que estan en el piso saltan un pixel por un instante.</summary>
    public static void Saltito(float segundos) { s_saltoHasta = Time.time + segundos; }

    /// <summary>Todas vuelven a su lugar (al volver a un checkpoint).</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < todas.Count; i++)
        {
            var v = todas[i];
            if (v == null) continue;
            if (v.estado == Estado.Cargada && v.obby != null) v.obby.SoltarRocaGrande(v);
            v.Aparecer();
        }
    }

    void Aparecer()
    {
        if (dibujos != null && dibujos.Length > 0)
        {
            int i = Random.Range(0, dibujos.Length);
            if (i == ultimo) i = (i + 1) % dibujos.Length;
            ultimo = i;
            sr.sprite = dibujos[i];
        }
        estado = Estado.EnSuLugar;
        sr.enabled = true;
        sr.sortingOrder = orden;
        transform.rotation = Quaternion.identity;
        // apoyada en el piso de abajo
        Vector3 p = lugar;
        var h = Physics2D.Raycast(lugar, Vector2.down, 6f, piso);
        if (h.collider != null && h.distance > 0f) p.y = h.point.y + Medio.y;
        transform.position = p;
        apoyada = p.y;
    }

    Vector2 Medio => sr.sprite != null ? (Vector2)sr.sprite.bounds.extents * Mathf.Abs(transform.lossyScale.y) : Vector2.one * 0.3f;

    // ---- agarrarla ----

    bool Cerca(out float distancia)
    {
        distancia = float.MaxValue;
        if (estado != Estado.EnSuLugar || cuerpoObby == null) return false;
        Bounds b = cuerpoObby.bounds;
        distancia = Mathf.Abs(b.center.x - transform.position.x);
        return distancia <= b.extents.x + Medio.x + alcance
            && Mathf.Abs(b.min.y - (transform.position.y - Medio.y)) < 0.6f;
    }

    // si hay varias al lado, solo la mas cercana
    bool EsLaElegida()
    {
        if (obby == null || obby.LlevaRocaGrande || !Cerca(out float mia)) return false;
        foreach (var o in todas)
            if (o != this && o.Cerca(out float suya) && (suya < mia || (suya == mia && o.GetInstanceID() < GetInstanceID()))) return false;
        return true;
    }

    void Update()
    {
        if (estado == Estado.Rota)
        {
            if (reaparece > 0f && Time.time >= vuelveEn)
            {
                Aparecer();
                EnemigoFX.Polvo(sr.bounds, sr, 2);
            }
            return;
        }

        bool aca = !PuertaDelVagon.ObbyAlLado && EsLaElegida() && control != null && control.enabled && !control.ControlBloqueado;
        MostrarTecla(aca);
        if (!aca || !RocaGrande.ApretoE() || !obby.AgarrarRocaGrande(this)) return;

        estado = Estado.Cargada;
        float lado = transform.position.x - obby.transform.position.x;
        if (Mathf.Abs(lado) > 0.05f) control.MirarHacia(lado > 0f ? 1 : -1);   // se da vuelta para agarrarla
        MostrarTecla(false);
        var dibujo = obby.DibujoDeObby;
        if (dibujo != null) sr.sortingOrder = dibujo.sortingOrder - 1;   // las manos por delante
        Sonidos.Play(agarrarSound, "roca_grande_agarra", 0.7f);
    }

    void LateUpdate()
    {
        if (tecla != null && tecla.enabled)
        {
            float arriba = sr.bounds.max.y + 0.4f + Mathf.Sin(Time.time * 6f) * 0.06f;
            tecla.transform.position = new Vector3(transform.position.x, arriba, transform.position.z);
            var t = RocaGrande.Teclas;
            if (t.Length > 1) tecla.sprite = t[(int)(Time.time * 10f) % t.Length];
        }
        if (estado == Estado.EnSuLugar)
        {
            Vector3 q = transform.position;
            q.y = apoyada + (Time.time < s_saltoHasta ? 1f / 16f : 0f);
            transform.position = q;
        }
        if ((estado != Estado.Cargada && estado != Estado.Envion) || obby == null) return;
        // va pegada a las manos de Obby, cuadro por cuadro; si no esta en esos dibujos, arriba de la cabeza
        Vector3 o = obby.transform.position;
        var manos = new Vector3(o.x, o.y + 0.34f + Medio.y, transform.position.z);
        if (animObby != null && animObby.LugarDeCarga(Medio.y, out Vector3 ahi, out _)) { ahi.z = manos.z; manos = ahi; }
        if (estado == Estado.Envion && Time.time >= sale) { Soltar(manos); return; }
        float falta = Vector3.Distance(transform.position, manos);
        transform.position = falta < 0.3f || estado == Estado.Envion ? manos : Vector3.Lerp(transform.position, manos, 1f - Mathf.Exp(-30f * Time.deltaTime));
    }

    // ---- tirarla ----

    /// <summary>La tira para donde mira Obby (lo llama RockThrower con el boton de ataque).</summary>
    public void TirarDeObby(int direccion)
    {
        if (estado != Estado.Cargada) return;
        estado = Estado.Envion;   // sale recien cuando Obby estira los brazos
        sale = Time.time + (animObby != null ? animObby.DemoraAlTirar : 0f);
        vel = new Vector2(direccion * velocidad, haciaArriba);
    }

    void Soltar(Vector3 desde)
    {
        transform.position = desde;
        estado = Estado.Volando;
        sr.sortingOrder = orden;
        Sonidos.Play(tirarSound, "roca_grande_tira", 0.7f);
    }

    void FixedUpdate()
    {
        if (estado != Estado.Volando) return;
        float dt = Time.fixedDeltaTime;
        vel.y -= gravedad * dt;
        Vector2 p = transform.position, paso = vel * dt;
        float radio = Mathf.Min(Medio.x, Medio.y);

        if (Golpear(p, paso, radio)) { Romper(); return; }

        // piso o pared: se rompe. El techo solo la frena para arriba.
        var h = Physics2D.CircleCast(p, radio * 0.8f, paso.normalized, paso.magnitude, piso);
        if (h.collider != null && !h.collider.isTrigger)
        {
            if (h.normal.y < -0.5f) { vel.y = Mathf.Min(vel.y, 0f); paso.y = Mathf.Min(paso.y, 0f); }
            else { transform.position = h.centroid; Romper(); return; }
        }
        transform.position = new Vector3(p.x + paso.x, p.y + paso.y, transform.position.z);
        transform.Rotate(0f, 0f, -Mathf.Sign(vel.x) * 540f * dt);
        if (p.y < lugar.y - 40f) Romper();
    }

    // El primer enemigo que toca en este paso.
    bool Golpear(Vector2 p, Vector2 paso, float radio)
    {
        var filtro = new ContactFilter2D();
        filtro.NoFilter();   // los enemigos son triggers
        int n = Physics2D.OverlapCircle(p + paso * 0.5f, radio + paso.magnitude * 0.5f, filtro, s_toca);
        for (int i = 0; i < n; i++)
        {
            var jefe = s_toca[i].GetComponentInParent<JefeCaballero>();
            if (jefe != null) { jefe.RecibirRoca(p); return true; }
            var enemigo = s_toca[i].GetComponentInParent<IStunnable>();
            if (enemigo == null) continue;
            if (mata) enemigo.Defeat();
            else if (enemigo is EnemigoBase soldado) soldado.HitByValija(p);   // lo tira al piso
            else enemigo.HitByRock(p);
            return true;
        }
        return false;
    }

    void Romper()
    {
        Sonidos.PlayEn(romperSound, "plataforma_rompe", transform.position, Sonidos.EnPantalla);
        EnemigoFX.Pixelar(sr, null, 0.8f);
        estado = Estado.Rota;
        sr.enabled = false;
        MostrarTecla(false);
        vuelveEn = Time.time + reaparece;
    }

    // ---- la tecla E (los mismos dibujos que la roca grande) ----

    void MostrarTecla(bool ver)
    {
        if (!ver) { if (tecla != null) tecla.enabled = false; return; }
        if (tecla == null)
        {
            if (!RocaGrande.CargarTeclas()) return;
            tecla = new GameObject("Tecla E").AddComponent<SpriteRenderer>();
            tecla.sprite = RocaGrande.Teclas[0];
            tecla.sortingOrder = orden + 10;
        }
        tecla.enabled = true;
    }
}
