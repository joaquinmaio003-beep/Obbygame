using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Vidas + checkpoints de Obby (estilo Mario).
/// - Un GOLPE (enemigo, bala, pincho) -> pierde una vida pero sigue donde esta, con
///   una breve invulnerabilidad. Caerse al vacio -> vuelve al checkpoint.
/// - Los checkpoints se activan con solo tocarlos (ver Checkpoint.cs).
/// - Al perder las 3 vidas -> muere y el nivel ARRANCA DE NUEVO desde el principio.
///   Volver al checkpoint es solo al caerse, y ahi se reinicia TODO el nivel (enemigos, pinchos,
///   plataformas, rocas...): solo Obby queda en el checkpoint.
///   En los niveles de agua (no hay pozos) al perder las 3 vidas vuelve a la ultima ancla que toco.
///   Ademas cada seccion del juego aguanta una cantidad escondida de muertes (ver VidasDeSeccion).
///   En el dash es invulnerable.
/// Va en el mismo GameObject que el PlayerController2D.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerRespawn : MonoBehaviour
{
    [Header("Vidas")]
    public int maxLives = 3;
    [Tooltip("Segundos invulnerable tras recibir un golpe.")]
    public float invulnDuration = 1.2f;

    [Header("Checkpoint")]
    [Tooltip("Punto inicial. Si queda vacio usa la posicion de arranque.")]
    public Transform startPoint;
    [Tooltip("Altura minima: si cae mas abajo que esto, vuelve al checkpoint.")]
    public float killY = -20f;



    [Header("Game over")]
    [Tooltip("Segundos que se queda muerto (con la anim congelada) antes del fade.")]
    public float deathDelay = 0.8f;
    [Tooltip("Duracion del fundido a negro / y de vuelta.")]
    public float fadeDuration = 0.5f;
    [Tooltip("Segundos que se ve el cartel de GAME OVER (cuando gasto todas las vidas de la seccion).")]
    public float gameOverTime = 2.5f;

    [Header("Sonido")]
    [Tooltip("Al recibir un golpe (perder una vida).")]
    public AudioClip hurtSound;   // golpe.ogg
    [Tooltip("Al morir (perder la ultima vida).")]
    public AudioClip deathSound;
    [Tooltip("Gravedad del cuerpo al morir (para que caiga al piso en vez de quedar flotando).")]
    public float deadGravity = 4f;

    int lives;
    Vector3 checkpoint;
    int checkpointOrder = int.MinValue; // para no retroceder a un checkpoint viejo
    Rigidbody2D rb;
    PlayerController2D controller;
    PlayerAnimator anim;
    CameraFollow2D cam;
    bool dying;
    bool invulnerable;
    bool invulPorEnemigo;   // el ratito a salvo vino de un golpe de enemigo (un pincho lo atraviesa)
    bool festejando;      // llego a la meta: ya nada lo lastima ni lo manda al checkpoint
    Coroutine invulnCo;   // el parpadeo en curso (uno solo a la vez)
    static readonly WaitForSeconds s_parpadeo = new WaitForSeconds(0.08f);

    public int Lives => lives;

    /// <summary>Las vidas del Obby del nivel (null si no hay).</summary>
    public static PlayerRespawn Actual
    {
        get { var obby = PlayerController2D.Actual; return obby != null ? obby.GetComponent<PlayerRespawn>() : null; }
    }

    static bool s_reinicio;
    /// <summary>El nivel se cargo de nuevo porque Obby perdio todas las vidas (no porque llego del anterior).</summary>
    public bool VieneDeMorir { get; private set; }

    /// <summary>Se esta muriendo (perdio la ultima vida): los enemigos lo dejan de atacar.</summary>
    public bool EstaMuerto => dying && lives <= 0;

    /// <summary>True si 'algo' es Obby muerto (para que los enemigos no le sigan pegando al cuerpo).</summary>
    public static bool ObbyMuerto(Component algo)
    {
        if (algo == null) return false;
        var r = algo.GetComponentInParent<PlayerRespawn>();
        return r != null && r.EstaMuerto;
    }

    void Awake()
    {
        VieneDeMorir = s_reinicio;
        s_reinicio = false;
        rb = GetComponent<Rigidbody2D>();
        controller = GetComponent<PlayerController2D>();
        anim = GetComponent<PlayerAnimator>();
        checkpoint = startPoint != null ? startPoint.position : transform.position;
        lives = maxLives;
        cam = CameraFollow2D.Principal;
    }

    void Start() { MuertesDeObby.Preparar(controller != null && controller.Nadando); }   // en Start: ahi ya se sabe si es un nivel de agua

    void Update()
    {
        // un pozo mata SIEMPRE, aunque este invulnerable por un golpe recien recibido
        // (antes te dejaba ~1 segundo cayendo fuera de pantalla antes de reaparecer)
        if (!dying && !festejando && transform.position.y < killY)
            Respawn();
    }

    /// <summary>
    /// Llego a la meta: desde aca nada lo lastima (enemigos, balas, pinchos, pozos) mientras festeja
    /// y carga el nivel. Antes le seguian pegando y, si perdia la ultima vida ahi, se pisaban el
    /// reinicio del nivel y el cambio de nivel. Devuelve false si ya se estaba muriendo.
    /// </summary>
    public bool EmpezarFestejo()
    {
        if (dying) return false;
        festejando = true;
        CortarInvuln();   // si estaba titilando por un golpe, que festeje entero
        return true;
    }

    /// <summary>Actualiza el respawn solo si el checkpoint es mas avanzado (no retrocede).</summary>
    public void SetCheckpoint(Vector3 pos, int order)
    {
        if (order <= checkpointOrder) return; // checkpoint viejo -> no piso el progreso
        checkpointOrder = order;
        checkpoint = pos;
    }

    /// <summary>Golpe sin fuente: empuja hacia atras del facing.</summary>
    public void Hurt() { Hurt(transform.position); }

    /// <summary>Golpe de enemigo/bala: pierde una vida y vuelve al ultimo checkpoint.</summary>
    /// <summary>Golpe de enemigo, bala o pincho: pierde una vida pero SIGUE donde esta.</summary>
    /// Devuelve true si el golpe le saco una vida (false si lo esquivo: invulnerable, dash...).
    /// Agarrado por las algas no le pega nadie mas: ya le sacan una vida ellas.
    /// 'como' = con que animacion muere si era la ultima vida.
    public bool Hurt(Vector2 fromPos, Muerte como = Muerte.Normal) { conQueMurio = null; return !Algas.LoTienen && Golpe(false, como); }

    /// <summary>
    /// Golpe de pincho (fijo o que cae). Atraviesa el ratito a salvo que deja el golpe de un
    /// ENEMIGO: si un soldado te tira a los pinchos, te pinchan igual (y rebotas) en vez de
    /// quedarte parado encima. Dos enemigos a la vez si te siguen salvando.
    /// </summary>
    /// 'conQue' = el pincho: si lo mata, queda clavado en ese.
    public bool HurtPincho(Vector2 fromPos, Muerte como = Muerte.Pincho, Transform conQue = null) { conQueMurio = conQue; return Golpe(true, como); }

    Transform conQueMurio;

    bool Golpe(bool esPincho, Muerte como)
    {
        if (dying || festejando) return false;
        if (invulnerable && !(esPincho && invulPorEnemigo)) return false;
        if (controller != null && controller.IsDashInvulnerable) return false; // en el dash (y un instante despues) esquiva todo

        LoseLife(false, como);   // un golpe NO te manda al checkpoint
        invulPorEnemigo = !esPincho;   // despues de un pincho no lo atraviesa nada
        return true;
    }

    /// <summary>
    /// Muerte directa, tenga las vidas que tenga: muere y el nivel entero arranca de nuevo.
    /// Lo usa la persecucion de la sierra cuando lo agarra.
    /// </summary>
    public void Morir(Muerte como = Muerte.Normal)
    {
        if (dying || festejando) return;
        lives = 0;
        EmpezarMuerte(como);
    }

    /// <summary>Caida al vacio: pierde una vida y vuelve al checkpoint (no podes quedarte en el pozo).</summary>
    public void Respawn()
    {
        if (dying || festejando) return;   // la invulnerabilidad del golpe no salva de un pozo
        LoseLife(true, Muerte.Normal);
    }

    void LoseLife(bool teleport, Muerte como)
    {
        lives--;
        if (lives <= 0)
        {
            EmpezarMuerte(como); // sin vidas -> muere y vuelve al checkpoint
            return;
        }
        if (anim != null) anim.DamageFlash(); // parpadeo rojo

        // todavia le quedan vidas
        if (cam != null) cam.Shake();
        Sonidos.Play(hurtSound, "obby_golpe");   // vacio = el de fabrica

        if (teleport) StartCoroutine(TeleportRoutine()); // se cayo al vacio
        else EmpezarInvuln();                            // golpe: sigue donde esta
    }

    // Abajo del agua siempre muere como un globo, salvo que lo maten las algas o lo aplaste una roca (o el moai). Con animacion propia no se pone rojo: taparia el dibujo.
    void EmpezarMuerte(Muerte como)
    {
        if (controller != null && controller.Nadando && como != Muerte.Algas && como != Muerte.Chato && como != Muerte.Comido) como = Muerte.Globo;
        if (como != Muerte.Comido && !MuertesDeObby.Tiene(como)) como = Muerte.Normal;
        if (anim != null && como == Muerte.Normal) anim.DamageFlash();
        StartCoroutine(DeathRoutine(como));
    }

    // Caida al vacio: reaparece en el checkpoint + invulnerable un rato.
    // Repone el tramo (plataformas y piedras) para que siempre sea superable.
    IEnumerator TeleportRoutine()
    {
        dying = true;
        VolverAlCheckpoint();
        dying = false;
        EmpezarInvuln();
        yield break;
    }

    // Invulnerable un rato, TITILANDO todo ese tiempo: asi se ve hasta cuando esta a salvo.
    // (antes solo parpadeaba rojo medio segundo y la invulnerabilidad duraba mas del doble)
    IEnumerator InvulnRoutine()
    {
        invulnerable = true;
        bool visible = true;
        for (float t = 0f; t < invulnDuration; t += 0.08f)
        {
            visible = !visible;
            if (anim != null) anim.SetVisible(visible);
            yield return s_parpadeo;
        }
        if (anim != null) anim.SetVisible(true);
        invulnerable = false;
        invulnCo = null;
    }

    void EmpezarInvuln()
    {
        CortarInvuln();
        invulnCo = StartCoroutine(InvulnRoutine());
    }

    // Corta un parpadeo en curso y deja a Obby visible.
    void CortarInvuln()
    {
        if (invulnCo != null) { StopCoroutine(invulnCo); invulnCo = null; }
        invulnerable = false;
        invulPorEnemigo = false;
        if (anim != null) anim.SetVisible(true);
    }

    // Perdio las 3 vidas: muere, fundido a negro y el nivel ARRANCA DE NUEVO desde el principio
    // (todo como al entrar: enemigos, rocas, checkpoints). Volver al ultimo checkpoint es solo
    // cuando se cae a un pozo teniendo vidas de sobra.
    IEnumerator DeathRoutine(Muerte como)
    {
        dying = true;
        if (AudioManager.Instance != null) AudioManager.Instance.StopMusic(0.7f);   // al volver arranca de cero (la del jefe, recien al pelear)
        CortarInvuln();   // si estaba titilando, que la muerte se vea entera
        rb.linearVelocity = Vector2.zero;
        if (controller != null) controller.enabled = false;
        // la gravedad de Obby la pone su control (que se acaba de apagar): sin esto el cuerpo
        // quedaba flotando donde murio. Ahora cae al piso.
        rb.gravityScale = deadGravity;
        // el cuerpo solo cae derecho: nada lo empuja ni lo hace deslizar para los costados
        var trabasVivo = rb.constraints;
        rb.constraints = trabasVivo | RigidbodyConstraints2D.FreezePositionX;
        if (anim != null && como == Muerte.Normal) anim.PlayDeath();
        if (cam != null) { cam.Shake(0.4f, 0.25f); cam.Acercar(); } // temblor mas fuerte y se acerca
        if (como == Muerte.Normal)
        {
            if (deathSound != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(deathSound);
            yield return new WaitForSeconds(deathDelay); // se queda muerto un rato (anim congelada)
        }
        else if (como == Muerte.Comido)   // se lo trago el pez (nivel 11): no queda nada que mostrar
        {
            if (anim != null) anim.SetVisible(false);
            rb.simulated = false;
            yield return new WaitForSeconds(1.2f);
        }
        else yield return MuertesDeObby.Mostrar(como, anim, rb, conQueMurio);

        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeOut(fadeDuration);

        // cada muerte completa gasta una de las vidas escondidas de la seccion; si era la ultima,
        // GAME OVER y vuelve al primer nivel de esa seccion (como si llegara por primera vez)
        string deNuevo = VidasDeSeccion.GastarUna(SceneManager.GetActiveScene().name);
        if (deNuevo != null && Application.CanStreamedLevelBeLoaded(deNuevo))
        {
            var hud = FindAnyObjectByType<HUD>();   // de ahi sale la letra del juego
            if (ScreenFader.Instance != null)
                yield return ScreenFader.Instance.GameOver(hud != null && hud.livesText != null ? hud.livesText.font : null, gameOverTime);
            SceneManager.LoadScene(deNuevo);
            yield break;
        }

        // abajo del agua no hay pozos: si ya toco un ancla, muere y vuelve a ella con las vidas llenas
        // (si no, el checkpoint no serviria para nada en esos niveles)
        bool vuelveAlAncla = controller != null && controller.Nadando && checkpointOrder != int.MinValue;

        // reinicia el nivel entero; el ScreenFader hace solo el fundido de vuelta al cargar
        int nivel = SceneManager.GetActiveScene().buildIndex;
        if (nivel >= 0 && !vuelveAlAncla)
        {
            s_reinicio = true;
            SceneManager.LoadScene(nivel);
            yield break;
        }

        // la escena no esta en la lista de escenas (no se puede recargar): por las dudas,
        // revive en el ultimo checkpoint con las vidas llenas, como antes
        if (!vuelveAlAncla) Debug.LogWarning("PlayerRespawn: la escena no esta en File > Build Profiles > Scene List; no se puede reiniciar el nivel.");
        lives = maxLives;
        rb.simulated = true;
        rb.gravityScale = 0f;   // la gravedad vuelve a manejarla el control
        rb.constraints = trabasVivo;
        if (controller != null) controller.enabled = true;
        if (anim != null) anim.Revive();
        if (cam != null) cam.SoltarZoom();
        VolverAlCheckpoint();

        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeIn(fadeDuration);

        var musica = FindFirstObjectByType<SceneMusic>();
        if (musica != null) musica.Arrancar();

        dying = false;
        EmpezarInvuln();
    }

    // Deja a Obby en el ultimo checkpoint y REINICIA TODO el nivel: queda como al empezar
    // (enemigos, pinchos, plataformas, rocas, piedras, persecucion). Solo Obby no vuelve al principio.
    void VolverAlCheckpoint()
    {
        rb.linearVelocity = Vector2.zero;
        transform.position = checkpoint;

        if (controller != null) controller.MirarHacia(1);   // mira para adelante. Lo da vuelta el control: si se cambia solo el dibujo, despues no gira
        if (cam != null) cam.SnapToTarget();

        BreakablePlatform.ResetAll();  // plataformas rotas vuelven a estar
        RockPile.ResetAll();           // montones de piedras repuestos
        Destructible.ResetAll();       // lo que rompio la sierra (la roca grande incluida)
        PushableBox.ResetAll();        // rocas empujables en su lugar (si no, podias quedar trabado)
        Emboscada.ResetAll();          // los enemigos de las emboscadas desaparecen y las zonas se rearman
        FallingSpike.ResetAll();       // los pinchos que cayeron vuelven a colgar
        EnemigoBase.ResetAll();        // soldados (tirador, guerrero, sierra): los muertos reaparecen y todos vuelven a su lugar
        Algas.ResetAll();              // las algas que rompio vuelven a crecer
        foreach (var bala in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None))
            Destroy(bala.gameObject);  // las balas que venian en el aire
        Dinamita.ResetAll();           // las dinamitas tiradas (en el aire o con la mecha prendida)
        Taladro.ResetAll();            // los bloques que rompieron los taladros vuelven y ellos se esconden de nuevo
        TaladroRuta.ResetAll();        // los taladros horizontales vuelven a su lugar a esperar
        PersecucionSierra.ResetAll();  // la persecucion de los arboles se rearma (al final: vuelve a esconder su sierra)
        Valija.ResetAll();             // las valijas del tren vuelven a su lugar
        CinematicaTren.ResetAll();     // la salida de la cueva del nivel 8 arranca de nuevo (despues de reponer los bloques)

        // todo lo que se movio de lugar queda con su collider ya en el lugar nuevo (si no, el
        // primer paso de fisica lo calculaba con el lugar viejo y pegaba un salto)
        Physics2D.SyncTransforms();
    }
}
