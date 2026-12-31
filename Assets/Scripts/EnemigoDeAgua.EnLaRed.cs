using UnityEngine;

// Parte de EnemigoDeAgua: ATRAPADO EN LA RED DE OBBY.
// - Suelto adentro de la red: se hunde despacio, forcejea y a los segundos la rompe.
// - Obby lo agarra (Agarrar) y lo lleva como una bolsa (Llevar) por unos segundos: forcejea cada vez mas y, si no lo tira
//   antes, rompe la red y se escapa solo.
// - Obby lo tira (Lanzar): sale dando vueltas, y al enemigo que choca lo deja aturdido. Contra una pared rebota, y las algas las rompe.
//   Cuando pierde fuerza sigue en la red lo que le quedaba, y Obby lo puede volver a agarrar.
public partial class EnemigoDeAgua
{
    const float MinimoEnLaRed = 1.5f;   // despues de tirarlo le quedan por lo menos estos segundos adentro
    const float Freno = 1.6f;           // cuanto lo frena el agua
    const float SinFuerza = 2.5f;       // mas despacio que esto ya no va tirado

    RedCerrada red;         // != null: atrapado en la red de Obby
    float redHasta;
    float leQueda;          // segundos de red que le quedaban cuando Obby lo agarro
    float seEscapaEn;       // llevado: cuando la rompe (no se renueva si lo tira y lo vuelve a agarrar)
    float redAlto;
    bool llevado, tirado;
    float sentido = 1f;     // tirado: para que lado da vueltas
    RedDePesca armaRed;

    /// <summary>Los que estan ahora en una red.</summary>
    public static readonly System.Collections.Generic.List<EnemigoDeAgua> Atrapados = new();
    readonly RaycastHit2D[] choca = new RaycastHit2D[1];

    /// <summary>Lo encierra la red de Obby por unos segundos. Devuelve false si ya estaba en una (o muerto).</summary>
    public bool Atrapar(RedDePesca arma)
    {
        if (muerto || red != null || !gameObject.activeInHierarchy) return false;
        redAlto = Mathf.Clamp(sr.bounds.size.y * 1.08f, 1.5f, 3.2f);
        Stun(arma.segundosAtrapado);   // no se mueve ni ataca, y se hunde despacio
        red = RedCerrada.Envolver(sr, col.bounds.center, arma.cerrada, redAlto, hitFX != null ? hitFX.NormalMaterial : null);
        redHasta = Time.time + arma.segundosAtrapado;
        armaRed = arma;
        seEscapaEn = 0f;
        Atrapados.Add(this);
        Sonidos.PlayEn(arma.atrapa, "red_atrapa", transform.position, Sonidos.EnPantalla);
        return true;
    }

    // Forcejea cada vez mas fuerte hasta que la rompe. Un ratito despues ya puede pegar de nuevo.
    void EnLaRed()
    {
        if (red == null) return;
        if (tirado) { red.Forcejeo = 0f; return; }
        if (llevado)
        {
            float falta = seEscapaEn - Time.time;
            red.Forcejeo = Mathf.Max(0.35f, 1.3f - falta * 0.5f);   // los ultimos dos segundos se sacude fuerte: avisa
            if (falta <= 0f) Escaparse();
            return;
        }
        red.Forcejeo = Mathf.Clamp01(1f - (redHasta - Time.time) / 2f);
        if (isStunned) return;
        red.Romper(armaRed != null ? armaRed.seRompe : null);
        red = null;
        Atrapados.Remove(this);
        cd = Mathf.Max(cd, 0.6f);
    }

    // Se le acabo el tiempo a Obby: rompe la red en su mano. Queda mareado un instante y vuelve a pelear.
    void Escaparse()
    {
        red.Romper(armaRed != null ? armaRed.seRompe : null);
        red = null;
        Atrapados.Remove(this);
        llevado = false;
        giro = 0f;
        transform.rotation = Quaternion.identity;
        cd = Mathf.Max(cd, 1.2f);
        Stun(0.5f);
    }

    void SacarRed()
    {
        if (red != null) red.Quitar();
        red = null;
        Atrapados.Remove(this);
        llevado = tirado = false;
    }

    protected override void AlMorir() { SacarRed(); }
    void OnDisable() { Atrapados.Remove(this); }

    // ---- lo agarra Obby ----

    /// <summary>Esta en la red, suelto: Obby lo puede agarrar.</summary>
    public bool SePuedeAgarrar => red != null && !muerto && isStunned && !llevado && !tirado;
    /// <summary>Lo esta llevando Obby.</summary>
    public bool Llevado => llevado && red != null && !muerto;
    /// <summary>El medio del cuerpo (y de la red).</summary>
    public Vector2 Medio => transform.TransformPoint(col.offset);
    /// <summary>Alto de la red que lo envuelve, en unidades.</summary>
    public float AltoDeLaRed => redAlto;

    /// <summary>Obby lo agarra: hasta que lo tire o lo suelte la red no se rompe.</summary>
    public void Agarrar()
    {
        if (!SePuedeAgarrar) return;
        leQueda = Mathf.Max(redHasta - Time.time, MinimoEnLaRed);
        float tope = armaRed != null ? armaRed.segundosLlevandolo : 5f;
        seEscapaEn = seEscapaEn <= 0f ? Time.time + tope : Mathf.Max(seEscapaEn, Time.time + MinimoEnLaRed);
        StopAllCoroutines();   // el reloj del aturdido se para (sigue aturdido)
        CortarAtaque();
        llevado = true;
        vel = Vector2.zero;
        rb.linearVelocity = Vector2.zero;
    }

    /// <summary>Lo pone en ese lugar, con el nudo de la red girado esos grados. Lo llama Obby en cada cuadro.</summary>
    public void Llevar(Vector2 medio, float grados, int orden)
    {
        if (!Llevado) return;
        Vector3 corrido = transform.TransformVector(col.offset);
        transform.position = new Vector3(medio.x - corrido.x, medio.y - corrido.y, transform.position.z);
        red.Llevada = grados;
        red.OrdenLlevada = orden;
    }

    /// <summary>Lo suelta sin tirarlo: sigue en la red lo que le quedaba.</summary>
    public void Soltar() { if (llevado) SigueEnLaRed(); }

    /// <summary>Lo tira con esa velocidad.</summary>
    public void Lanzar(Vector2 velocidad)
    {
        if (!Llevado) return;
        llevado = false;
        tirado = true;
        vel = velocidad;
        sentido = velocidad.x > 0f ? -1f : 1f;
        giro = red.Llevada.GetValueOrDefault() * sentido;   // arranca girado como venia en la mano
        red.Llevada = null;
    }

    void SigueEnLaRed()
    {
        if (tirado) giro = Mathf.DeltaAngle(0f, transform.eulerAngles.z) * dir;   // venia dando vueltas: se endereza por el camino corto
        llevado = tirado = false;
        if (red != null) red.Llevada = null;
        redHasta = Time.time + leQueda;
        Stun(leQueda);
    }

    // ---- va por el agua ----

    bool LlevadoOTirado()
    {
        if (llevado) { rb.linearVelocity = Vector2.zero; return true; }
        if (!tirado) return false;

        float dt = Time.fixedDeltaTime, radio = redAlto * 0.4f;
        vel *= Mathf.Exp(-Freno * dt);
        Vector2 yo = Medio;

        // pared, piso o borde del mar: rebota
        var filtro = new ContactFilter2D { useTriggers = false };
        filtro.SetLayerMask(groundLayer);
        bool toca = Physics2D.CircleCast(yo, radio, vel.normalized, filtro, choca, vel.magnitude * dt + 0.02f) > 0;
        var algas = toca ? choca[0].collider.GetComponent<Algas>() : null;
        if (algas != null)   // las rompe y sigue de largo, mas despacio
        {
            algas.Romper();
            vel *= 0.6f;
        }
        else if (toca && Vector2.Dot(vel, choca[0].normal) < 0f)
        {
            vel = Vector2.Reflect(vel, choca[0].normal) * 0.5f;
            Sonidos.PlayEn(null, "roca_encaja", yo, Sonidos.EnPantalla, 0.6f);
        }

        if (ChocarEnemigos(yo, radio)) vel *= -0.3f;   // rebota contra el que le pego
        rb.linearVelocity = vel;
        if (vel.sqrMagnitude < SinFuerza * SinFuerza) SigueEnLaRed();
        return true;
    }

    // Aturde a todos los que toca. Los que ya estan en una red no cuentan.
    bool ChocarEnemigos(Vector2 yo, float radio)
    {
        bool pego = false;
        foreach (var otro in todos)
        {
            if (otro == this || otro == null || otro.Muerto || !otro.isActiveAndEnabled) continue;
            var delAgua = otro as EnemigoDeAgua;
            if (delAgua != null && delAgua.red != null) continue;
            Bounds b = otro.Cuerpo.bounds;
            Vector2 cerca = new Vector2(Mathf.Clamp(yo.x, b.min.x, b.max.x), Mathf.Clamp(yo.y, b.min.y, b.max.y));
            if ((cerca - yo).sqrMagnitude > radio * radio) continue;
            if (Vector2.Dot(vel, (Vector2)b.center - yo) <= 0f) continue;   // ya le pego y se esta alejando
            otro.HitByRock(yo);
            if (delAgua != null) delAgua.vel = vel.normalized * 5f;   // sale empujado
            pego = true;
        }
        if (pego) Sonidos.PlayEn(armaRed != null ? armaRed.golpe : null, "pina_impacto", yo, Sonidos.EnPantalla);
        return pego;
    }
}
