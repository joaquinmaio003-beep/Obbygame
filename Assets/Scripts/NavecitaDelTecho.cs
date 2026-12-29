using UnityEngine;

/// <summary>
/// NAVECITA del techo del tren (Nivel 9): cae del cielo, se queda flotando de un lado al otro y le dispara a
/// Obby con sus dos torretas (NavecitaDelTecho.Partes.cs). Puede traer un soldado parado atras, que se tira al techo apenas llega. Se
/// queda hasta que el cartel la empuja afuera, o hasta que se tira en picada contra Obby.
/// Sus ataques especiales (la picada y la carga) estan en NavecitaDelTecho.Ataques.cs La crea y la prepara TechoDelTren: no hay que ponerla.
/// </summary>
public partial class NavecitaDelTecho : MonoBehaviour
{
    const float TardaEnCaer = 0.9f, AvisoTiro = 0.35f, SeTira = 0.7f, SeAgacha = 0.22f;
    const int CuadroDelTiro = 2;
    // lugares del dibujo, desde su eje (el medio del barco) y mirando a la derecha
    static readonly Vector2 Boca = new Vector2(1.7f, 0.35f), Cubierta = new Vector2(-0.85f, 0.05f);

    SpriteRenderer sr;
    Sprite[] flota, tirando, cayendo;
    float fps;
    Vector2 lugar;          // donde se queda flotando
    float desde, vaiven;    // de que altura cae y cuanto va y viene
    float reloj, fase;      // reloj < 0: todavia no aparece
    GameObject bala;
    AudioClip tiro;
    float cada, proximo;
    bool tira = true;
    int lado = 1;
    Color colorBase;
    Transform obby;
    TechoDelTren pelea;

    EnemigoBase pasajero;
    float piesPasajero;

    public void Preparar(Sprite[] flotando, Sprite[] alTirar, Sprite[] alCaer, float cuadrosPorSegundo, Vector2 donde,
                         float desdeAltura, float vaYViene, float espera, GameObject proyectil, AudioClip sonido,
                         float cadaCuanto, Transform aQuien, TechoDelTren deQuien)
    {
        flota = flotando;
        tirando = alTirar;
        cayendo = alCaer;
        fps = Mathf.Max(1f, cuadrosPorSegundo);
        lugar = donde;
        desde = desdeAltura;
        vaiven = vaYViene;
        reloj = -espera;
        fase = Random.value * 6.28f;
        bala = proyectil;
        tiro = sonido;
        cada = cadaCuanto;
        obby = aQuien;
        pelea = deQuien;
        proximo = TardaEnCaer + Random.Range(0.3f, 0.7f) * cadaCuanto;   // no tiran todas juntas

        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 6;
        if (Hay(flota)) sr.sprite = flota[0];
        else
        {
            sr.sprite = CinematicaTren.PixelBlanco;
            sr.color = new Color(0.55f, 0.25f, 0.75f);
            transform.localScale = new Vector3(2.4f, 0.7f, 1f);
        }
        colorBase = sr.color;
        transform.position = new Vector3(donde.x, desdeAltura, 0f);
        MirarAObby(0f);
        ArmarPartes();
    }

    static bool Hay(Sprite[] s) => s != null && s.Length > 0;

    /// <summary>Trae a este soldado parado atras.</summary>
    public void Llevar(EnemigoBase s)
    {
        pasajero = s;
        piesPasajero = s.transform.position.y - s.Cuerpo.bounds.min.y;
        s.enabled = false;   // quieto hasta que se tira
        AcomodarPasajero();
    }

    /// <summary>Vuela a la par del tren: se corre lo mismo que se corrio la camara.</summary>
    public void Acompanar(float x)
    {
        if (x == 0f || !enabled) return;
        lugar.x += x;
        ahi.x += x;
        desdeCarga.x += x;
        izquierda += x;
        derecha += x;
        if (enPicada || paso == Paso.Corre) transform.position += Vector3.right * x;
    }

    void Update()
    {
        bool llegaba = reloj < 0f;
        reloj += Time.deltaTime;
        if (reloj < 0f) return;
        if (llegaba) Sonidos.PlayEn(null, "dash", lugar, Sonidos.EnPantalla, 0.5f);

        if (Picada() || Carga()) { Dibujar(); return; }
        // cae, se pasa un poquito y vuelve; despues flota
        float k = Mathf.Clamp01(reloj / TardaEnCaer), u = k - 1f;
        float baja = 1f + 2.2f * u * u * u + 1.2f * u * u;
        float quieto = Mathf.Max(0f, reloj - TardaEnCaer), suave = Mathf.Clamp01(quieto);
        float dx = Mathf.Sin(quieto * 1.1f) * vaiven;
        float dy = Mathf.Sin(quieto * 2.6f + fase) * 0.22f * suave;
        transform.position = new Vector3(lugar.x + dx, Mathf.LerpUnclamped(desde, lugar.y, baja) + dy, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Cos(quieto * 1.1f) * 5f * suave);   // se inclina para donde va
        MirarAObby(0.4f);

        if (pasajero != null)
        {
            AcomodarPasajero();
            if (reloj > TardaEnCaer + SeTira - SeAgacha) pasajero.Agacharse((reloj - TardaEnCaer - SeTira + SeAgacha) / SeAgacha);
            if (reloj > TardaEnCaer + SeTira) SoltarPasajero();
        }
        Tirar();
        Dibujar();
    }

    // 'margen': que no gire sin parar cuando lo tiene justo abajo.
    void MirarAObby(float margen)
    {
        if (obby == null) return;
        float d = obby.position.x - transform.position.x;
        if (Mathf.Abs(d) >= margen) lado = d >= 0f ? 1 : -1;
        sr.flipX = lado < 0;
    }

    void Dibujar()
    {
        if (!Hay(flota)) return;
        if (Atacando && Hay(pelea.navecitaAtaca))
        {
            sr.sprite = pelea.navecitaAtaca[(int)(reloj * FpsAtaque) % pelea.navecitaAtaca.Length];
            return;
        }
        if (reloj < TardaEnCaer && Hay(cayendo)) { sr.sprite = cayendo[(int)(reloj * 12f) % cayendo.Length]; return; }
        // la de tirar arranca un poco antes, para que la bala salga justo en su cuadro
        if (Hay(tirando))
        {
            const float Fps = 9f;
            float antes = CuadroDelTiro / Fps, desdeTiro = reloj - ultimoTiro;
            int i = tira && proximo - reloj < antes ? (int)((antes - (proximo - reloj)) * Fps)
                  : desdeTiro < tirando.Length / Fps - antes ? CuadroDelTiro + (int)(desdeTiro * Fps) : -1;
            if (i >= 0 && i < tirando.Length) { sr.sprite = tirando[i]; return; }
        }
        sr.sprite = flota[(int)(reloj * fps) % flota.Length];
    }
    float ultimoTiro = -99f;

    // Un lugar del dibujo, en el mundo (con el lado y la inclinacion).
    Vector3 Lugar(Vector2 p) => transform.position + transform.rotation * new Vector3(p.x * lado, p.y, 0f);

    void AcomodarPasajero()
    {
        // parado en la popa: lo que va ahi es el cuerpo, no el medio del dibujo (que lleva el arma adelante)
        float corrido = pasajero.Cuerpo.offset.x * pasajero.transform.lossyScale.x;
        pasajero.transform.position = Lugar(Cubierta) + new Vector3(-corrido, piesPasajero, 0f);
    }

    void SoltarPasajero()
    {
        var s = pasajero;
        pasajero = null;
        if (s.Muerto) return;
        s.enabled = true;
        if (!s.TirarseAlTecho() && s is WarriorEnemy g) g.EntrarCayendo(float.PositiveInfinity);
    }

    void Tirar()
    {
        if (!tira || bala == null || obby == null || PlayerRespawn.ObbyMuerto(obby)) return;
        float falta = proximo - reloj;
        // titila en rojo un instante antes de cada tiro
        sr.color = falta < AvisoTiro ? Color.Lerp(colorBase, new Color(1f, 0.5f, 0.45f), Mathf.PingPong(falta * 14f, 1f)) : colorBase;
        if (falta > 0f) return;

        ultimoTiro = reloj;
        proximo = reloj + cada * Random.Range(0.8f, 1.25f);
        Vector3 boca = SalidaDelTiro();
        var p = Instantiate(bala, boca, Quaternion.identity).GetComponent<EnemyProjectile>();
        if (p != null) p.Launch((Vector2)(obby.position - boca));
        Sonidos.PlayAtaque(tiro, boca);
    }

    /// <summary>Del eje a la punta de la derecha: donde la toca el cartel (la trompa sobresale mas que la cola).</summary>
    public float HastaDerecha => !Hay(flota) ? 1.2f : lado > 0 ? 1.6f : 1.35f;

    /// <summary>El cartel la empuja: deja de volar y de tirar, y la mueve el cartel. Devuelve el soldado que llevaba (o null).</summary>
    public EnemigoBase Empujada()
    {
        var s = pasajero;
        pasajero = null;
        if (s != null && !s.Muerto) { s.enabled = true; s.LlevarPuesto(); } else s = null;
        sr.color = colorBase;
        sr.sortingOrder = 5;   // si algo se le mete adentro, lo tapa el cartel
        ApagarPartes();
        enabled = false;
        return s;
    }

    // Se estrello: se deshace en pixeles.
    void Romper()
    {
        if (reloj >= 0f)
        {
            sr.color = colorBase;
            Sonidos.PlayEn(null, "plataforma_rompe", transform.position, Sonidos.EnPantalla);
            if (!Hay(flota) || !EnemigoFX.Pixelar(sr, null)) Pixeles();
            RomperPartes();
        }
        Destroy(gameObject);
    }

    // Los pixeles del rectangulo de prueba.
    void Pixeles()
    {
        Bounds b = sr.bounds;
        for (int i = 0; i < 18; i++)
        {
            var donde = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), 0f);
            var vel = new Vector2(Random.Range(-5f, 1f), Random.Range(0.5f, 4.5f));
            PixelVolador.Lanzar(CinematicaTren.PixelBlanco, null, colorBase, 0, 7, donde, Vector3.one * 0.16f, vel, Random.Range(0.5f, 0.8f));
        }
    }
}
