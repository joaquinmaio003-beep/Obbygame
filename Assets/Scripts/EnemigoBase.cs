using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lo que tienen en comun TODOS los soldados: animacion, alerta, memoria, susto, piedrazo, stun, muerte, reaparecer
/// en el checkpoint, y caminar por el piso (ver EnemigoBase.Sensores.cs). Lo que se agrega aca lo tienen todos.
/// Quien hereda de quien:
///   EnemigoBase
///     Enemy (tirador y minero)
///     EnemigoDePelea (persiguen y pegan)
///       EnemigoDeAgua (soldado del agua y camarones)
///       EnemigoDeEspada (en el piso): WarriorEnemy (guerrero) y EnemigoSierra
/// No va en ningun objeto.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public abstract partial class EnemigoBase : MonoBehaviour, IStunnable
{
    [System.Serializable]
    public class Anim { public Sprite[] frames; public float fps = 8f; }

    [Header("Animaciones (arrastra los frames)")]
    public Anim idle;
    public Anim walk;
    [Tooltip("En loop mientras esta aturdido.")]
    public Anim stun;
    [Tooltip("Se levanta despues del stun (una vez).")]
    public Anim stunRecover;

    [Tooltip("Mientras algo se lo lleva puesto (una roca que se hunde). Vacio = el de aturdido, quieto.")]
    public Anim bajoLaRoca;
    [Tooltip("En esos dibujos, donde esta la parte de arriba de la cabeza, desde el eje: ahi apoya la roca.")]
    public Vector2 cabezaBajoLaRoca;

    [Header("Orientacion")]
    [Tooltip("Destildar si el dibujo mira a la IZQUIERDA por defecto.")]
    public bool spriteFacesRight = true;

    [Header("Piso y caida")]
    [Tooltip("Layer del piso/paredes (para no caerse ni cruzar).")]
    public LayerMask groundLayer;
    [Tooltip("Margen extra para detectar pared, mas alla del cuerpo.")]
    public float wallCheckMargin = 0.08f;
    [Tooltip("Pega el enemigo al piso (que no quede flotando). Rango de busqueda hacia abajo.")]
    public float groundSnapDistance = 0.6f;
    [Tooltip("Subida maxima que tolera adelante (escalon/pendiente). Mas alto que esto = pared -> gira.")]
    public float maxStepHeight = 0.4f;
    [Tooltip("Bajada maxima adelante antes de considerarlo precipicio (para poder bajar colinas). Mas hondo = gira.")]
    public float maxDropHeight = 2f;
    [Tooltip("Inclinacion maxima que puede subir caminando (grados). Mas empinada que esto = pared -> gira.")]
    [Range(20f, 80f)] public float maxSlopeAngle = 55f;
    [Tooltip("Gravedad cuando se cae (ej: la roca lo empuja fuera de un borde).")]
    public float fallGravity = 30f;
    [Tooltip("Velocidad maxima de caida.")]
    public float maxFallSpeed = 18f;
    [Tooltip("Si cae mas abajo que esta altura (a un pozo), muere.")]
    public float killY = -20f;

    [Header("Vision")]
    [Tooltip("Capas que bloquean la vision (paredes/estructuras). Vacio = usa Ground Layer.")]
    public LayerMask sightBlockers;
    [Tooltip("Segundos que sigue atento despues de perderte de vista. Evita que gire sin parar donde te ve y te pierde a cada rato (esquinas, saltos).")]
    public float memoryTime = 0.8f;
    [Tooltip("Lejos de Obby (mas que esto) se pausa: no piensa ni se mueve. Ahorra rendimiento y evita que se vaya caminando a donde no lo esperas. 0 = nunca se pausa.")]
    public float sleepDistance = 25f;

    [Header("Stun")]
    public float defaultStunTime = 2.5f;

    [Header("Alerta")]
    [Tooltip("Objeto hijo con el '!' que se prende cuando te ve (opcional).")]
    public GameObject alertIcon;

    [Header("Sonido")]
    [Tooltip("Al recibir la piedra / quedar stuneado.")]
    public AudioClip stunSound;
    [Tooltip("Sonido al morir (aplastado por la roca, un pincho, etc). Vacio = el de fabrica.")]
    public AudioClip deathSound;
    [Tooltip("Cuando te ve (se le prende el '!'). Vacio = el de fabrica.")]
    public AudioClip alertSound;
    [Tooltip("Cuando se asusta porque la roca lo viene empujando (la sierra no se asusta). Vacio = el de fabrica.")]
    public AudioClip scareSound;

    // --- estado comun ---
    protected Rigidbody2D rb;
    protected SpriteRenderer sr;
    protected Collider2D col;
    protected EnemyHitFX hitFX;
    protected Transform player;
    protected PlayerRespawn playerHealth;
    protected int dir = 1;            // 1 der, -1 izq
    protected bool enElAire;          // cayendo (no hay piso debajo)
    protected float fallVel;          // velocidad de caida acumulada
    protected bool isStunned;
    protected bool isRecovering;      // levantandose tras el stun
    protected float flipCd;           // anti-jitter para no girar sin parar
    protected float giroCd;           // idem, mientras te encara
    protected float recuerdo;         // segundos que le quedan de seguir atento sin verte
    protected float sustoHasta;       // asustado hasta este momento (la roca lo viene empujando)
    protected float sustoGiro;        // cuenta para el proximo giro del susto
    protected bool avisado;           // ya sono el "!" de esta vez que te vio
    protected float proximaAlerta;    // el "!" no vuelve a sonar antes de este momento
    protected float proximoSusto;     // idem el susto
    protected bool muerto;            // se esta muriendo o ya murio (queda apagado)
    protected Color colorBase = Color.white;
    protected Collider2D[] colliders;
    protected Vector3 posInicial, escalaInicial;
    protected int dirInicial;
    // todos los soldados del nivel, para reponerlos (ver ResetAll)
    protected static readonly List<EnemigoBase> todos = new();

    // animacion
    protected Anim current;
    protected int frame;
    protected float frameTimer;

    // ---- lo que cambia en cada uno ----

    /// <summary>Esta atacando (tirando o pegando).</summary>
    protected abstract bool Atacando { get; }
    /// <summary>Corta el ataque que estaba haciendo (susto, stun, muerte, reaparecer).</summary>
    protected abstract void CortarAtaque();
    /// <summary>La piedra de Obby: destello y queda aturdido, sin moverlo (para no trabarlo contra paredes o bordes).</summary>
    public virtual void HitByRock(Vector2 fromPos)
    {
        if (hitFX != null) hitFX.Flash();
        Sonidos.PlayEn(stunSound, transform.position, Sonidos.EnPantalla);
        StunDeGolpe(fromPos);
    }
    /// <summary>Lo propio de cada uno que se vuelve a cero al reaparecer.</summary>
    protected virtual void ReiniciarEstado() { }
    /// <summary>Lo propio de cada uno al empezar a morir.</summary>
    protected virtual void AlMorir() { }
    /// <summary>Se puede aturdir ahora (la sierra a punto de explotar no).</summary>
    protected virtual bool PuedeAturdirse => true;
    /// <summary>Sonido de fabrica al morir.</summary>
    protected virtual string MuerteDeFabrica => "muerte_enemigo";

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        hitFX = GetComponent<EnemyHitFX>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.freezeRotation = true;
        colliders = GetComponentsInChildren<Collider2D>(true);
        foreach (var c in colliders) c.isTrigger = true;   // trigger (incluye hijos): no empuja nada (ej: cajas)

        var p = PlayerController2D.Actual;
        if (p != null) { player = p.transform; playerHealth = p.GetComponent<PlayerRespawn>(); }

        if (alertIcon != null) alertIcon.SetActive(false);
        SetAnim(idle);

        colorBase = sr.color;
        posInicial = transform.position;
        escalaInicial = transform.localScale;
        dirInicial = dir;
        todos.Add(this);
    }

    void OnDestroy() { todos.Remove(this); }

    public bool IsStunned => isStunned || isRecovering;

    /// <summary>Su collider.</summary>
    public Collider2D Cuerpo => col;

    /// <summary>Esta muerto (o muriendose).</summary>
    public bool Muerto => muerto;

    // ---- pedazos del Update que comparten ----

    // Lejos de Obby se pausa: no piensa ni se mueve (ver sleepDistance).
    protected bool Dormido()
    {
        if (sleepDistance <= 0f || player == null) return false;
        return ((Vector2)player.position - (Vector2)transform.position).sqrMagnitude > sleepDistance * sleepDistance;
    }

    /// <summary>Dormido (lejos de Obby): apaga el "!" y devuelve true para que no piense mas.</summary>
    protected bool DormidoUpdate()
    {
        if (!Dormido()) return false;
        if (alertIcon != null && alertIcon.activeSelf) alertIcon.SetActive(false);
        return true;
    }

    protected bool Asustado => Time.time < sustoHasta;

    /// <summary>
    /// Asustado (la roca lo viene empujando): no ataca, mira para todos lados con el "!" prendido
    /// y patalea en el lugar. Devuelve true si esta asustado (el Update no sigue).
    /// </summary>
    protected bool SustoUpdate()
    {
        if (!Asustado || isStunned || isRecovering) return false;
        if (alertIcon != null) alertIcon.SetActive(true);
        avisado = true;   // el susto ya tiene su sonido: al pasar no suena tambien el "!"
        CortarDescanso();
        if (Tiene(miedo)) SetAnimIfChanged(miedo);   // tiene su propia animacion de miedo (el caballero)
        else
        {
            sustoGiro -= Time.deltaTime;
            if (sustoGiro <= 0f) { Flip(); sustoGiro = 0.12f; }
            if (current != walk) SetAnim(walk);
        }
        Advance();
        return true;
    }

    /// <summary>Prende el "!" mientras te detecta y suena (no mas de una vez cada 3 segundos).</summary>
    protected void Alerta(bool detecta, bool conSonido = true)
    {
        if (alertIcon != null) alertIcon.SetActive(detecta);
        if (detecta && !avisado && conSonido && Time.time >= proximaAlerta)
        {
            proximaAlerta = Time.time + 3f;   // si te pierde y te vuelve a ver enseguida, no repite
            Sonidos.PlayEn(alertSound, "enemigo_alerta", transform.position);
        }
        avisado = detecta;
    }

    /// <summary>
    /// Atento = te ve ahora o te vio hace un momento (memoryTime). Sin esa memoria, donde te ve y te pierde a cada
    /// rato alternaba entre encararte y patrullar: giraba sin parar.
    /// </summary>
    protected bool SeAcuerda(bool teVe, float dt)
    {
        if (teVe) recuerdo = memoryTime;
        else if (recuerdo > 0f) recuerdo -= dt;
        return recuerdo > 0f;
    }

    // Obby dentro de un rango radial (saltar no lo saca del rango)
    protected bool InRange(float range)
    {
        if (player == null) return false;
        return ((Vector2)player.position - (Vector2)col.bounds.center).sqrMagnitude <= range * range;
    }

    // Linea de vision libre hasta Obby (una estructura en el medio lo tapa). Muerto o agarrado por las algas: no lo ve.
    protected virtual bool CanSeePlayer()
    {
        if (player == null || PlayerRespawn.ObbyMuerto(player) || Algas.LoTienen) return false;
        Vector2 eye = col.bounds.center;
        Vector2 to = (Vector2)player.position - eye;
        LayerMask blockers = sightBlockers.value != 0 ? sightBlockers : groundLayer;
        return !Physics2D.Raycast(eye, to.normalized, to.magnitude, blockers);
    }

    // ---- susto ----

    /// <summary>
    /// La roca lo esta empujando: se asusta mientras dure el empujon y un ratito mas. Deja de
    /// atacar (corta el ataque que estaba por soltar) y mira para todos lados.
    /// </summary>
    public virtual void Asustar()
    {
        if (muerto || isStunned || isRecovering) return;
        if (Atacando) { StopAllCoroutines(); CortarAtaque(); }
        if (!Asustado && Time.time >= proximoSusto)
        {
            proximoSusto = Time.time + 1.5f;
            Sonidos.PlayEn(scareSound, "enemigo_susto", transform.position);
        }
        sustoHasta = Time.time + 0.3f;
    }

    // ---- muerte ----

    /// <summary>Eliminado (roca, pincho): flash, polvo y se deshace en pixeles.</summary>
    public void Defeat()
    {
        if (muerto) return;
        Bounds b = col.bounds;   // antes de apagar los colliders (apagados dan bounds vacios)
        EmpezarMuerte();
        StartCoroutine(MuerteRoutine(b));
    }

    IEnumerator MuerteRoutine(Bounds b)
    {
        if (hitFX != null) hitFX.Flash();
        Sonidos.PlayEn(deathSound, MuerteDeFabrica, transform.position, Sonidos.EnPantalla);
        EnemigoFX.Polvo(b, sr, 6);
        yield return new WaitForSeconds(0.08f);   // que se alcance a ver el destello
        // se deshace en cuadraditos de su propio dibujo (con sus colores, no los del destello);
        // si no se puede recortar el sprite, se aplasta contra el piso
        if (!EnemigoFX.Pixelar(sr, hitFX != null ? hitFX.NormalMaterial : null))
            yield return EnemigoFX.Aplastar(transform, transform.position.y - b.min.y, 0.15f);
        Desaparecer();
    }

    /// <summary>Se rompio la plataforma donde estaba: cae con ella atravesando todo y desaparece.</summary>
    public void CaerYMorir(float gravedad, float tiempo)
    {
        if (muerto) return;
        EmpezarMuerte();
        StartCoroutine(CaidaRoutine(gravedad, tiempo));
    }

    IEnumerator CaidaRoutine(float gravedad, float tiempo)
    {
        yield return EnemigoFX.CaerAtravesando(transform, gravedad, maxFallSpeed, tiempo);
        Desaparecer();
    }

    // Deja de hacer todo: no ataca, nadie lo puede tocar y se apaga el "!".
    protected void EmpezarMuerte()
    {
        muerto = true;
        StopAllCoroutines();
        CortarAtaque();
        CortarEntrada();
        isStunned = false;
        isRecovering = false;
        rb.linearVelocity = Vector2.zero;
        sr.color = colorBase;
        AlMorir();
        if (alertIcon != null) alertIcon.SetActive(false);
        foreach (var c in colliders) if (c != null) c.enabled = false;
    }

    /// <summary>Lo lleva puesto algo (el cartel del tren): deja de hacer todo y queda desmayado. Lo mueve quien lo lleva.</summary>
    public void LlevarPuesto()
    {
        if (muerto) return;
        EmpezarMuerte();
        SetAnim(Tiene(bajoLaRoca) ? bajoLaRoca : stun);
    }

    /// <summary>
    /// Mientras se lo lleva una roca ('t' = segundos desde que lo agarro): los dos primeros cuadros son el aplaston y los
    /// demas se repiten. 'debajo' = la parte de abajo de la roca: le queda la cabeza justo ahi. Se llama en cada paso.
    /// </summary>
    public void BajoLaRoca(Vector2 debajo, float t)
    {
        if (!muerto) return;
        Vector2 cabeza;
        if (Tiene(bajoLaRoca) && bajoLaRoca.frames.Length > 2)
        {
            const float Aplaston = 0.14f;
            int n = bajoLaRoca.frames.Length - 2;
            sr.sprite = bajoLaRoca.frames[t < Aplaston ? Mathf.Min(1, (int)(t / Aplaston * 2f)) : 2 + (int)((t - Aplaston) * bajoLaRoca.fps) % n];
            transform.rotation = Quaternion.Euler(0f, 0f, t < Aplaston ? 0f : Mathf.Sin(t * 15f) * 4f);
            cabeza = transform.TransformPoint(cabezaBajoLaRoca);
        }
        else cabeza = (Vector2)transform.TransformPoint(col.offset) + Vector2.up * (sr.bounds.extents.y * 0.6f);   // sin dibujo propio, mas o menos
        Vector2 falta = debajo - cabeza;
        // el primer instante se acomoda (la roca lo pudo tocar de costado); despues va pegado
        transform.position += (Vector3)(t < 0.08f ? falta * Mathf.Clamp01(0.35f + t * 8f) : falta);
    }

    /// <summary>El que ya venia llevado (LlevarPuesto) se deshace en pixeles en el lugar.</summary>
    public void DeshacerseYa()
    {
        if (!gameObject.activeSelf) return;
        Sonidos.PlayEn(deathSound, MuerteDeFabrica, transform.position, Sonidos.EnPantalla);
        EnemigoFX.Pixelar(sr, hitFX != null ? hitFX.NormalMaterial : null);
        Desaparecer();
    }

    // Se apaga en vez de destruirse: asi puede volver si PlayerRespawn repone a los enemigos.
    protected void Desaparecer() { gameObject.SetActive(false); }

    // ---- reaparecer ----

    /// <summary>Todos los soldados vuelven a su lugar y los muertos reaparecen (al volver a un checkpoint).</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < todos.Count; i++)
            if (todos[i] != null) todos[i].Reaparecer();
    }

    protected void Reaparecer()
    {
        gameObject.SetActive(true);
        StopAllCoroutines();
        muerto = false;
        CortarAtaque();
        CortarEntrada();
        isStunned = false;
        isRecovering = false;
        enElAire = false;
        fallVel = 0f;
        flipCd = 0f;
        giroCd = 0f;
        recuerdo = 0f;
        CortarDescanso();
        ReiniciarEstado();
        transform.position = posInicial;
        transform.localScale = escalaInicial;
        dir = dirInicial;
        rb.linearVelocity = Vector2.zero;
        sr.color = colorBase;
        foreach (var c in colliders) if (c != null) c.enabled = true;
        if (alertIcon != null) alertIcon.SetActive(false);
        SetAnim(idle);
    }

    // ---- animacion ----

    protected void SetAnim(Anim a)
    {
        current = a; frame = 0; frameTimer = 0f;
        if (a != null && a.frames != null && a.frames.Length > 0) sr.sprite = a.frames[0];
    }

    protected void SetAnimIfChanged(Anim a)
    {
        if (a != current) SetAnim(a);
    }

    protected void Advance()
    {
        if (current == null || current.frames == null || current.frames.Length == 0) return;
        frameTimer += Time.deltaTime;
        float step = 1f / Mathf.Max(1f, current.fps);
        while (frameTimer >= step) { frameTimer -= step; frame = (frame + 1) % current.frames.Length; }
        sr.sprite = current.frames[frame];
    }

    // duracion de una animacion (frames / fps)
    protected static float AnimDuration(Anim a)
    {
        if (a == null || a.frames == null || a.frames.Length == 0) return 0f;
        return a.frames.Length / Mathf.Max(1f, a.fps);
    }
}
