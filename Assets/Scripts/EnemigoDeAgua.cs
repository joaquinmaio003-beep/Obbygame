using System.Collections;
using UnityEngine;

/// <summary>
/// ENEMIGOS DE ABAJO DEL AGUA: nadan, no pisan. Un solo script para los tres:
/// - Estocada (soldado del agua): te persigue y pega una embestida con el tridente.
/// - UnoDos (camaron boxeador): te persigue y pega dos pinas seguidas.
/// - Disparo (camaron pistolero): mantiene distancia, se pone a tu altura y tira.
/// Sin Obby cerca patrulla alrededor de donde lo pusiste y cada tanto frena a hacer algo ('Descansos').
/// La red de Obby los encierra unos segundos (Atrapar): forcejean, la rompen y vuelven a atacar.
/// Lo comun con los soldados de tierra (piedra, stun, muerte, checkpoint, "!") esta en EnemigoBase.
///
/// Uso: arrastra su prefab al nivel, a la altura que quieras. No atraviesa lo que este en la capa Grounded.
/// </summary>
public class EnemigoDeAgua : EnemigoBase
{
    public enum Forma { Estocada, UnoDos, Disparo }

    [Header("Como ataca")]
    public Forma ataque = Forma.Estocada;
    public Anim attack;
    [Tooltip("Segundos que dura cada cuadro del ataque.")]
    public float[] tiempos;
    [Tooltip("En que cuadros del ataque pega (o sale el tiro). El primero es el 0.")]
    public int[] cuadrosQuePegan = { 3 };
    [Tooltip("Color con el que titila antes de pegar (aviso para esquivar).")]
    public Color attackWarnColor = new Color(1f, 0.55f, 0.55f, 1f);
    [Tooltip("Distancia a la que te ve.")]
    public float detectRange = 8f;
    [Tooltip("De cuerpo a cuerpo: a esta distancia (de costado) arranca el golpe.")]
    public float attackRange = 1.9f;
    [Tooltip("Hasta donde llega el golpe, de costado y para arriba o abajo.")]
    public Vector2 alcance = new Vector2(2.1f, 0.9f);
    public float attackCooldown = 1.4f;
    [Tooltip("Velocidad con la que se tira para adelante al pegar.")]
    public float embestida = 5f;

    [Header("Nado")]
    [Tooltip("Nadando tranquilo. Vacio = usa Walk.")]
    public Anim patrulla;
    [Tooltip("Cuando te pierde de vista. Vacio = vuelve a lo suyo.")]
    public Anim busca;
    public float patrolSpeed = 1.3f;
    public float chaseSpeed = 3.4f;
    [Tooltip("Cuanto se aleja para cada lado de donde lo pusiste. 0 = se queda ahi.")]
    public float patrullaDistancia = 3f;

    [Header("Solo el que dispara")]
    public GameObject projectilePrefab;
    [Tooltip("De donde sale el tiro, desde el centro del dibujo (la X se da vuelta sola).")]
    public Vector2 bocaDelArma = new Vector2(0.5f, 0.4f);
    [Tooltip("Mas cerca que lo primero se aleja; mas lejos que lo segundo se acerca.")]
    public Vector2 distanciaComoda = new Vector2(4.5f, 6.5f);

    [Header("Sonido (vacio = el de fabrica)")]
    public AudioClip attackSound;

    const float TiempoBuscando = 3.5f;
    const float GiroAturdido = 155f;   // aturdido queda panza arriba

    Vector2 vel;            // hacia donde viene nadando
    Vector2 empuje;         // atacando: lo mueve el golpe
    bool atacando, atento, volviendo;
    float cd, buscarHasta, giro;
    float fase;             // para que no suban y bajen todos juntos
    RedCerrada red;         // != null: atrapado en la red de Obby
    float redHasta;
    AudioClip redSeRompe;

    protected override bool Atacando => atacando;
    protected override void CortarAtaque() { atacando = false; empuje = Vector2.zero; sr.color = colorBase; }

    protected override void Awake()
    {
        base.Awake();
        fase = Random.Range(0f, 6.28f);
    }

    protected override void ReiniciarEstado()
    {
        SacarRed();
        vel = Vector2.zero;
        atento = volviendo = false;
        cd = buscarHasta = giro = 0f;
        transform.rotation = Quaternion.identity;
    }

    public override void HitByRock(Vector2 fromPos)
    {
        if (hitFX != null) hitFX.Flash();
        Sonidos.PlayEn(stunSound, transform.position, Sonidos.EnPantalla);
        Stun();
    }

    /// <summary>Lo encierra la red de Obby por unos segundos. Devuelve false si ya estaba en una (o muerto).</summary>
    public bool Atrapar(RedDePesca arma)
    {
        if (muerto || red != null || !gameObject.activeInHierarchy) return false;
        Stun(arma.segundosAtrapado);   // no se mueve ni ataca, y se hunde despacio
        red = RedCerrada.Envolver(sr, col.bounds.center, arma.cerrada, Mathf.Clamp(sr.bounds.size.y * 1.08f, 1.5f, 3.2f), hitFX != null ? hitFX.NormalMaterial : null);
        redHasta = Time.time + arma.segundosAtrapado;
        redSeRompe = arma.seRompe;
        Sonidos.PlayEn(arma.atrapa, "red_atrapa", transform.position, Sonidos.EnPantalla);
        return true;
    }

    // Forcejea cada vez mas fuerte hasta que la rompe. Un ratito despues ya puede pegar de nuevo.
    void EnLaRed()
    {
        if (red == null) return;
        red.Forcejeo = Mathf.Clamp01(1f - (redHasta - Time.time) / 2f);
        if (isStunned) return;
        red.Romper(redSeRompe);
        red = null;
        cd = Mathf.Max(cd, 0.6f);
    }

    void SacarRed() { if (red != null) red.Quitar(); red = null; }
    protected override void AlMorir() { SacarRed(); }

    void Update()
    {
        EnLaRed();
        if (muerto || DormidoUpdate()) return;
        Girar();
        if (cd > 0f) cd -= Time.deltaTime;
        if (SustoUpdate()) return;

        bool libre = !isStunned && !isRecovering;
        bool antes = atento;
        if (InRange(detectRange) && CanSeePlayer()) recuerdo = memoryTime;
        else if (recuerdo > 0f) recuerdo -= Time.deltaTime;
        atento = libre && recuerdo > 0f;
        Alerta(atento);
        if (atento || !libre) { CortarDescanso(); buscarHasta = 0f; }
        else if (antes && Tiene(busca)) buscarHasta = Time.time + TiempoBuscando;   // lo acaba de perder

        if (atento && !atacando && cd <= 0f && ATiro()) StartCoroutine(AtaqueRoutine());
        if (atacando) return;   // el ataque maneja sus cuadros

        Anim quiere = !libre ? idle
                    : atento ? (vel.sqrMagnitude > 0.35f ? walk : idle)
                    : Time.time < buscarHasta ? busca
                    : vel.sqrMagnitude < 0.05f ? AnimQuieto
                    : volviendo || !Tiene(patrulla) ? walk : patrulla;
        SetAnimIfChanged(quiere);
        Advance();
    }

    // Aturdido se da vuelta despacio y queda panza arriba, meciendose; al volver se endereza.
    void Girar()
    {
        float quiere = red != null ? Mathf.Sin(Time.time * 22f) * 9f * red.Forcejeo   // en la red queda derecho y se sacude
                     : isStunned ? GiroAturdido + Mathf.Sin(Time.time * 3f) * 8f : 0f;
        if (Mathf.Approximately(giro, quiere)) return;
        giro = Mathf.Lerp(giro, quiere, 1f - Mathf.Exp(-(isStunned ? 5f : 12f) * Time.deltaTime));
        if (quiere == 0f && Mathf.Abs(giro) < 0.5f) giro = 0f;
        transform.rotation = Quaternion.Euler(0f, 0f, giro * dir);
    }

    void FixedUpdate()
    {
        if (muerto) return;
        if (Dormido()) { rb.linearVelocity = Vector2.zero; return; }
        if (giroCd > 0f) giroCd -= Time.fixedDeltaTime;
        if (flipCd > 0f) flipCd -= Time.fixedDeltaTime;

        if (isStunned) { Nadar(Vector2.down * 0.5f, 3f); return; }   // se hunde despacio
        if (isRecovering || Asustado) { Nadar(Vector2.zero, 12f); return; }
        if (atacando) { Nadar(empuje, 60f); return; }
        if (atento) { EncararConCalma(); Nadar(Perseguir(), 14f); return; }
        if (Time.time < buscarHasta) { Nadar(Vector2.zero, 8f); return; }
        Nadar(Tranquilo(), 5f);
    }

    // ---- moverse ----

    // Va tomando la velocidad de a poco y no se mete en lo solido (piso, paredes, bordes del mar).
    void Nadar(Vector2 quiere, float cambio)
    {
        vel = Vector2.MoveTowards(vel, quiere + Separarse(), cambio * Time.fixedDeltaTime);
        if (vel.x != 0f && HayAlgo(new Vector2(Mathf.Sign(vel.x), 0f))) vel.x = 0f;
        if (vel.y != 0f && HayAlgo(new Vector2(0f, Mathf.Sign(vel.y)))) vel.y = 0f;
        rb.linearVelocity = vel;
    }

    bool HayAlgo(Vector2 hacia)
    {
        Bounds b = col.bounds;
        float largo = (hacia.x != 0f ? b.extents.x : b.extents.y) + wallCheckMargin + 0.05f;
        return Physics2D.Raycast(b.center, hacia, largo, groundLayer).collider != null;
    }

    // Dos que persiguen a Obby no quedan uno encima del otro.
    Vector2 Separarse()
    {
        if (!atento || atacando) return Vector2.zero;
        Vector2 suma = Vector2.zero, yo = col.bounds.center;
        foreach (var otro in todos)
        {
            if (otro == this || otro == null || otro.Muerto || !otro.isActiveAndEnabled) continue;
            Vector2 d = yo - (Vector2)otro.Cuerpo.bounds.center;
            float lejos = d.magnitude;
            if (lejos > 1.6f) continue;
            if (lejos < 0.05f) d = new Vector2(0f, fase > 3f ? 1f : -1f);
            suma += d.normalized * (1.6f - lejos) * 1.5f;
        }
        return suma;
    }

    Vector2 Perseguir()
    {
        Vector2 a = (Vector2)player.position - (Vector2)col.bounds.center;
        float dx = Mathf.Abs(a.x), lado = Mathf.Sign(a.x), quiereX;
        if (ataque == Forma.Disparo)
            quiereX = dx > distanciaComoda.y ? chaseSpeed * lado : dx < distanciaComoda.x ? -chaseSpeed * 0.8f * lado : 0f;
        else   // se frena justo a la distancia de pegar
            quiereX = Mathf.Clamp((dx - attackRange * 0.8f) * 4f, -1.5f, chaseSpeed) * lado;
        float quiereY = Mathf.Clamp(a.y * 3f, -chaseSpeed * 0.8f, chaseSpeed * 0.8f);
        return Vector2.ClampMagnitude(new Vector2(quiereX, quiereY), chaseSpeed);
    }

    // Va y viene alrededor de donde lo pusieron, meciendose. Si la persecucion lo llevo lejos, vuelve.
    Vector2 Tranquilo()
    {
        Vector2 a = (Vector2)posInicial - rb.position;
        if (volviendo) volviendo = a.sqrMagnitude > 0.3f;
        else if (Mathf.Abs(a.x) > patrullaDistancia + 2f || Mathf.Abs(a.y) > 1.5f) volviendo = true;
        if (volviendo)
        {
            MirarPara(a.x);
            return Vector2.ClampMagnitude(a * 2f, chaseSpeed * 0.7f);
        }
        float mecer = Mathf.Sin(Time.time * 1.4f + fase) * 0.25f + a.y * 0.8f;
        if (patrullaDistancia <= 0f) { DescansoFijo(); return new Vector2(0f, mecer * 0.4f); }
        if (Descansar()) return Vector2.zero;
        bool pasado = -a.x * dir > patrullaDistancia;
        if (flipCd <= 0f && (pasado || HayAlgo(new Vector2(dir, 0f)))) { Flip(); flipCd = 0.6f; }
        return new Vector2(dir * patrolSpeed, mecer);
    }

    void MirarPara(float x)
    {
        if (Mathf.Abs(x) < 0.3f || flipCd > 0f) return;
        int d = x > 0f ? 1 : -1;
        if (d != dir) { Flip(); flipCd = 0.3f; }
    }

    // ---- atacar ----

    // Lo tiene a la altura y a la distancia de su ataque.
    bool ATiro()
    {
        if (!CanSeePlayer()) return false;
        Vector2 a = (Vector2)player.position - (Vector2)col.bounds.center;
        if (ataque == Forma.Disparo) return Mathf.Abs(a.y) < 1.8f && Mathf.Abs(a.x) > 1f && InRange(detectRange);
        return Mathf.Abs(a.x) <= attackRange && Mathf.Abs(a.y) <= alcance.y * 0.7f;
    }

    IEnumerator AtaqueRoutine()
    {
        atacando = true;
        FacePlayer();
        int cuantos = Tiene(attack) ? attack.frames.Length : 0;
        int primero = cuadrosQuePegan != null && cuadrosQuePegan.Length > 0 ? cuadrosQuePegan[0] : 0;
        current = null;
        for (int i = 0; i < cuantos; i++)
        {
            sr.sprite = attack.frames[i];
            bool pega = System.Array.IndexOf(cuadrosQuePegan, i) >= 0;
            if (pega) Pegar();
            // toma impulso para atras; al pegar se tira para adelante, y despues se frena
            empuje = i < primero ? new Vector2(-dir * 0.6f, 0f)
                   : pega ? new Vector2(dir * embestida, 0f) : Vector2.zero;
            float dura = tiempos != null && i < tiempos.Length ? tiempos[i] : 0.1f;
            for (float t = 0f; t < dura; t += Time.deltaTime)
            {
                sr.color = i < primero ? Color.Lerp(colorBase, attackWarnColor, Mathf.PingPong(Time.time * 14f, 1f)) : colorBase;
                yield return null;
            }
            // la embestida lo acerca: mira otra vez al terminar el cuadro del golpe
            if (pega && ataque != Forma.Disparo) Lastimar();
        }
        cd = attackCooldown;
        CortarAtaque();
    }

    void Pegar()
    {
        if (ataque == Forma.Disparo) { Tirar(); return; }
        Sonidos.PlayAtaque(attackSound, ataque == Forma.UnoDos ? "jefe_pina" : "jefe_espadazo", transform.position);
        Lastimar();
    }

    void Lastimar()
    {
        if (player == null || playerHealth == null) return;
        Vector2 a = (Vector2)player.position - (Vector2)col.bounds.center;
        float adelante = a.x * dir;
        if (adelante < -0.4f || adelante > alcance.x || Mathf.Abs(a.y) > alcance.y) return;
        if (playerHealth.Hurt(transform.position) && ataque == Forma.UnoDos)
            Sonidos.PlayEn(null, "pina_impacto", player.position);
    }

    void Tirar()
    {
        Sonidos.PlayAtaque(attackSound, "taladro_fuego", transform.position);
        if (projectilePrefab == null) return;
        Vector3 boca = transform.TransformPoint(bocaDelArma);
        var go = Instantiate(projectilePrefab, boca, Quaternion.identity);
        var bala = go.GetComponent<EnemyProjectile>();
        if (bala == null) return;
        // para el lado que mira aunque Obby se le haya pasado para atras mientras apuntaba
        Vector2 a = player != null ? (Vector2)(player.position - boca) : new Vector2(dir, 0f);
        a.x = Mathf.Max(a.x * dir, 1f) * dir;
        a.y = Mathf.Clamp(a.y, -Mathf.Abs(a.x) * 0.6f, Mathf.Abs(a.x) * 0.6f);
        bala.Launch(a);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 casa = Application.isPlaying ? posInicial : transform.position;
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        Gizmos.DrawLine(casa + Vector3.left * patrullaDistancia, casa + Vector3.right * patrullaDistancia);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, detectRange);
    }
}
