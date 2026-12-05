using System.Collections;
using UnityEngine;

/// <summary>
/// ENEMIGO SIERRA. Se mueve y pelea igual que el guerrero (patrulla, persigue a Obby
/// y lo golpea solo en el instante del ataque), PERO ademas ROMPE los obstaculos que
/// tiene adelante para poder seguir avanzando siempre.
/// Lo comun con los otros soldados (piso, stun, muerte, reaparecer) esta en EnemigoBase.
///
/// Solo rompe objetos que tengan el componente Destructible (arboles, rocas, pinchos).
/// El piso y las paredes del tilemap NO se rompen nunca, porque no lo llevan.
/// Ademas, lo rompible no cuenta como pared: en vez de darse vuelta, se le planta
/// adelante y lo parte.
///
/// Setup: SpriteRenderer + Collider2D (Trigger) + Rigidbody2D (Kinematic solo) +
/// este script. La deteccion de piso/pared usa el tamano real (bounds).
/// </summary>
public partial class EnemigoSierra : EnemigoBase
{
    [Header("Animacion del sierrazo")]
    public Anim attack;

    [Header("Movimiento")]
    public float patrolSpeed = 1.5f;
    public float chaseSpeed = 2.8f;
    [Tooltip("Bajada maxima que se anima a bajar CUANDO TE PERSIGUE (mas alta que la de patrulla, para que se tire a buscarte).")]
    public float chaseDropHeight = 6f;
    [Tooltip("Sonido al aterrizar. Vacio = el de fabrica.")]
    public AudioClip landSound;

    [Header("Deteccion / ataque")]
    [Tooltip("Distancia (radial) a la que detecta a Obby. Saltar no te saca del rango.")]
    public float detectRange = 6f;
    [Tooltip("Cuanto llega el golpe hacia ADELANTE, desde el borde del cuerpo. Bajo = tenes que estar pegado.")]
    public float attackRange = 0.45f;
    [Tooltip("Cuanto llega el golpe hacia ARRIBA, para pegarle al que salta encima.")]
    public float attackUpReach = 0.6f;
    public float attackCooldown = 1.2f;
    [Tooltip("Tiempo de la anim antes de que el golpe pegue.")]
    public float attackWindup = 0.3f;
    [Tooltip("Cuanto tiempo queda ACTIVO el golpe (seg). Con un solo instante lo esquivas caminando.")]
    public float attackActiveTime = 0.18f;
    [Tooltip("Si Obby esta mas alto que esto (ej: colgado de una pared), no lo persigue ni gira debajo.")]
    public float maxReachHeight = 2.5f;
    [Tooltip("Al lanzar el sierrazo. Vacio = el de fabrica.")]
    public AudioClip attackSound;
    [Tooltip("Color con el que titila durante el amague del golpe (aviso para que el jugador esquive).")]
    public Color attackWarnColor = new Color(1f, 0.45f, 0.45f, 1f);

    [Header("Sierra (romper obstaculos)")]
    [Tooltip("Hasta que distancia adelante detecta algo rompible para partirlo.")]
    public float breakRange = 0.6f;
    [Range(0f, 1f)]
    [Tooltip("Desde que altura del cuerpo cuenta el piedrazo (0 = pies, 1 = techo). Abajo esta la parte robotica, que es inmune; arriba va el soldado, que si se aturde.")]
    public float stunZoneFromHeight = 0.6f;

    // --- estado propio (lo comun esta en EnemigoBase) ---
    bool isAttacking;
    float attackCdTimer;
    bool persiguiendo;  // true mientras te esta cazando (baja de las plataformas)

    // embestida (la maneja PersecucionSierra): corre derecho sin frenar, cortando lo que encuentra
    bool embistiendo;
    float velEmbestida;
    float tiempoCorte;  // > 0: muestra la animacion del sierrazo mientras corre
    float golpeCd;      // para no pegarle a Obby en cada frame mientras lo pasa por encima
    bool sobrecargado;  // se frena, titila y tiembla hasta explotar (final de la persecucion)

    protected override bool Atacando => isAttacking;
    protected override void CortarAtaque() { isAttacking = false; sr.color = colorBase; }   // por si lo agarro en medio del amague
    protected override bool PuedeAturdirse => !sobrecargado;   // a punto de explotar ya no se aturde
    protected override string MuerteDeFabrica => "muerte_sierra";

    protected override void ReiniciarEstado()
    {
        attackCdTimer = 0f;
        persiguiendo = false;
        embistiendo = false;
        tiempoCorte = 0f;
        golpeCd = 0f;
        sobrecargado = false;
        SubidaSuave = 0f;
    }

    /// <summary>La sierra NO se asusta: es una maquina, a la roca la parte con el sierrazo.</summary>
    public override void Asustar() { }

    // La piedra de Obby solo lo aturde si le pega ARRIBA, donde va el soldado. Si le pega en la
    // parte robotica (el carro), no le hace nada. Nunca lo mata.
    public override void HitByRock(Vector2 fromPos)
    {
        Bounds b = col.bounds;
        if (fromPos.y < b.min.y + b.size.y * stunZoneFromHeight) return;   // pego en el carro: rebota y listo
        if (hitFX != null) hitFX.Flash();
        Sonidos.PlayEn(stunSound, "sierra_stun", transform.position, Sonidos.EnPantalla);
        Stun();
    }

    void Update()
    {
        if (muerto) return;
        if (!embistiendo && DormidoUpdate()) return;

        if (attackCdTimer > 0f) attackCdTimer -= Time.deltaTime;
        if (tiempoCorte > 0f) tiempoCorte -= Time.deltaTime;
        if (golpeCd > 0f) golpeCd -= Time.deltaTime;

        // alerta: "!" cuando te ve y te puede alcanzar. En la persecucion (embistiendo) no suena:
        // ahi ya tiene su propio sonido al aparecer.
        Alerta(!isStunned && !isRecovering && (persiguiendo || embistiendo), !embistiendo);
        if (embistiendo)
        {
            // corriendo no se frena a pegar: si agarra a Obby con la sierra, lo agarro. Que pasa
            // ahi lo decide quien maneja la embestida (AlAtrapar); si nadie, le saca una vida.
            if (!isStunned && !isRecovering && golpeCd <= 0f && playerHealth != null && !playerHealth.EstaMuerto && PlayerEnCajaDeGolpe())
            {
                golpeCd = 0.4f;
                tiempoCorte = Mathf.Max(tiempoCorte, 0.3f);
                if (AlAtrapar != null) AlAtrapar();
                else playerHealth.Hurt(transform.position);
            }
        }
        else if (!sobrecargado)
        {
            // ataca a Obby si lo tiene cerca, O parte lo que tenga adelante para seguir avanzando
            bool puedeAtacar = !isStunned && !isRecovering && !isAttacking && !enElAire && attackCdTimer <= 0f;
            if (puedeAtacar && (PlayerEnCajaDeGolpe() || RompibleAdelante() != null))
                StartCoroutine(AttackRoutine());
        }

        Anim target = isStunned ? stun
                     : isRecovering ? stunRecover
                     : (isAttacking || tiempoCorte > 0f || sobrecargado) ? attack
                     : Mathf.Abs(rb.linearVelocity.x) > 0.05f ? walk
                     : idle;
        SetAnimIfChanged(target);
        Advance();
    }

    void FixedUpdate()
    {
        if (muerto) return;
        if (sobrecargado) { rb.linearVelocity = Vector2.zero; return; }   // clavado en el lugar, temblando
        if (!embistiendo && Dormido()) { rb.linearVelocity = Vector2.zero; return; }

        SnapToGround();
        ActualizarAtencion();

        if (isStunned || isRecovering || isAttacking) { rb.linearVelocity = Vector2.zero; return; }

        // embestida: corre derecho sin frenar (no patrulla, no mira bordes ni paredes).
        // El piedrazo en la cabeza lo sigue aturdiendo: es la forma de ganarle tiempo.
        if (embistiendo)
        {
            rb.linearVelocity = new Vector2(dir * velEmbestida * (enElAire ? 0.6f : 1f), 0f);
            return;
        }

        // cayendo: no gira ni frena en el aire, sigue derecho hasta tocar piso
        if (enElAire)
        {
            rb.linearVelocity = new Vector2(dir * (persiguiendo ? chaseSpeed : patrolSpeed) * 0.6f, 0f);
            return;
        }

        // te ve (o te vio hace un momento) y podes alcanzarlo: te persigue, pero NO se trepa ni se cae.
        // Si Obby esta colgado muy arriba de una pared, no lo persigue (no gira como loco debajo).
        if (persiguiendo)
        {
            EncararConCalma();
            if (PlayerEnCajaDeGolpe() || !CanAdvance()) rb.linearVelocity = Vector2.zero; // se frena, te sigue encarando
            else rb.linearVelocity = new Vector2(dir * chaseSpeed, 0f);
            return;
        }

        // patrulla: si adelante hay pared/precipicio/escalon alto -> FRENA y gira (pero SI baja colinas)
        if (flipCd > 0f) flipCd -= Time.fixedDeltaTime;
        if (!CanAdvance())
        {
            rb.linearVelocity = Vector2.zero;              // no avanza hacia el borde/pared
            if (flipCd <= 0f) { Flip(); flipCd = 0.3f; }
        }
        else
        {
            rb.linearVelocity = new Vector2(dir * patrolSpeed, 0f);
        }
    }

    // Atento = te ve ahora o te vio hace un momento (memoryTime). Sin esa memoria, donde te ve y
    // te pierde a cada rato alternaba entre encararte y patrullar: giraba sin parar.
    void ActualizarAtencion()
    {
        if (giroCd > 0f) giroCd -= Time.fixedDeltaTime;
        if (InRange(detectRange) && Reachable() && CanSeePlayer()) recuerdo = memoryTime;
        else if (recuerdo > 0f) recuerdo -= Time.fixedDeltaTime;
        persiguiendo = recuerdo > 0f;
    }

    // ---------------- embestida (para la persecucion entre los arboles) ----------------

    /// <summary>Donde esta su cuerpo, en X.</summary>
    public float CuerpoX => CentroX();

    /// <summary>Altura de sus pies (el piso por donde corre).</summary>
    public float PiesY => col.bounds.min.y;

    /// <summary>Durante una embestida: se llama cuando agarra a Obby con la sierra (lo pone PersecucionSierra).</summary>
    public System.Action AlAtrapar;

    // Obby esta a una altura que el guerrero puede alcanzar (no colgado arriba de una pared)
    bool Reachable()
    {
        if (player == null) return false;
        return player.position.y - col.bounds.center.y <= maxReachHeight;
    }
    // Linea de vision: a diferencia de los otros enemigos, a este NO lo tapan las rocas
    // ni nada rompible (las parte igual). Solo lo ciegan las paredes y el piso de verdad.
    protected override bool CanSeePlayer()
    {
        if (player == null || PlayerRespawn.ObbyMuerto(player)) return false;   // muerto: ya no lo ataca
        Vector2 eye = col.bounds.center;
        Vector2 to = (Vector2)player.position - eye;
        LayerMask blockers = sightBlockers.value != 0 ? sightBlockers : groundLayer;

        var f = new ContactFilter2D();
        f.useTriggers = Physics2D.queriesHitTriggers;
        f.SetLayerMask(blockers);

        int n = Physics2D.Raycast(eye, to.normalized, f, s_hitBuf, to.magnitude);
        for (int i = 0; i < n; i++)
        {
            var c = s_hitBuf[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<Destructible>() != null) continue;  // una roca/arbol no lo tapa
            if (c.GetComponentInParent<PushableBox>() != null) continue;   // la caja tampoco
            return false;                                                  // pared o piso: no te ve
        }
        return true;
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;
        rb.linearVelocity = Vector2.zero;
        // solo se da vuelta hacia Obby si el objetivo es EL; si esta partiendo un obstaculo,
        // se queda mirando hacia donde iba.
        if (InRange(attackRange) && Reachable() && CanSeePlayer()) FacePlayer();
        SetAnim(attack);
        Sonidos.PlayEn(attackSound, "sierra_ataque", transform.position, Sonidos.EnPantalla);

        yield return EnemigoFX.Amague(sr, colorBase, attackWarnColor, attackWindup);   // titila: aviso para esquivar

        // ventana ACTIVA del golpe: chequea durante varios frames, no en un solo instante.
        // Con un instante solo lo esquivabas simplemente caminando.
        float tAtaque = 0f;
        bool pego = false;
        while (tAtaque < attackActiveTime)
        {
            if (!pego && playerHealth != null && PlayerEnCajaDeGolpe())
            {
                playerHealth.Hurt(transform.position);
                pego = true;
            }
            tAtaque += Time.deltaTime;
            yield return null;
        }

        // y parte lo que tenga adelante (arbol, pincho o la roca grande)
        RomperAdelante();

        // resto de la animacion
        float rest = AnimDuration(attack) - attackWindup;
        if (rest > 0f) yield return new WaitForSeconds(rest);

        attackCdTimer = attackCooldown;
        isAttacking = false;
    }

    // ---- contacto ----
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
