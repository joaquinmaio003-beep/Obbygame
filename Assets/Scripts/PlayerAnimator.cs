using System.Collections;
using UnityEngine;

/// <summary>
/// Animador por codigo para el pollo. En vez de un Animator Controller de
/// Unity, cicla arrays de sprites sobre el SpriteRenderer. Decide solo el
/// estado de locomocion (idle / caminar / nadar) y ademas maneja animaciones
/// de un solo tiro (atacar, morir, saludar, nave).
///
/// Setup: va en el mismo GameObject que el PlayerController2D + SpriteRenderer.
/// En el Inspector arrastras los frames a cada lista.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public partial class PlayerAnimator : MonoBehaviour
{
    [System.Serializable]
    public class SpriteAnim
    {
        public Sprite[] frames;
        [Tooltip("Cuadros por segundo de esta animacion.")]
        public float fps = 8f;
        [System.NonSerialized] public float[] tiempos;   // si esta, manda sobre fps: segundos de cada cuadro
    }

    [Header("Animaciones (arrastra los frames)")]
    public SpriteAnim idle;      // idle_00, idle_01
    public SpriteAnim walk;      // obby_corre_00..07
    public SpriteAnim fall;      // fall_00  (pose en el aire / caida)
    public SpriteAnim wallslide; // wallslide_00  (deslizando por pared)
    public SpriteAnim push;      // obby_empuja_00..07  (empujando la roca)
    public SpriteAnim attack;   // obby_tira_00..04  (un tiro)
    public SpriteAnim death;    // death_00..03   (un tiro)
    public SpriteAnim wave;     // wave_00..02    (un tiro, secreta)
    public SpriteAnim swim;     // swim_00..02
    public SpriteAnim ship;     // ship_00
    [Tooltip("Levanta la roca grande del piso (un tiro). obby_lift_00, 01")]
    public SpriteAnim lift;
    [Tooltip("Corre con la roca grande arriba de la cabeza. obby_carry_00, 01. Quieto o en el aire usa el primer cuadro.")]
    public SpriteAnim carry;

    [Header("Comportamiento")]
    [Tooltip("Umbral de velocidad horizontal para considerar que camina.")]
    public float walkThreshold = 0.3f;
    [Tooltip("Segundos quieto antes de que haga algo solo (saludar u otra al azar).")]
    public float waveAfterIdle = 6f;
    [Tooltip("Pose que se muestra mientras salta/cae. Si lo dejas vacio usa el primer frame de idle.")]
    public Sprite jumpSprite;
    [Tooltip("Color al que se pinta Obby durante el dash (blanco por defecto).")]
    public Color dashColor = Color.white;
    [Tooltip("Color del parpadeo al recibir dano.")]
    public Color damageColor = Color.red;

    [Header("Estirar y aplastar")]
    [Tooltip("Se estira al saltar y se aplasta al aterrizar. Es solo visual: no toca el collider.")]
    public bool squashStretch = true;
    [Tooltip("Escala al aterrizar (X mas ancho, Y mas bajo).")]
    public Vector2 landSquash = new Vector2(1.25f, 0.75f);
    [Tooltip("Escala al saltar (X mas finito, Y mas alto).")]
    public Vector2 jumpStretch = new Vector2(0.8f, 1.2f);
    [Tooltip("Que tan rapido vuelve a su forma normal.")]
    public float squashRecover = 12f;

    [Header("Agarrado de la pared")]
    [Tooltip("Cuanto se separa el dibujo de la pared, en unidades, para que no quede metido adentro (0.31 = 10 pixeles). Es solo visual.")]
    public float separacionPared = 0.31f;
    [Tooltip("Velocidad de caida minima para aplastarse al aterrizar (saltitos chicos no).")]
    public float landSquashMinSpeed = 4f;

    [Header("Estela del dash")]
    [Tooltip("Mientras dashea deja copias suyas que se desvanecen atras.")]
    public bool dashTrail = true;
    [Tooltip("Cada cuantos segundos deja una copia.")]
    public float trailInterval = 0.035f;
    [Tooltip("Cuanto tarda cada copia en desaparecer (segundos).")]
    public float trailLife = 0.22f;
    [Tooltip("Color de las copias (el alpha es la opacidad con la que nacen).")]
    public Color trailColor = new Color(0.55f, 0.85f, 1f, 0.6f);

    [Header("Luz suave")]
    [Tooltip("Una luz tenue que sigue a Obby: siempre se distingue del fondo, hasta en lo oscuro.")]
    public bool softLight = true;
    public Color softLightColor = new Color(1f, 0.93f, 0.8f, 1f);
    [Tooltip("Intensidad (bajita: es un halo, no una linterna).")]
    public float softLightIntensity = 0.35f;
    [Tooltip("Radio de la luz, en unidades.")]
    public float softLightRadius = 2.5f;

    [Header("Linterna (solo en la cueva)")]
    [Tooltip("Prende la linterna de la espalda de Obby. Tildalo solo en los niveles de cueva.")]
    public bool lantern = false;
    public Color lanternColor = new Color(1f, 0.72f, 0.38f, 1f);
    public float lanternIntensity = 1.1f;
    [Tooltip("Radio de la luz, en unidades.")]
    public float lanternRadius = 5f;
    [Tooltip("Donde esta la linterna en el dibujo, desde el centro de Obby (mirando a la derecha).")]
    public Vector2 lanternOffset = new Vector2(-0.625f, 0.3f);
    [Range(0f, 0.5f)]
    [Tooltip("Cuanto parpadea, como una llama (0 = luz fija).")]
    public float lanternFlicker = 0.12f;

    Transform visual;                 // hijo que dibuja a Obby (se deforma sin tocar la fisica)
    Vector2 escalaVisual = Vector2.one;
    bool pisoAntes = true;
    float velCaida;
    float arrimado;                   // cuanto esta corrido el dibujo por la pared

    // --- estado interno ---
    SpriteRenderer sr;
    PlayerController2D player;

    // flash del dash / dano
    Material normalMat;
    Material flashMat;
    Material damageMat;
    bool flashing;
    bool damageFlashing;

    // estela del dash: copias recicladas (no se crean ni se destruyen durante el juego)
    const int CopiasEstela = 8;
    Transform raizEstela;
    Material matEstela;
    SpriteRenderer[] copias;
    float[] edadCopia;
    int proximaCopia;
    float timerEstela;

    enum State { Idle, Walk, Air, WallSlide, Push, Attack, Death, Wave, Swim, Float, Ship, Lift, Carry, CarryStill, NetSwim, NetStill, Dash }
    State state = State.Idle;
    SpriteAnim current;
    int frame;
    float frameTimer;
    bool oneShotPlaying;   // atacar/morir/saludar/nave en curso: no cambiar por locomocion
    float idleTimer;

    // agua (lo setea una zona de agua, si la agregas)
    public bool InWater { get; set; }
    // muerto (lo puede setear KillZone/Respawn si queres la anim de muerte)
    bool isDead;
    // saludando: se mantiene en loop hasta que el jugador hace algo
    bool isWaving;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();

        // El dibujo pasa a un HIJO: asi se puede estirar y aplastar sin escalar el objeto
        // principal (eso cambiaria el collider y el chequeo de piso, o sea la fisica de Obby).
        visual = CrearVisual(sr);
        sr = visual.GetComponent<SpriteRenderer>();
        player = GetComponent<PlayerController2D>();

        // material normal + material de flash blanco para el dash
        normalMat = sr.sharedMaterial;   // sin clonar el material del sprite
        var flashShader = Shader.Find("Obby/SpriteFlash");
        if (flashShader != null)
        {
            flashMat = new Material(flashShader);
            flashMat.SetColor("_Color", dashColor);
            damageMat = new Material(flashShader);
            damageMat.SetColor("_Color", damageColor);
            if (dashTrail) CrearEstela(flashShader);
        }

        if (softLight)
            Luces.Punto(transform, sr.bounds.center, softLightColor, softLightIntensity, softLightRadius, "Luz de Obby");
        if (lantern)   // hija del dibujo: se da vuelta y se mueve con Obby
            luzLinterna = Luces.Punto(visual, visual.TransformPoint(lanternOffset), lanternColor, lanternIntensity, lanternRadius, "Linterna");
        if (lantern) AmbienteCueva.Asegurar();   // nivel de cueva: eco, gotas, polvo y brillos

        if (idlesAlAzar) CargarIdles();
        Play(idle, State.Idle, true);
    }

    void OnDestroy()
    {
        if (raizEstela != null) Destroy(raizEstela.gameObject);
        if (matEstela != null) Destroy(matEstela);
    }

    void Update()
    {
        ActualizarEstiramiento();
        ActualizarEstela();
        ActualizarDash();   // ver PlayerAnimator.Dash
        ActualizarLinterna();

        // muerto: reproduce la muerte una vez y se queda CONGELADO en el ultimo frame
        if (isDead)
        {
            HoldDeath();
            return;
        }

        // el ataque (tirar piedra) lo dispara RockThrower via PlayAttack(),
        // solo cuando hay municion.

        // flash blanco mientras dashea
        UpdateDashFlash();

        // mientras saluda, se queda saludando hasta que el jugador hace algo
        if (isWaving && PlayerActed())
        {
            isWaving = false;
            idleTimer = 0f;
        }
        CortarIdleEnCinematica();

        if (Pose != null) { sr.sprite = Pose; return; }   // un dibujo fijo (tirando de una palanca)

        // --- decidir locomocion si no hay saludo ni one-shot en curso ---
        if (!isWaving && !oneShotPlaying)
            DecideLocomotion();

        // --- avanzar frames ---
        Advance();
    }

    float bajaMuerto;

    // reproduce la muerte una vez y se queda en el ultimo frame (no vuelve a idle)
    void HoldDeath()
    {
        SpriteAnim muerte = current;   // la explosion, o la que corresponda a lo que lo mato
        if (muerte == null || muerte.frames == null || muerte.frames.Length == 0) return;
        int last = muerte.frames.Length - 1;
        frameTimer += Time.deltaTime;
        while (frame < last)
        {
            float step = muerte.tiempos != null ? muerte.tiempos[frame] : 1f / Mathf.Max(1f, muerte.fps);
            if (frameTimer < step) break;
            frameTimer -= step;
            frame++;
        }
        sr.sprite = muerte.frames[frame];   // en el ultimo queda congelado
        // en la explosion los pies estan un pixel mas arriba que parado, y la ceniza cuatro: que no quede flotando
        bajaMuerto = muerte != death ? 0f : frame == last ? 0.125f : 0.031f;
    }

    // true si el jugador hizo algo que debe cortar el saludo
    bool PlayerActed()
    {
        if (player == null) return true;
        if (Mathf.Abs(player.MoveInput) > 0.01f) return true;   // toca una direccion
        if (Mathf.Abs(player.Velocity.x) > walkThreshold) return true; // se mueve / dashea
        if (!player.IsGrounded) return true;                    // salta / cae
        if (InWater) return true;                               // entra al agua
        if (Pulling || LlevaRoca) return true;                  // agarra la roca grande
        return false;
    }

    // ---- roca grande (la del jefe) ----

    /// <summary>Tiene dibujos de llevar la roca arriba de la cabeza.</summary>
    public bool HasCarryArt => carry != null && carry.frames != null && carry.frames.Length > 0;

    /// <summary>El SpriteRenderer que dibuja a Obby (el hijo que se estira y aplasta).</summary>
    public SpriteRenderer Dibujo => sr;

    RockThrower tirador;
    SpriteAnim carryStill;   // el primer cuadro de carry, quieto

    bool LlevaRoca
    {
        get
        {
            if (tirador == null) tirador = GetComponent<RockThrower>();
            return tirador != null && tirador.LlevaRocaGrande;
        }
    }

    /// <summary>Esta tironeando la roca clavada: hace la animacion de levantar mientras sea true.</summary>
    public bool Pulling { get; set; }

    /// <summary>Levanta la roca grande del piso (despues pasa solo a correr con ella).</summary>
    public void PlayLift()
    {
        if (isDead || lift == null || lift.frames == null || lift.frames.Length == 0) return;
        isWaving = false;
        oneShotPlaying = true;
        Play(lift, State.Lift, false);
    }

    void DecideLocomotion()
    {
        if (player == null) { SwitchLoop(idle, State.Idle); return; }

        if (LlevarCarga()) return;   // una valija o la roca grande (ver PlayerAnimator.Cargas)

        // (sin esos dibujos) tironeando la roca clavada: hace fuerza con la animacion de levantar
        if (Pulling && lift != null && lift.frames != null && lift.frames.Length > 0)
        {
            SwitchLoop(lift, State.Lift);
            idleTimer = 0f;
            return;
        }

        // con la roca grande arriba de la cabeza: corriendo la anima, quieto o en el aire la sostiene
        if (LlevaRoca && HasCarryArt && !InWater)
        {
            idleTimer = 0f;
            bool corre = player.IsGrounded && (Mathf.Abs(player.Velocity.x) > walkThreshold || player.IsDashing);
            if (corre) { SwitchLoop(carry, State.Carry); return; }
            if (carryStill == null) carryStill = new SpriteAnim { frames = new[] { carry.frames[0] }, fps = 1f };
            SwitchLoop(carryStill, State.CarryStill);
            return;
        }

        // el dash y su frenada, con su propio dibujo (en tierra y en el agua)
        if (AnimarDash()) return;

        // en el agua: nadar
        if (InWater)
        {
            AnimarNado();   // ver PlayerAnimator.Nado
            return;
        }

        // dasheando sin ese dibujo: la animacion de correr para adelante (aunque este en el aire)
        if (player.IsDashing)
        {
            SwitchLoop(walk, State.Walk);
            idleTimer = 0f;
            return;
        }

        // pegado a la pared: pose de wall slide mientras TOQUE la pared en el aire y le quede
        // agarre (WallContact ya viene gateado por la stamina). Sirve tanto subiendo como
        // cayendo, asi no parpadea al chocar la pared y sigue pegado durante toda la caida.
        if (!player.IsGrounded && player.WallContact != 0 &&
            wallslide != null && wallslide.frames != null && wallslide.frames.Length > 0)
        {
            SwitchLoop(wallslide, State.WallSlide);
            idleTimer = 0f;
            return;
        }

        // en el aire (saltando o cayendo): pose de salto, nunca idle/saludo
        if (!player.IsGrounded)
        {
            ShowAir();
            idleTimer = 0f;
            return;
        }

        // empujando una caja: pose de empujar (tiene prioridad sobre caminar)
        if (player.IsPushing && push != null && push.frames != null && push.frames.Length > 0)
        {
            SwitchLoop(push, State.Push);
            idleTimer = 0f;
            return;
        }

        // caminando en el piso (por velocidad real, asi el dash tambien muestra caminar)
        if (Mathf.Abs(player.Velocity.x) > walkThreshold)
        {
            SwitchLoop(walk, State.Walk);
            idleTimer = 0f;
            return;
        }

        // quieto en el piso -> idle, y tras un rato una animacion al azar (en las cinematicas no)
        SwitchLoop(idle, State.Idle);
        if (player.ControlBloqueado) { idleTimer = 0f; return; }
        idleTimer += Time.deltaTime;
        if (idleTimer >= waveAfterIdle)
            EmpezarIdleAlAzar();
    }

    // Arranca el saludo y lo deja en loop hasta que el jugador actue.
    void StartWave()
    {
        isWaving = true;
        enIdleAlAzar = false;
        idleTimer = 0f;
        Play(wave, State.Wave, true); // loop
    }

    // cambia a una animacion en loop solo si no la estamos jugando ya
    void SwitchLoop(SpriteAnim anim, State s)
    {
        if (state != s)
            Play(anim, s, true);
    }

    void Advance()
    {
        if (current == null || current.frames == null || current.frames.Length == 0)
            return;

        frameTimer += Time.deltaTime;
        while (current != null && frameTimer >= DuracionCuadro(current, frame))
        {
            frameTimer -= DuracionCuadro(current, frame);
            frame++;

            if (frame >= current.frames.Length)
            {
                if (oneShotPlaying)
                {
                    // termino un one-shot -> volver a locomocion (salvo muerte)
                    oneShotPlaying = false;
                    if (state == State.Death) { frame = current.frames.Length - 1; break; } // queda en el ultimo
                    if (state == State.Ship)  { frame = current.frames.Length - 1; break; } // nave se queda
                    frame = 0;
                    DecideLocomotion();
                }
                else
                {
                    frame = 0; // loop
                }
            }
        }

        if (current != null && frame < current.frames.Length)
            sr.sprite = current.frames[frame];
    }

    void Play(SpriteAnim anim, State s, bool loop)
    {
        current = anim;
        state = s;
        frame = 0;
        frameTimer = 0f;
        if (anim != null && anim.frames != null && anim.frames.Length > 0)
            sr.sprite = anim.frames[0];
    }

    // ---------------- API publica (one-shots) ----------------

    public void PlayAttack()
    {
        if (isDead) return;
        isWaving = false;
        oneShotPlaying = true;
        Play(attack, State.Attack, false);
    }

    /// <summary>Arranca el saludo sostenido (lo mismo que la secreta por estar quieto).</summary>
    public void PlayWave()
    {
        if (isDead) return;
        oneShotPlaying = false;   // corta el tiro en curso: si llegaba a la meta tirando una piedra, no saludaba
        StartWave();
    }

    /// <summary>Reproduce la explosion de muerte y queda en el ultimo frame.</summary>
    public void PlayDeath()
    {
        isDead = true;
        isWaving = false;
        oneShotPlaying = true;
        Play(death, State.Death, false);
    }

    /// <summary>Muere con otra animacion ('tiempos' = segundos de cada cuadro). Ver MuertesDeObby.</summary>
    public void PlayDeath(Sprite[] cuadros, float[] tiempos)
    {
        PlayDeath();
        Play(new SpriteAnim { frames = cuadros, tiempos = tiempos }, State.Death, false);
        SetVisible(true);
    }

    /// <summary>Vuelve a la vida (lo llama el respawn).</summary>
    public void Revive()
    {
        SetVisible(true);
        Giro = 0f;
        if (TryGetComponent(out SpriteRenderer original) && original != sr) sr.sortingOrder = original.sortingOrder;
        isDead = false;
        isWaving = false;
        oneShotPlaying = false;
        idleTimer = 0f;
        Play(idle, State.Idle, true);
    }

    /// <summary>Entra a la anim de la nave (secreta/final). true = entra, false = sale.</summary>
    public void SetShip(bool on)
    {
        isWaving = false;
        if (on)
        {
            oneShotPlaying = true;
            Play(ship, State.Ship, false);
        }
        else
        {
            oneShotPlaying = false;
            Play(idle, State.Idle, true);
        }
    }

    /// <summary>
    /// Mientras no sea null, Obby muestra este dibujo en vez de su animacion (lo usa la palanca del vagon).
    /// Es el mismo Obby de siempre: titila, se pone rojo y se muere como corresponde.
    /// </summary>
    public Sprite Pose { get; set; }

    /// <summary>Muestra u oculta a Obby (lo usa el parpadeo de invulnerabilidad).</summary>
    public void SetVisible(bool visible)
    {
        if (sr != null) sr.enabled = visible;
    }
}
