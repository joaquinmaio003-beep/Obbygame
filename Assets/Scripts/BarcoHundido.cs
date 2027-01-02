using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Quien frena a Obby en cada cinematica del barco: cada una se puede saltear por separado (ver SaltoDeCinematicas).
public sealed class EntradaAlBarco { }
public sealed class CapturaDelPez { }
public sealed class PezComeAObby { }

/// <summary>
/// NIVEL 11: EL BARCO HUNDIDO.
/// 1) Obby viene nadando, algo enorme pasa por atras, mira y lo persigue el pez: se mete en el barco y cierra la
///    compuerta con la palanca (BarcoHundido.Entrada).
/// 2) Queda encerrado. Tiene 'segundos' para colgar la red del techo y llevar las tres piezas a la caja, mientras el pez
///    golpea. Todo pesa: se lleva de a una cosa.
/// 3) Si llega: la red cae arriba del pez y Obby se escapa. Si no: el pez entra y se lo come (BarcoHundido.Final).
///
/// Va en el objeto "Barco hundido", que tiene adentro todo el barco: para moverlo, move ese objeto. Los lugares estan
/// en pixeles del dibujo del barco (694 x 379), contando desde arriba a la izquierda.
/// Si Obby se murio, el nivel arranca directo adentro, con la compuerta ya cerrada.
/// </summary>
public partial class BarcoHundido : MonoBehaviour
{
    [Header("El barco")]
    [Tooltip("El barco visto de afuera: se desvanece cuando Obby entra.")]
    public SpriteRenderer afuera;
    [Tooltip("La compuerta de atras. Gira desde abajo: derecha = cerrada.")]
    public Transform compuerta;
    [Tooltip("La compuerta combada por el golpe: de mas a menos, y el ultimo para el otro lado (rebota).")]
    public Sprite[] compuertaGolpeada;
    [Tooltip("El choque de la compuerta cerrada.")]
    public Collider2D topeCompuerta;
    [Tooltip("La cadena que la sostiene (en modo Tiled).")]
    public SpriteRenderer cadena;
    [Tooltip("Grados que se abre la compuerta.")]
    public float abierta = 82f;
    [Tooltip("Los choques: no se mueven cuando el barco se sacude (solo se mueve el dibujo).")]
    public Transform[] choques;

    [Header("Palancas")]
    public AnimacionLoop palancaCompuerta;
    public AnimacionLoop palancaTrampa;
    [Tooltip("Los dibujos de cada palanca ya tirada.")]
    public Sprite[] compuertaBajada;
    public Sprite[] trampaBajada;

    [Header("La trampa")]
    public SpriteRenderer caja;
    [Tooltip("La soga, la manivela y el carrete (en el orden de los lugares de la caja) y, al final, la red tirada.")]
    public PiezaDelBarco[] piezas;
    public SpriteRenderer redColgada;
    public SpriteRenderer redCaida;
    [Tooltip("Que tan cerca de la caja tiene que llegar para poner las piezas, en unidades.")]
    public float cercaDeLaCaja = 1.2f;
    [Tooltip("El contorno de la caja: se prende cuando Obby lleva una pieza, asi se ve a donde va.")]
    public ContornoBlanco contornoDeLaCaja;
    [Tooltip("El contorno del lugar de la red, en el techo: se prende cuando Obby la lleva.")]
    public ContornoBlanco contornoDeLaRed;

    [Header("El peso de las piezas")]
    [Tooltip("Velocidad nadando adentro del barco, sin nada en la mano.")]
    public float velocidadAdentro = 10f;
    [Tooltip("Velocidad nadando con una pieza en la mano.")]
    public float velocidadConPeso = 7.5f;
    [Tooltip("Que tan rapido arranca y frena con peso. Mas bajo = mas pesado.")]
    public float arranqueConPeso = 30f;
    [Tooltip("Cuanto lo tira para abajo el peso, en unidades por segundo.")]
    public float loHunde = 0.35f;

    [Header("Los golpes de afuera")]
    [Tooltip("Cuanto se sacude el barco con cada golpe. 1 = fuerte, 0 = nada. Solo se mueve el dibujo: a Obby no lo frena.")]
    public float sacudon = 1f;
    [Tooltip("Los lugares donde el barco se apoya en las rocas: ahi choca y salta piedra.")]
    public Transform[] apoyos;

    [Header("El pez")]
    public PezMonstruo pez;
    [Tooltip("La sombra que pasa por el fondo, al principio.")]
    public SpriteRenderer sombraDelFondo;
    [Tooltip("El '!' del susto.")]
    public Sprite alerta;

    [Header("Tiempo")]
    [Tooltip("Segundos para juntar las piezas antes de que el pez rompa la compuerta.")]
    public float segundos = 30f;

    [Header("Luz")]
    public Light2D luzGeneral;
    [Tooltip("Cuanta luz hay afuera, en el fondo del mar.")]
    public float luzAfuera = 0.75f;
    [Tooltip("Cuanta luz hay adentro del barco. Mas bajo = mas oscuro.")]
    public float luzAdentro = 0.42f;
    [Tooltip("El farol de Obby: lo unico que alumbra aca abajo.")]
    public Color colorFarol = new Color(1f, 0.72f, 0.38f, 1f);
    public float fuerzaFarol = 1f;
    public float radioFarol = 4.5f;

    [Header("Al terminar")]
    [Tooltip("Vacio = el nivel siguiente de la lista (si es el ultimo, arranca este de nuevo).")]
    public string siguienteEscena = "";
    public float fundido = 0.9f;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip palancaSound;
    public AudioClip compuertaSound;
    public AudioClip golpeSound;
    public AudioClip piezaSound;
    public AudioClip encajaSound;
    public AudioClip redSound;
    public AudioClip rugidoSound;
    public AudioClip mordidaSound;

    const float Pixeles = 32f, AltoDibujo = 379f;

    PlayerController2D obby;
    PlayerAnimator anim;
    PlayerRespawn vidas;
    Rigidbody2D rb;
    CameraFollow2D camara;
    Light2D farol;
    RelojDelBarco reloj;

    bool jugando;            // corre el tiempo
    float falta;
    int puestas;
    float luzQuiere;
    float anguloCompuerta;
    PiezaDelBarco enMano;
    float velNormal, arranqueNormal, frenoNormal, dashNormal;
    Matrix4x4 quieto;        // el barco en su lugar, sin los sacudones
    Vector3 basePos;
    float mecerT = 99f, mecerFuerza;

    // las tres piezas encajan en estos lugares de la caja (pixeles del barco)
    static readonly Vector2[] Lugares = { new(268f, 343f), new(293f, 343f), new(321f, 343f) };

    /// <summary>Un lugar del dibujo del barco (pixeles, desde arriba a la izquierda) en el mundo.</summary>
    public Vector3 Lugar(float x, float y) => quieto.MultiplyPoint3x4(EnElBarco(x, y));
    static Vector3 EnElBarco(float x, float y) => new Vector3(x / Pixeles, (AltoDibujo - y) / Pixeles, 0f);

    void Start()
    {
        obby = PlayerController2D.Actual;
        camara = CameraFollow2D.Principal;
        if (obby == null || camara == null || pez == null || compuerta == null || afuera == null || caja == null)
        {
            Debug.LogWarning("BarcoHundido: falta asignar algo (o no hay Player o camara en la escena).", this);
            enabled = false;
            return;
        }
        quieto = transform.localToWorldMatrix;
        basePos = transform.position;
        foreach (var c in choques) if (c != null) c.SetParent(null, true);
        velNormal = velocidadAdentro;
        obby.swimSpeed = velocidadAdentro;
        arranqueNormal = obby.swimAcceleration;
        frenoNormal = obby.swimDeceleration;
        dashNormal = obby.dashSpeed;
        if (obby.TryGetComponent(out RedDePesca suRed)) suRed.LaTiene = false;   // aca adentro necesita las manos
        MarcarCaja(false);
        anim = obby.GetComponent<PlayerAnimator>();
        vidas = obby.GetComponent<PlayerRespawn>();
        rb = obby.GetComponent<Rigidbody2D>();
        farol = Luces.Punto(anim.Dibujo.transform, anim.Dibujo.transform.TransformPoint(0.05f, 0.5f, 0f), colorFarol, fuerzaFarol, radioFarol, "Farol de Obby");
        if (redCaida != null) redCaida.enabled = false;
        FantasmaDeLaRed(0f);   // se ven solo los ganchos vacios
        if (sombraDelFondo != null) sombraDelFondo.enabled = false;
        foreach (var p in piezas) if (p != null) p.AlJuntar = Juntar;

        if (vidas != null && vidas.VieneDeMorir) StartCoroutine(EmpezarAdentro());
        else StartCoroutine(Entrada());
    }

    // Despues de morirse no se ve todo de nuevo: ya esta encerrado y arranca el tiempo.
    IEnumerator EmpezarAdentro()
    {
        PonerLuz(luzAdentro, true);
        afuera.enabled = false;
        Girar(0f);
        if (topeCompuerta != null) topeCompuerta.enabled = true;
        Tirada(palancaCompuerta, compuertaBajada);
        PonerEn(Lugar(190f, 300f));
        obby.MirarHacia(1);
        camara.SnapToTarget();
        pez.transform.position = AfueraDeLaCompuerta(pez.HastaAdelante + 3.5f);
        pez.Mirar(1);
        pez.Delante(false);
        yield return new WaitForSeconds(0.5f);
        EmpezarReloj();
    }

    void EmpezarReloj()
    {
        falta = segundos;
        jugando = true;
        reloj = RelojDelBarco.Crear(piezas);
        StartCoroutine(Golpear());
    }

    void Update()
    {
        if (luzGeneral != null) luzGeneral.intensity = Mathf.MoveTowards(luzGeneral.intensity, luzQuiere, 0.7f * Time.deltaTime);
        if (!jugando) return;

        falta -= Time.deltaTime;
        reloj.Poner(Mathf.Max(0f, falta));
        if (falta <= 0f) { jugando = false; StartCoroutine(Comido()); return; }
        if (enMano == null) return;
        if (enMano.esLaRed)
        {
            FantasmaDeLaRed(0.35f + 0.2f * Mathf.Sin(Time.time * 6f));   // late: ahi va
            if (((Vector2)(obby.transform.position - Lugar(99f, 244f))).magnitude < 2.8f) ColgarLaRed();
        }
        else if (caja.bounds.SqrDistance(new Vector3(obby.transform.position.x, obby.transform.position.y, caja.bounds.center.z)) < cercaDeLaCaja * cercaDeLaCaja) Encajar();
    }

    // ---------------- las piezas ----------------

    void Juntar(PiezaDelBarco p)
    {
        if (!jugando || enMano != null) return;   // pesa: de a una
        enMano = p;
        p.Colgar(anim);
        Peso(true);
        MarcarCaja(!p.esLaRed);
        if (p.esLaRed && contornoDeLaRed != null) contornoDeLaRed.Prender(true);
        reloj.Juntada(System.Array.IndexOf(piezas, p));
        Sonidos.Play(piezaSound, "roca_grande_agarra");
        Sonidos.Play(null, "obby_fuerza", 0.7f);
    }

    // Con una pieza en la mano nada lento, le cuesta arrancar y frenar, y se va hundiendo.
    void Peso(bool lleva)
    {
        anim.LlevaRed = lleva;   // la misma animacion que llevando la red con un enemigo adentro
        obby.swimSpeed = lleva ? velocidadConPeso : velNormal;
        obby.swimAcceleration = lleva ? arranqueConPeso : arranqueNormal;
        obby.swimDeceleration = lleva ? arranqueConPeso * 0.6f : frenoNormal;
        obby.dashSpeed = lleva ? dashNormal * 0.7f : dashNormal;
        obby.Hundimiento = lleva ? loHunde : 0f;
    }

    void MarcarCaja(bool si)
    {
        if (contornoDeLaCaja == null) return;
        contornoDeLaCaja.Prender(si);
    }

    void Encajar()
    {
        int cual = Mathf.Clamp(System.Array.IndexOf(piezas, enMano), 0, Lugares.Length - 1);
        enMano.IrA(EnElBarco(Lugares[cual].x, Lugares[cual].y), caja.sortingOrder + 1, 0.35f);
        Sonidos.Play(encajaSound, "roca_encaja");
        Puesta(cual);
    }

    // La red se va al techo y se abre, lista para caer.
    void ColgarLaRed()
    {
        enMano.IrA(EnElBarco(99f, 232f), 1, 0.3f);
        StartCoroutine(AbrirLaRed());
        Puesta(System.Array.IndexOf(piezas, enMano));
    }

    IEnumerator AbrirLaRed()
    {
        yield return new WaitForSeconds(0.28f);
        Sonidos.Play(redSound, "red_atrapa");
        FantasmaDeLaRed(1f);
        Transform r = redColgada.transform;
        Vector3 lugar = r.localPosition;
        float ancho = redColgada.sprite.bounds.size.x;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)   // se despliega desde el medio
        {
            float k = Mathf.SmoothStep(0.3f, 1f, t / 0.3f);
            r.localScale = new Vector3(k, 1f, 1f);
            r.localPosition = lugar + Vector3.right * (ancho * 0.5f * (1f - k));
            yield return null;
        }
        r.localScale = Vector3.one;
        r.localPosition = lugar;
    }

    // Mientras la lleva se ve, transparente, como va a quedar colgada.
    void FantasmaDeLaRed(float cuanto)
    {
        if (redColgada != null) redColgada.color = new Color(1f, 1f, 1f, cuanto);
    }

    void Puesta(int cual)
    {
        reloj.Puesta(cual);
        puestas++;
        enMano = null;
        Peso(false);
        MarcarCaja(false);
        if (contornoDeLaRed != null) contornoDeLaRed.Prender(false);
        if (puestas < piezas.Length) return;
        jugando = false;
        StartCoroutine(Capturado());
    }

    // ---------------- la compuerta ----------------

    void Girar(float grados)
    {
        anguloCompuerta = grados;
        compuerta.localRotation = Quaternion.Euler(0f, 0f, grados);
    }

    void LateUpdate()
    {
        Mecerse();
        if (pegado.HasValue)   // tirando de una palanca: va con el barco, que si no la palanca (que viene en su dibujo) se sale
        {
            Vector3 p = transform.TransformPoint(pegado.Value);
            p.z = obby.transform.position.z;
            obby.transform.position = p;
            anim.Giro = Mathf.DeltaAngle(0f, transform.eulerAngles.z);
        }
        if (cadena == null) return;
        bool seVe = anguloCompuerta > 4f && compuerta.gameObject.activeSelf;
        if (cadena.enabled != seVe) cadena.enabled = seVe;
        if (!seVe) return;
        Vector3 a = Lugar(15f, 216f), b = compuerta.TransformPoint(0f, 4.6f, 0f);
        cadena.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, a - b));
        cadena.size = new Vector2(cadena.size.x, (a - b).magnitude / Mathf.Max(0.01f, transform.lossyScale.y));
    }

    // ---------------- cosas de las cinematicas ----------------

    void PonerLuz(float cuanta, bool yaMismo = false)
    {
        luzQuiere = cuanta;
        if (yaMismo && luzGeneral != null) luzGeneral.intensity = cuanta;
    }

    static void Tirada(AnimacionLoop palanca, Sprite[] bajada)
    {
        if (palanca != null && bajada != null && bajada.Length > 0) palanca.frames = bajada;
    }

    void PonerEn(Vector3 donde)
    {
        donde.z = obby.transform.position.z;
        obby.transform.position = donde;
        rb.position = donde;
        rb.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    // Lo lleva nadando por estos lugares, sin chocar con nada. Al final queda otra vez con su fisica.
    IEnumerator Nadar(float velocidad, params Vector3[] camino)
    {
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        foreach (Vector3 hasta in camino)
            while (true)
            {
                Vector2 d = hasta - obby.transform.position;
                float paso = velocidad * Time.deltaTime;
                if (d.magnitude <= paso) break;
                d.Normalize();
                obby.MoverSolo = Mathf.Abs(d.x) < 0.15f ? 0f : d.x;
                obby.MoverSoloY = d.y;
                obby.transform.position += (Vector3)(d * paso);
                yield return null;
            }
        Frenar();
        PonerEn(camino[camino.Length - 1]);
        rb.simulated = true;
    }

    void Frenar() { obby.MoverSolo = 0f; obby.MoverSoloY = 0f; }

    // Tira de una palanca. 'nombre' = los dibujos (Resources/Dibujos), que traen la palanca puesta. 'alCeder' pasa cuando se destraba.
    static readonly float[] TiempoDeTirar = { 0.13f, 0.13f, 0.15f, 0.1f, 0.08f, 0.08f, 0.08f, 0.11f, 0.06f, 0.06f, 0.06f, 0.06f, 0.08f, 0.1f, 0.16f, 0.13f, 0.13f };
    Vector3? pegado;   // lugar del barco donde esta agarrado Obby mientras tira de una palanca
    const int CuadroFuerza = 3, CuadroCede = 11;

    IEnumerator Tirar(AnimacionLoop palanca, Sprite[] bajada, string nombre, bool apurado, System.Action alCeder)
    {
        Vector3 p = quieto.MultiplyPoint3x4(transform.InverseTransformPoint(palanca.transform.position));   // donde esta con el barco quieto
        yield return Nadar(apurado ? Huyendo : 5f, p + new Vector3(-0.35f, 0.25f, 0f));
        obby.MirarHacia(1);
        var dibujo = palanca.GetComponent<SpriteRenderer>();
        bool hay = Resources.Load<Sprite>("Dibujos/" + nombre + "_00") != null;
        if (hay)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            pegado = quieto.inverse.MultiplyPoint3x4(p + Vector3.left * 0.25f);   // los dibujos tienen la palanca un cuarto de unidad a la derecha del medio
            anim.DeFrente = true;                // vienen centrados: que no los corra como a los de nadar
            farol.transform.localPosition += Vector3.left * 0.3f;
        }
        for (int i = apurado ? 5 : 0; i < TiempoDeTirar.Length; i++)   // apurado: la agarra y tira, sin vueltas
        {
            if (hay) anim.Pose = Resources.Load<Sprite>("Dibujos/" + nombre + "_" + i.ToString("00"));
            if (hay && dibujo.enabled) { yield return null; dibujo.enabled = false; }   // recien ahora se ve la pose, que trae la palanca puesta
            if (i == CuadroFuerza) Sonidos.Play(null, "obby_fuerza");
            if (i == CuadroCede)
            {
                Sonidos.Play(palancaSound, "palanca");
                camara.Shake(0.15f, 0.06f);
                alCeder?.Invoke();
            }
            yield return new WaitForSeconds(apurado ? 0.045f : TiempoDeTirar[i]);
        }
        Tirada(palanca, bajada);
        dibujo.enabled = true;
        anim.Pose = null;
        if (!hay) yield break;
        pegado = null;
        anim.Giro = 0f;
        rb.simulated = true;
        anim.DeFrente = false;
        farol.transform.localPosition += Vector3.right * 0.3f;
        PonerEn(p + new Vector3(-0.85f, 0.05f, 0f));   // queda donde termina el dibujo
    }

    static IEnumerator Llevar(Transform que, Vector3 hasta, float dura)
    {
        Vector3 desde = que.position;
        hasta.z = desde.z;
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            que.position = Vector3.Lerp(desde, hasta, (t / dura) * (t / dura));
            yield return null;
        }
        que.position = hasta;
    }

    IEnumerator Desvanecer(SpriteRenderer que, float hasta, float dura)
    {
        que.enabled = true;
        Color c = que.color;
        float desde = c.a;
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            c.a = Mathf.Lerp(desde, hasta, t / dura);
            que.color = c;
            yield return null;
        }
        c.a = hasta;
        que.color = c;
        que.enabled = hasta > 0f;
    }

    // La camara se va a mirar un lugar del barco.
    void MirarLugar(float x, float y)
    {
        if (mira == null) mira = new GameObject("Mira de la camara").transform;
        mira.position = Lugar(x, y);
        camara.Enfocar(mira);
    }
    Transform mira, mira2;

    // Dos lugares a la vez, quietos: el zoom se acomoda una sola vez y no se mueve mas.
    void MirarDos(float x1, float y1, float x2, float y2)
    {
        MirarLugar(x1, y1);
        if (mira2 == null) mira2 = new GameObject("Mira de la camara 2").transform;
        mira2.position = Lugar(x2, y2);
        camara.EnfocarDos(mira, mira2);
    }

    GameObject Signo()
    {
        Sonidos.Play(null, "enemigo_alerta");
        if (alerta == null) return null;
        var go = new GameObject("Susto");
        go.transform.SetParent(obby.transform, false);
        go.transform.position = obby.transform.position + Vector3.up * 1.35f;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = alerta;
        r.sortingOrder = 20;
        return go;
    }

    void OnDisable()
    {
        if (obby == null) return;
        if (anim != null && quieto != default) Peso(false);
        Frenar();
        if (reloj != null) Destroy(reloj.gameObject);
    }
}
