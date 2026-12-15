using System.Collections;
using UnityEngine;

/// <summary>
/// Enemigo que patrulla una plataforma; cuando ve a Obby cerca se DETIENE,
/// lo encara y le dispara repetido; se queda stuneado cuando algo llama a
/// Stun() (la piedra que tira Obby). No hace dano al tocarlo.
/// Lo comun con los otros soldados (piso, stun, muerte, reaparecer) esta en EnemigoBase.
///
/// Setup: SpriteRenderer + Collider2D (Trigger) + Rigidbody2D (lo pasa a
/// Kinematic solo) + este script. Un hijo "FirePoint" adelante para el tiro.
/// </summary>
public class Enemy : EnemigoBase
{
    [Header("Animacion del tiro")]
    public Anim shoot;        // enemy_shoot_00..02

    [Header("Patrulla")]
    [Tooltip("0 = no patrulla, se queda en su lugar (el minero de la TNT).")]
    public float moveSpeed = 1.5f;

    [Header("Disparo")]
    public bool canShoot = true;
    [Tooltip("Prefab del proyectil (con EnemyProjectile o Dinamita).")]
    public GameObject projectilePrefab;
    [Tooltip("Desde donde sale el tiro. Si queda vacio usa el centro + Fire Offset.")]
    public Transform firePoint;
    [Tooltip("Offset del tiro si no hay FirePoint (subi la Y para que no dispare tan abajo). X se invierte segun a donde mira.")]
    public Vector2 fireOffset = new Vector2(0.4f, 0.4f);
    [Tooltip("Distancia (radial) a la que detecta a Obby. Saltar no te saca del rango.")]
    public float shootRange = 7f;
    [Tooltip("Te ve aunque haya paredes o roca en el medio (los mineros de la TNT del nivel 6). Apagado = solo si no hay nada entre los dos.")]
    public bool veATravesDeParedes = false;
    public float shootCooldown = 1.5f;
    [Tooltip("Tiempo de la anim de disparo antes de soltar el tiro.")]
    public float shootWindup = 0.4f;
    [Tooltip("Al disparar. Vacio en el minero de la TNT = el de fabrica (al revolear la dinamita).")]
    public AudioClip shootSound;

    bool isShooting;
    bool isAlerted;           // vio a Obby: se detiene y dispara
    float shootCdTimer;

    protected override bool Atacando => isShooting;
    protected override void CortarAtaque() { isShooting = false; }
    protected override void ReiniciarEstado() { shootCdTimer = 0f; }

    // con 'Ve A Traves De Paredes' alcanza con que Obby este vivo y en rango (el rango lo mira Update)
    protected override bool CanSeePlayer()
    {
        if (!veATravesDeParedes) return base.CanSeePlayer();
        return player != null && !PlayerRespawn.ObbyMuerto(player);
    }

    // la piedra de Obby: flash + stun (sin moverlo, para no buguearlo contra paredes/bordes)
    public override void HitByRock(Vector2 fromPos)
    {
        if (hitFX != null) hitFX.Flash();
        Sonidos.PlayEn(stunSound, transform.position, Sonidos.EnPantalla);
        Stun();
    }

    void Update()
    {
        if (muerto || DormidoUpdate()) return;
        if (shootCdTimer > 0f) shootCdTimer -= Time.deltaTime;
        if (SustoUpdate()) return;

        // alerta = te ve ahora o te vio hace un momento (memoryTime). Sin esa memoria, donde te ve y
        // te pierde a cada rato alternaba entre apuntarte y patrullar: giraba sin parar.
        bool ve = InRange(shootRange) && CanSeePlayer();
        if (ve) recuerdo = memoryTime;
        else if (recuerdo > 0f) recuerdo -= Time.deltaTime;
        isAlerted = !isStunned && !isRecovering && recuerdo > 0f;
        Alerta(isAlerted);

        // parado apuntando: dispara repetido mientras te VE (de memoria no tira; cayendo tampoco)
        if (ve && isAlerted && !isShooting && canShoot && shootCdTimer <= 0f && !enElAire)
            StartCoroutine(ShootRoutine());

        // animacion segun el estado
        if (isStunned) SetAnimIfChanged(stun);
        else if (isRecovering) SetAnimIfChanged(stunRecover);
        else if (isShooting) SetAnimIfChanged(shoot);
        else if (isAlerted) ShowAimPose();   // parado apuntando: pose fija, no repite idle
        else SetAnimIfChanged(Mathf.Abs(rb.linearVelocity.x) > 0.05f ? walk : idle);
        Advance();
    }

    void FixedUpdate()
    {
        if (muerto) return;
        if (Dormido()) { rb.linearVelocity = Vector2.zero; return; }

        SnapToGround(); // siempre pegado al piso (no flotando)
        if (giroCd > 0f) giroCd -= Time.fixedDeltaTime;

        // quieto: asustado (lo lleva la roca), en el aire (cae derecho), aturdido o disparando
        if (Asustado || enElAire || isStunned || isRecovering) { rb.linearVelocity = Vector2.zero; return; }

        // te ve: se queda quieto y te encara
        if (isAlerted) { EncararConCalma(); rb.linearVelocity = Vector2.zero; return; }

        // disparando, o Move Speed en 0 (el minero de la TNT): no camina
        if (isShooting || moveSpeed <= 0f) { rb.linearVelocity = Vector2.zero; return; }

        // patrulla: si adelante hay pared/precipicio/escalon alto -> FRENA y gira (pero SI baja colinas)
        if (flipCd > 0f) flipCd -= Time.fixedDeltaTime;
        if (!CanAdvance())
        {
            rb.linearVelocity = Vector2.zero;              // no avanza hacia el borde/pared
            if (flipCd <= 0f) { Flip(); flipCd = 0.25f; }
        }
        else rb.linearVelocity = new Vector2(dir * moveSpeed, 0f);
    }

    IEnumerator ShootRoutine()
    {
        isShooting = true;
        rb.linearVelocity = Vector2.zero;
        FacePlayer();
        SetAnim(shoot);

        yield return new WaitForSeconds(shootWindup);

        if (!isStunned && projectilePrefab != null)
        {
            Vector3 spawn = firePoint != null
                ? firePoint.position
                : transform.position + new Vector3(fireOffset.x * dir, fireOffset.y, 0f);
            var go = Instantiate(projectilePrefab, spawn, Quaternion.identity);
            // la bala apunta al jugador: horizontal si esta al mismo nivel, diagonal si salto
            var proj = go.GetComponent<EnemyProjectile>();
            if (proj != null)
                proj.Launch(player != null ? (Vector2)player.position - (Vector2)spawn : new Vector2(dir, 0f));
            // la dinamita del minero: va en curva hasta donde esta Obby
            var tnt = go.GetComponent<Dinamita>();
            if (tnt != null)
                tnt.Lanzar(player != null ? (Vector2)player.position : (Vector2)spawn + new Vector2(dir * 3f, 0f));
            // el minero de la TNT tiene su sonido de fabrica al revolearla; el tirador usa el suyo
            if (tnt != null) Sonidos.PlayEn(shootSound, "dinamita_tira", transform.position, Sonidos.EnPantalla);
            else Sonidos.PlayEn(shootSound, transform.position, Sonidos.EnPantalla);
        }

        shootCdTimer = shootCooldown;
        isShooting = false;
    }

    // parado apuntando: se queda fijo en el primer frame de shoot (no repite idle)
    void ShowAimPose()
    {
        if (shoot != null && shoot.frames != null && shoot.frames.Length > 0)
        {
            current = null; // Advance no toca el sprite
            sr.sprite = shoot.frames[0];
        }
        else SetAnimIfChanged(idle);
    }

    void OnDrawGizmosSelected()
    {
        var c = GetComponent<Collider2D>();
        int d = dir == 0 ? 1 : dir;
        if (c != null)
        {
            Bounds b = c.bounds;
            // los mismos rayos que usa CanAdvance()
            float ahead = b.extents.x + wallCheckMargin;
            Gizmos.color = Color.red;
            Vector3 ojo = new Vector3(b.center.x, b.min.y + maxStepHeight + 0.05f, 0f);
            Gizmos.DrawLine(ojo, ojo + new Vector3(d * (ahead + 0.05f), 0f, 0f));            // pared alta
            Vector3 front = new Vector3(b.center.x + d * (ahead + 0.05f), b.min.y + maxStepHeight, 0f);
            Gizmos.DrawLine(front, front + Vector3.down * (maxStepHeight + maxDropHeight));  // piso / precipicio
        }
        Gizmos.color = new Color(1f, 0.9f, 0f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, shootRange);
    }
}
