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
public partial class EnemigoDeAgua : EnemigoDePelea
{
    public enum Forma { Estocada, UnoDos, Disparo }

    public EnemigoDeAgua()
    {
        attackWarnColor = new Color(1f, 0.55f, 0.55f, 1f);
        detectRange = 8f;
        attackRange = 1.9f;
        attackCooldown = 1.4f;
        patrolSpeed = 1.3f;
        chaseSpeed = 3.4f;
    }

    [Header("Como ataca")]
    public Forma ataque = Forma.Estocada;
    [Tooltip("Segundos que dura cada cuadro del ataque.")]
    public float[] tiempos;
    [Tooltip("En que cuadros del ataque pega (o sale el tiro). El primero es el 0.")]
    public int[] cuadrosQuePegan = { 3 };
    [Tooltip("Hasta donde llega el golpe, de costado y para arriba o abajo.")]
    public Vector2 alcance = new Vector2(2.1f, 0.9f);
    [Tooltip("Velocidad con la que se tira para adelante al pegar.")]
    public float embestida = 5f;

    [Header("Nado")]
    [Tooltip("Nadando tranquilo. Vacio = usa Walk.")]
    public Anim patrulla;
    [Tooltip("Cuando te pierde de vista. Vacio = vuelve a lo suyo.")]
    public Anim busca;
    [Tooltip("Cuanto se aleja para cada lado de donde lo pusiste. 0 = se queda ahi.")]
    public float patrullaDistancia = 3f;

    [Header("Cuanto ocupa (para no meterse en las piedras)")]
    [Tooltip("Desde el medio del cuerpo, cuanto lugar deja a los costados (la cola y el arma sobresalen mucho del cuerpo).")]
    public float espacioCostado = 1.6f;
    public float espacioArriba = 1f;
    public float espacioAbajo = 1.3f;

    [Header("Solo el que dispara")]
    public GameObject projectilePrefab;
    [Tooltip("Velocidad de la bala solo para este enemigo. 0 = la que trae la bala (la de los soldados).")]
    public float velocidadBala = 0f;
    [Tooltip("De donde sale el tiro, desde el centro del dibujo (la X se da vuelta sola).")]
    public Vector2 bocaDelArma = new Vector2(0.5f, 0.4f);
    [Tooltip("Mas cerca que lo primero se aleja; mas lejos que lo segundo se acerca.")]
    public Vector2 distanciaComoda = new Vector2(4.5f, 6.5f);

    const float TiempoBuscando = 3.5f;
    const float GiroAturdido = 155f;   // aturdido queda panza arriba (el que no tiene dibujo de mareado)

    Vector2 vel;            // hacia donde viene nadando
    Vector2 empuje;         // atacando: lo mueve el golpe
    bool atacando, atento, volviendo;
    float cd, buscarHasta, giro;
    float fase;             // para que no suban y bajen todos juntos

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
        rodeo = 0;
        transform.rotation = Quaternion.identity;
    }

    void Update()
    {
        EnLaRed();
        if (muerto || DormidoUpdate()) return;
        Girar();
        if (cd > 0f) cd -= Time.deltaTime;
        if (SustoUpdate()) return;

        if (Algas.LoTienen) DejarloEnPaz();
        bool libre = !isStunned && !isRecovering;
        bool antes = atento;
        bool seAcuerda = SeAcuerda(InRange(detectRange) && CanSeePlayer(), Time.deltaTime);
        atento = libre && seAcuerda;
        Alerta(atento);
        if (atento || !libre) { CortarDescanso(); buscarHasta = 0f; }
        else if (antes && Tiene(busca)) buscarHasta = Time.time + TiempoBuscando;   // lo acaba de perder

        if (atento && !atacando && cd <= 0f && ATiro()) StartCoroutine(AtaqueRoutine());
        if (atacando) return;   // el ataque maneja sus cuadros

        Anim quiere = !libre ? (isStunned && Tiene(AnimStun) ? AnimStun : idle)
                    : atento ? (vel.sqrMagnitude > 0.35f ? walk : idle)
                    : Time.time < buscarHasta ? busca
                    : vel.sqrMagnitude < 0.05f ? AnimQuieto
                    : volviendo || !Tiene(patrulla) ? walk : patrulla;
        SetAnimIfChanged(quiere);
        Advance();
    }

    // Lo agarraron las algas: se olvida de el en el momento y corta el golpe que venia. Se queda buscandolo.
    void DejarloEnPaz()
    {
        recuerdo = 0f;
        if (!atacando) return;
        StopAllCoroutines();
        CortarAtaque();
        cd = attackCooldown;
    }

    // Aturdido se mece (si no tiene dibujo de mareado, queda panza arriba); al volver se endereza.
    void Girar()
    {
        if (tirado)   // dando vueltas por el agua
        {
            giro += 520f * Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, giro * sentido);
            return;
        }
        float quiere = red != null ? Mathf.Sin(Time.time * 22f) * 9f * red.Forcejeo   // en la red queda derecho y se sacude
                     : isStunned ? (Tiene(AnimStun) ? Mathf.Sin(Time.time * 2.2f) * 5f   // mareado: se mece
                                             : GiroAturdido + Mathf.Sin(Time.time * 3f) * 8f) : 0f;
        if (Mathf.Approximately(giro, quiere)) return;
        giro = Mathf.Lerp(giro, quiere, 1f - Mathf.Exp(-(isStunned ? 5f : 12f) * Time.deltaTime));
        if (quiere == 0f && Mathf.Abs(giro) < 0.5f) giro = 0f;
        transform.rotation = Quaternion.Euler(0f, 0f, giro * dir);
    }

    void FixedUpdate()
    {
        if (muerto) return;
        if (LlevadoOTirado()) return;   // lo tiene Obby, o va por el agua
        if (Dormido()) { rb.linearVelocity = Vector2.zero; return; }
        if (giroCd > 0f) giroCd -= Time.fixedDeltaTime;
        if (flipCd > 0f) flipCd -= Time.fixedDeltaTime;

        if (isStunned) { Nadar(Vector2.down * 0.5f, 3f); return; }   // se hunde despacio
        if (isRecovering || Asustado) { Nadar(Vector2.zero, 12f); return; }
        if (atacando) { Nadar(empuje, 60f); return; }
        if (atento) { EncararConCalma(); Nadar(Perseguir(), 14f, true); return; }
        if (Time.time < buscarHasta) { Nadar(Vector2.zero, 8f); return; }
        Vector2 va = Tranquilo();
        Nadar(va, 5f, volviendo);
    }

    // ---- moverse ----

    // Va tomando la velocidad de a poco y no se mete en lo solido (piso, piedras, bordes del mar): mira con todo lo que
    // ocupa el dibujo, y si quedo muy pegado (al girar o al pegar) se separa solo.
    // 'rodea': si una piedra le corta el paso, la esquiva por arriba o por abajo en vez de quedarse empujando.
    void Nadar(Vector2 quiere, float cambio, bool rodea = false)
    {
        quiere += Separarse();
        float der = Libre(Vector2.right), izq = Libre(Vector2.left), arr = Libre(Vector2.up), aba = Libre(Vector2.down);

        bool tapado = Mathf.Abs(quiere.x) > 0.3f && (quiere.x > 0f ? der : izq) <= 0f;
        if (!rodea || !tapado) { if (Time.time > rodeaHasta) rodeo = 0; }
        else
        {
            if (rodeo == 0) rodeo = Mathf.Abs(quiere.y) > 0.8f ? (int)Mathf.Sign(quiere.y) : arr >= aba ? 1 : -1;
            if ((rodeo > 0 ? arr : aba) <= 0f) rodeo = -rodeo;   // por ahi tampoco: prueba para el otro lado
            rodeaHasta = Time.time + 0.4f;
        }
        if (rodea && rodeo != 0) quiere.y = rodeo * chaseSpeed * 0.7f;

        vel = Vector2.MoveTowards(vel, quiere, cambio * Time.fixedDeltaTime);
        if ((vel.x > 0f && der <= 0f) || (vel.x < 0f && izq <= 0f)) vel.x = 0f;
        if ((vel.y > 0f && arr <= 0f) || (vel.y < 0f && aba <= 0f)) vel.y = 0f;

        Vector2 sale = new Vector2(Mathf.Max(0f, -izq) - Mathf.Max(0f, -der), Mathf.Max(0f, -aba) - Mathf.Max(0f, -arr));
        rb.linearVelocity = vel + Vector2.ClampMagnitude(sale * 4f, 2.5f);
    }
    int rodeo;           // 1 = esquivando por arriba, -1 = por abajo
    float rodeaHasta;

    bool HayAlgo(Vector2 hacia) { return Libre(hacia) <= 0f; }

    // Cuanto lugar le sobra para ese lado (negativo = ya esta mas cerca de lo que ocupa). Tres rayos, a lo ancho del dibujo.
    float Libre(Vector2 hacia)
    {
        const float DeSobra = 1f;
        Vector2 medio = col.bounds.center;
        bool costado = hacia.x != 0f;
        float ocupa = costado ? espacioCostado : hacia.y > 0f ? espacioArriba : espacioAbajo;
        float menor = DeSobra;
        for (int i = -1; i <= 1; i++)
        {
            Vector2 desde = medio + (costado ? new Vector2(0f, i > 0 ? espacioArriba * 0.7f : i * espacioAbajo * 0.6f) : new Vector2(i * espacioCostado * 0.65f, 0f));
            int n = Physics2D.Raycast(desde, hacia, GroundFilter(), s_hitBuf, ocupa + DeSobra);
            for (int k = 0; k < n; k++)
            {
                var h = s_hitBuf[k];
                if (h.collider == null || h.distance <= 0.0001f || h.collider.isTrigger) continue;   // 0 = el rayo nacio adentro de la piedra
                menor = Mathf.Min(menor, h.distance - ocupa);
            }
        }
        return menor;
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
        if (velocidadBala > 0f) bala.speed = velocidadBala;   // solo esta bala: la de los soldados no cambia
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
