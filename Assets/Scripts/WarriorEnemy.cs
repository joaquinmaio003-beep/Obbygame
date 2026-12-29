using System.Collections;
using UnityEngine;

/// <summary>
/// Enemigo guerrero (melee). Patrulla; cuando ve a Obby lo persigue, y al
/// tenerlo cerca lanza un espadazo que le hace dano SOLO en el instante del golpe.
///
/// Setup: SpriteRenderer + Collider2D (Trigger) + Rigidbody2D (Kinematic solo) +
/// este script. La deteccion de piso/pared usa el tamano real (bounds).
/// </summary>
public partial class WarriorEnemy : EnemigoBase
{
    [Header("Animacion del espadazo")]
    public Anim attack;       // warrior_attack_00..02

    [Header("Movimiento")]
    public float patrolSpeed = 1.5f;
    public float chaseSpeed = 2.8f;

    [Header("Deteccion / ataque")]
    [Tooltip("Distancia (radial) a la que detecta a Obby. Saltar no te saca del rango.")]
    public float detectRange = 6f;
    [Tooltip("Distancia a la que lanza el espadazo.")]
    public float attackRange = 1.3f;
    public float attackCooldown = 1.2f;
    [Tooltip("Tiempo de la anim antes de que el golpe pegue.")]
    public float attackWindup = 0.3f;
    [Tooltip("Si Obby esta mas alto que esto (ej: colgado de una pared), no lo persigue ni gira debajo.")]
    public float maxReachHeight = 2.5f;

    [Header("Sonido y aviso")]
    [Tooltip("Al lanzar el espadazo.")]
    public AudioClip attackSound;
    [Tooltip("Color con el que titila durante el amague del golpe (aviso para que el jugador esquive).")]
    public Color attackWarnColor = new Color(1f, 0.45f, 0.45f, 1f);

    // --- estado propio (lo comun esta en EnemigoBase) ---
    float aireVelX;     // avance de costado mientras dura un saltito (fallVel negativa = subiendo)
    float atravesarHastaY = float.PositiveInfinity;   // saliendo de un techo: no busca piso hasta quedar por debajo
    float quietoHasta;  // espera parado (mirando a Obby) hasta este momento
    bool amenaza;       // mientras te ve revolea la espada (solo se ve: no pega)
    float separacion;   // > 0: no se encima con el guerrero que tiene adelante (ver MantenerDistancia)
    int turno;          // orden de llegada a la fila (0 = un guerrero comun del nivel: estaba desde antes)
    static int s_turnos;
    const float AlcanceEspada = 0.35f;   // cuanto mas alla de Attack Range llega la espada al pegar
    bool acomodado = true;   // ya tiene su lugar en la fila (un recien llegado todavia no: ver MirarFila)
    float acomodarAntesDe;   // si para este momento no encontro lugar, se da por acomodado igual
    float saltoAltura;  // persiguiendo avanza a los saltitos de esta altura (ver Saltarin)
    float saltoCada;    // cada cuantos segundos, mas o menos (0 = no salta)
    float saltoLejosDe; // a menos de esto de Obby no salta
    float proximoSalto;
    bool caminando;     // en el paso de fisica anterior venia caminando hacia Obby
    bool retirada;      // se esta yendo (ver Retirarse)
    bool inmunePiedras; // las piedras de Obby no lo aturden (ver InmuneAPiedras)
    float retiradaVel;
    float retiradaTope; // si para este momento no salio de la pantalla, se desvanece
    float trabadoDesde = -1f;   // desde cuando no puede avanzar en la retirada (-1 = puede)
    int ordenNormal;    // su orden de dibujo de siempre
    bool porDelante;    // dibujado por delante de todo (entrando en escena a traves del techo o del piso)
    bool isAttacking;
    float attackCdTimer;
    bool atento;    // te ve o te vio hace un momento

    protected override void Awake()
    {
        base.Awake();
        ordenNormal = sr.sortingOrder;
        ElegirOcupacion();
    }

    protected override bool Atacando => isAttacking;
    protected override void CortarAtaque() { isAttacking = false; sr.color = colorBase; }   // por si lo agarro en medio del amague
    protected override void AlMorir() { if (porDelante) PonerDelante(false); }

    protected override void ReiniciarEstado()
    {
        aireVelX = 0f;
        atravesarHastaY = float.PositiveInfinity;
        PonerDelante(false);
        quietoHasta = 0f;
        amenaza = false;
        retirada = false;
        escondido = vigila = false;
        sr.enabled = true;
        attackCdTimer = 0f;
        atento = false;
        ElegirOcupacion();
    }

    // la piedra de Obby: flash + stun (sin moverlo, para no buguearlo contra paredes/bordes)
    public override void HitByRock(Vector2 fromPos)
    {
        if (inmunePiedras) return;   // ni lo aturde ni parpadea: la piedra le rebota sin hacerle nada
        if (hitFX != null) hitFX.Flash();
        Sonidos.PlayEn(stunSound, transform.position, Sonidos.EnPantalla);
        StunDeGolpe(fromPos);
    }

    void Update()
    {
        if (muerto || DormidoUpdate()) return;
        if (EntrandoUpdate()) return;   // trepandose al techo del tren o cayendo de la navecita
        if (escondido) return;          // atras de la piedra (ver WarriorEnemy.Horda.cs)
        if (attackCdTimer > 0f) attackCdTimer -= Time.deltaTime;
        if (SustoUpdate()) return;

        // alerta: "!" cuando te ve (con linea de vision) y te puede alcanzar (yendose no: ya no viene por vos)
        Alerta(!isStunned && !isRecovering && atento && !retirada && !vigila);

        if (!isStunned && !isRecovering && !isAttacking && !enElAire && attackCdTimer <= 0f   // cayendo no pega
            && Time.time >= quietoHasta && !retirada
            && InRange(attackRange) && Reachable() && CanSeePlayer())
            StartCoroutine(AttackRoutine());

        Anim horda = AnimHorda();
        Anim target = isStunned ? AnimStun
                     : isRecovering ? stunRecover
                     : isAttacking ? attack
                     : horda != null ? horda
                     // amenaza: mientras te ve revolea la espada (camine, salte o espere), pero pegado a
                     // Obby no: ahi cada espadazo que se ve es uno de verdad (si no, parecia que le
                     // pegaban y no le hacian nada)
                     : amenaza && atento && !InRange(attackRange + 1.5f) ? attack
                     : golpeando ? golpeEscudo
                     : Mathf.Abs(rb.linearVelocity.x) > 0.05f ? walk
                     : atento || enElAire ? idle
                     : ocupado != null ? ocupado   // siesta o farol
                     : AnimQuieto;
        PonerAnim(target);
        Advance();
    }

    void FixedUpdate()
    {
        if (muerto) return;
        if (Dormido()) { rb.linearVelocity = Vector2.zero; return; }
        if (EntrandoFijo()) return;
        if (escondido) { rb.linearVelocity = Vector2.zero; return; }
        bool veniaCaminando = caminando;   // para saber si recien arranca a caminar (ver los saltitos)
        caminando = false;
        golpeando = false;

        SnapToGround();
        ActualizarAtencion();
        // algo lo desperto: Obby cerca, la roca, una piedra
        if (atento || Asustado || isStunned || isRecovering || isAttacking) { ocupado = null; CortarDescanso(); }
        // quieto: asustado (lo lleva la roca), en el aire (cae derecho), aturdido o pegando
        if (Asustado || enElAire || isStunned || isRecovering || isAttacking) { rb.linearVelocity = Vector2.zero; return; }

        // se va (ver Retirarse): corre alejandose de Obby hasta salir de la pantalla
        if (retirada) { Retirada(); return; }

        // esperando (ver Esperar): parado en el lugar, mirando a Obby
        if (Time.time < quietoHasta) { EncararConCalma(); rb.linearVelocity = Vector2.zero; return; }

        // te ve (o te vio hace un momento) y podes alcanzarlo: te persigue, pero NO se trepa ni se cae.
        // Si Obby esta colgado muy arriba de una pared, no lo persigue (no gira como loco debajo).
        if (atento) { Perseguir(veniaCaminando); return; }

        // durmiendo, con el farol o descansando: parado en el lugar
        if (patrolSpeed <= 0f) DescansoFijo();
        if (ocupado != null || patrolSpeed <= 0f || (separacion <= 0f && Descansar())) { rb.linearVelocity = Vector2.zero; return; }

        // patrulla: si adelante hay pared/precipicio/escalon alto -> FRENA y gira (pero SI baja colinas)
        if (flipCd > 0f) flipCd -= Time.fixedDeltaTime;
        if (!CanAdvance())
        {
            rb.linearVelocity = Vector2.zero;              // no avanza hacia el borde/pared
            if (flipCd <= 0f) { Flip(); flipCd = 0.3f; }
        }
        else rb.linearVelocity = new Vector2(dir * patrolSpeed, 0f);
    }

    void Perseguir(bool veniaCaminando)
    {
        EncararConCalma();
        if (GolpearEscudo()) { golpeando = true; rb.linearVelocity = Vector2.zero; return; }
        // se frena (y te sigue encarando) si ya te tiene a tiro, si no puede avanzar, o si
        // adelante tiene a otro guerrero: hacen fila en vez de encimarse
        MirarFila(out bool frenar, out bool apurar);
        bool quieto = InRange(attackRange) || !CanAdvance();   // ya te tiene a tiro, o adelante hay pared o pozo
        // Recien llegado que ya es uno mas de la fila: con lugar libre adelante y atras, o que ya
        // espero bastante, o que quedo primero (a tiro de Obby o contra una pared): ahi ya no puede
        // adelantarse, asi que los de atras lo tienen que respetar. Si no, caminaban hasta su mismo
        // lugar y quedaban encimados atacando a Obby.
        if (!acomodado && ((!frenar && !apurar) || quieto || Time.time >= acomodarAntesDe)) acomodado = true;
        if (quieto || frenar) { rb.linearVelocity = Vector2.zero; return; }

        // recien llegado con otro pegado atras: se apura hasta sacarle distancia (en vez de frenarlo a el)
        float paso = apurar ? chaseSpeed * 1.5f : chaseSpeed;
        // Saltarin: cada tanto avanza con un saltito, al mismo paso que camina (apurado tambien).
        // Cada uno a su tiempo: cuando arranca a caminar (despues de esperar, de un salto, de estar
        // frenado) sortea de nuevo cuando le toca; si no, los que esperaban juntos saltaban todos
        // juntos. Cerca de Obby no salta: ahi solo revolea la espada.
        if (saltoCada > 0f)
        {
            if (!veniaCaminando) proximoSalto = Time.time + saltoCada * Random.Range(0.3f, 1.7f);
            else if (Time.time >= proximoSalto)
            {
                proximoSalto = Time.time + saltoCada * Random.Range(0.3f, 1.7f);
                if (!InRange(saltoLejosDe)) Saltar(saltoAltura, paso);
            }
        }
        caminando = true;
        rb.linearVelocity = enElAire ? Vector2.zero : new Vector2(dir * paso, 0f);   // en el aire lo mueve el salto
    }

    // Atento = te ve ahora o te vio hace un momento (memoryTime). Sin esa memoria, donde te ve y
    // te pierde a cada rato alternaba entre encararte y patrullar: giraba sin parar.
    void ActualizarAtencion()
    {
        if (giroCd > 0f) giroCd -= Time.fixedDeltaTime;
        float rango = ocupado != null ? Mathf.Min(rangoDespertar, detectRange) : detectRange;
        if (InRange(rango) && Reachable() && CanSeePlayer()) recuerdo = memoryTime;
        else if (recuerdo > 0f) recuerdo -= Time.fixedDeltaTime;
        atento = recuerdo > 0f || vigila;
    }

    // Obby esta a una altura que el guerrero puede alcanzar (no colgado arriba de una pared)
    bool Reachable()
    {
        if (player == null) return false;
        return player.position.y - col.bounds.center.y <= maxReachHeight;
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;
        rb.linearVelocity = Vector2.zero;
        FacePlayer();
        SetAnim(attack);
        Sonidos.PlayEn(attackSound, transform.position, Sonidos.EnPantalla);

        yield return EnemigoFX.Amague(sr, colorBase, attackWarnColor, attackWindup);   // titila: aviso para esquivar

        // Momento del golpe: si Obby sigue al alcance de la espada y adelante -> le pega. La espada
        // llega un poco mas lejos que la distancia a la que arranca el golpe (si no, con que Obby se
        // corriera un pelito durante el aviso el espadazo lo atravesaba sin hacerle nada), y si Obby
        // esta practicamente encima del guerrero tambien le pega, para el lado que sea.
        if (player != null && InRange(attackRange + AlcanceEspada) && playerHealth != null)
        {
            float dx = player.position.x - CentroX();   // adelante del CUERPO, no del centro del dibujo
            if ((int)Mathf.Sign(dx) == dir || Mathf.Abs(dx) < 0.35f)
                playerHealth.Hurt(transform.position);
        }

        // resto de la animacion
        float rest = AnimDuration(attack) - attackWindup;
        if (rest > 0f) yield return new WaitForSeconds(rest);

        attackCdTimer = attackCooldown;
        isAttacking = false;
    }

    // ---- entrada en escena (los usa la Emboscada) ----

    /// <summary>Las piedras de Obby no lo aturden: le rebotan sin hacerle nada (los de la emboscada).</summary>
    public bool InmuneAPiedras { get => inmunePiedras; set => inmunePiedras = value; }

    /// <summary>Esta en el aire: cayendo o en medio de un saltito.</summary>
    public bool EnElAire => enElAire;

    /// <summary>Mientras te ve revolea la espada. Solo se ve: pega recien cuando llega, como siempre.</summary>
    public bool Amenaza { get => amenaza; set => amenaza = value; }

    // NO hay dano por contacto: el guerrero lastima UNICAMENTE en el instante del
    // espadazo (ver AttackRoutine). Chocarlo o rozarle la espada no hace nada.

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
