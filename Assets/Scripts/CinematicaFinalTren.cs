using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// FINAL DEL NIVEL 9. Cuando Obby alcanza al soldado de la baliza: se asusta, la agarra y salta al carbon (ver
/// CinematicaFinalTren.Soldado); la camara va hasta la locomotora y se ve que el tren se mete en un tunel de la montana. Vuelve a Obby, que se asusta, corre para atras y se tira
/// justo antes de que lo choque. La camara se queda con el: el tren sigue y se pierde en el tunel, y Obby cae arriba
/// de un bote, se enreda en su red de pesca y se va para el fondo (ver CinematicaFinalTren.Bote). Despues, fundido y
/// nivel siguiente (el fondo del agua).
///
/// 'Tierra' tiene la montana, el terraplen y el agua. En la escena esta donde queda AL FINAL: para cambiar la
/// toma, movela. Mientras el tren "anda", es la tierra la que viene; cuando Obby salta, frena la tierra y sale
/// el tren. La arranca TechoDelTren.
/// </summary>
public partial class CinematicaFinalTren : MonoBehaviour
{
    [Header("Cosas de la escena")]
    [Tooltip("Montana, terraplen y agua, donde quedan al final.")]
    public Transform tierra;
    [Tooltip("El tren entero. Todo lo que tiene adentro se va, menos las Vias.")]
    public TrenEnMarcha tren;
    public Transform vias;
    public PaisajeEnMovimiento paisaje;
    [Tooltip("El '!' del susto.")]
    public Sprite alerta;

    [Header("Lugares")]
    [Tooltip("Lo que mira la camara primero: la locomotora.")]
    public Transform miraLocomotora;
    [Tooltip("Donde esta parado Obby cuando la camara vuelve.")]
    public Transform obbyParado;
    [Tooltip("Desde donde se tira.")]
    public Transform obbySalta;
    [Tooltip("Donde cae: la altura a la que queda flotando.")]
    public Transform obbyCae;
    [Tooltip("Donde queda la camara al final.")]
    public Transform camaraFinal;

    [Header("Tiempos")]
    [Tooltip("Velocidad con la que se acerca la montana.")]
    public float velocidad = 11f;
    [Tooltip("Cuanto baja nadando antes de que empiece el fundido, en unidades.")]
    public float bucea = 9f;
    public float fundido = 1.2f;
    [Tooltip("Vacio = el nivel siguiente de la lista (si es el ultimo, arranca este de nuevo).")]
    public string siguienteEscena = "";

    [Tooltip("Las burbujas de la bajada (apagadas hasta ese momento).")]
    public Burbujas burbujas;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip agua;

    const float FrenaEn = 0.35f;      // lo que tarda la tierra en frenar cuando Obby salta
    const float Gravedad = 30f;
    const float DeCabeza = -80f;      // inclinacion para tirarse y bucear

    PlayerController2D obby;
    PlayerAnimator anim;
    Rigidbody2D rb;
    CameraFollow2D camara;
    Transform[] vagones;
    Vector3 tierraFinal;
    float falta;            // cuanto le falta a la montana para llegar a su lugar
    float cambio;           // 0 = viene la tierra, 1 = se va el tren
    bool salto, andando;

    /// <summary>Ya arranco la cinematica.</summary>
    public bool Andando => andando;

    void Awake()
    {
        if (tierra == null) return;
        tierraFinal = tierra.position;
        if (bote != null) boteQuieto = bote.transform.localPosition;
        tierra.gameObject.SetActive(false);
    }

    /// <summary>La cinematica entera. Devuelve false si no se puede (Obby se estaba muriendo o falta algo).</summary>
    public bool Empezar(PlayerController2D quien)
    {
        if (andando) return true;
        camara = CameraFollow2D.Principal;
        if (quien == null || camara == null || tierra == null || tren == null || miraLocomotora == null || obbyParado == null
            || obbySalta == null || obbyCae == null || camaraFinal == null)
        {
            Debug.LogWarning("CinematicaFinalTren: falta asignar algo.", this);
            return false;
        }
        var vidas = quien.GetComponent<PlayerRespawn>();
        if (vidas != null && !vidas.EmpezarFestejo()) return false;   // desde aca nada lo lastima
        obby = quien;
        anim = quien.GetComponent<PlayerAnimator>();
        rb = quien.GetComponent<Rigidbody2D>();
        andando = true;
        StartCoroutine(Cinematica());
        return true;
    }

    void Update()
    {
        if (!tierra.gameObject.activeSelf || vagones == null) return;
        if (salto) cambio = Mathf.MoveTowards(cambio, 1f, Time.deltaTime / FrenaEn);
        falta = Mathf.Max(0f, falta - velocidad * (1f - cambio) * Time.deltaTime);
        tierra.position = tierraFinal + Vector3.right * falta;
        FlotarBote();
        if (paisaje != null) paisaje.Ritmo = 1f - cambio;
        foreach (var v in vagones) if (v != null) v.position += Vector3.right * (velocidad * cambio * Time.deltaTime);
    }

    IEnumerator Cinematica()
    {
        obby.BloquearControl(this, true);
        obby.MoverSolo = 0f;
        for (float t = 0f; t < 2f && !obby.IsGrounded; t += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.3f);
        if (soldado != null) yield return SoldadoSeAsusta();

        // 1) la camara va hasta la locomotora y aparece la montana, que se la traga
        var todos = new System.Collections.Generic.List<Transform>();
        foreach (Transform h in tren.transform) if (h != vias) todos.Add(h);
        float alSaltar = velocidad * FrenaEn * 0.5f;   // lo que todavia avanza mientras frena
        falta = 66f;
        tierra.position = tierraFinal + Vector3.right * falta;
        tierra.gameObject.SetActive(true);
        vagones = todos.ToArray();

        Vector3 quieta = camara.transform.position;
        yield return Paneo(quieta, miraLocomotora.position, 1.3f);
        Sonidos.Play(null, "roca_arrastra", 0.9f);
        float tapa = soldado != null ? carbonX - 5.5f : miraLocomotora.position.x - 1f;   // hasta que la montana lo tapa
        while (falta > tapa - tierraFinal.x)
        {
            camara.Shake(0.1f, 0.05f);
            yield return null;
        }

        // 2) vuelve a Obby, que ya esta parado en su lugar mirando para adelante
        if (soldado != null) velocidad *= 0.5f;   // ya esta mas cerca: que le de tiempo
        Poner(obbyParado.position);
        obby.MirarHacia(1);
        yield return Paneo(miraLocomotora.position, quieta, 1.1f);

        // 3) la ve venir: "!" y grito; mira para los dos lados sin saber que hacer
        var signo = Signo();
        obby.Susto();
        yield return new WaitForSeconds(0.65f);
        float borde = quieta.x + Camera.main.orthographicSize * Camera.main.aspect;
        for (int lado = -1; tierra.position.x > borde - 0.5f && falta > alSaltar; lado = -lado)
        {
            obby.MirarHacia(lado);
            yield return new WaitForSeconds(0.13f);
        }
        if (signo != null) Destroy(signo);

        // 4) ya esta encima: corre para atras y se tira justo a tiempo
        camara.Shake(0.8f, 0.06f);
        obby.MoverSolo = -0.8f;
        while (obby.transform.position.x > obbySalta.position.x && falta > alSaltar) yield return null;
        obby.MoverSolo = 0f;
        while (falta > alSaltar) yield return null;
        if (soldado != null) velocidad *= 2f;   // el tren se va a su velocidad de siempre
        yield return Tirarse(quieta);
        if (bote != null) yield return CaerEnElBote();

        // 5) entra de cabeza al agua y sigue de largo, nadando para el fondo
        yield return Bucear();
        int actual = SceneManager.GetActiveScene().buildIndex;
        int siguiente = actual >= 0 && actual + 1 < SceneManager.sceneCountInBuildSettings ? actual + 1 : Mathf.Max(0, actual);
        ScreenFader.Instance.CambiarDeNivel(siguienteEscena, siguiente, "", null, fundido, 0f);
        while (true) { Bajar(); yield return null; }   // sigue bajando mientras se funde
    }

    IEnumerator Tirarse(Vector3 camaraDesde)
    {
        salto = true;
        tren.Parar();   // sin viento ni ruido: nos quedamos
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;   // desde aca lo mueve la cinematica: cae por delante de las vias
        anim.Dibujo.sortingOrder = 8;
        anim.Pose = anim.fall != null && anim.fall.frames != null && anim.fall.frames.Length > 0 ? anim.fall.frames[0] : anim.jumpSprite;
        obby.MirarHacia(-1);
        Sonidos.Play(null, "obby_susto", 0.8f);

        var clavado = Resources.Load<Sprite>("Dibujos/obby_clavado");   // el de nadar, sin las burbujas: todavia esta en el aire
        Vector3 p0 = obby.transform.position, p = p0, donde = DondeCae;
        float vy = 11f, cae = p0.y - donde.y;
        float dura = (vy + Mathf.Sqrt(vy * vy + 2f * Gravedad * cae)) / Gravedad;
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            float k = t / dura;
            p.x = Mathf.Lerp(p0.x, donde.x, k);
            p.y = p0.y + vy * t - 0.5f * Gravedad * t * t;
            obby.transform.position = p;
            // salta parado y en el aire se da vuelta de cabeza: un clavado
            if (k > 0.35f && clavado != null) anim.Pose = clavado;
            anim.Inclinado = DeCabeza * Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.45f);
            camara.MoverSala(Vector3.Lerp(camaraDesde, camaraFinal.position, Mathf.SmoothStep(0f, 1f, k)));
            yield return null;
        }
        camara.MoverSala(camaraFinal.position);
        obby.transform.position = donde;
    }

    // Entra con todo el envion y sigue bajando; la camara baja con el y el agua se pone cada vez mas oscura.
    IEnumerator Bucear()
    {
        Sonidos.Play(agua, "agua_splash");
        camara.Shake(0.25f, 0.12f);
        Salpicar(obby.transform.position + Vector3.up * 0.5f, 34);
        anim.InWater = true;
        if (!enredado) anim.Pose = null;   // enredado no nada: baja como cayo
        buceo = obby.transform.position;
        velBuceo = enredado ? 7f : 11f;
        anim.Dibujo.sortingOrder = 11;   // ya esta abajo del agua: se ve entero
        if (burbujas != null) burbujas.gameObject.SetActive(true);
        var hondo = new GameObject("Lo hondo").AddComponent<SpriteRenderer>();
        hondo.sprite = PaisajeEnMovimiento.Degrade;
        hondo.sortingOrder = 10;
        hondo.color = new Color(0.02f, 0.07f, 0.3f, 1f);
        float alto = bucea + 12f;
        hondo.transform.position = new Vector3(camaraFinal.position.x, obbyCae.position.y - 2f - alto * 0.5f, 0f);
        hondo.transform.localScale = new Vector3(60f / hondo.sprite.bounds.size.x, alto, 1f);
        while (buceo.y > obbyCae.position.y - bucea) { Bajar(); yield return null; }
    }

    Vector3 buceo;
    float velBuceo;

    void Bajar()
    {
        velBuceo = Mathf.MoveTowards(velBuceo, enredado ? 4.5f : 5.5f, 7f * Time.deltaTime);
        buceo += new Vector3(-0.4f, -velBuceo, 0f) * Time.deltaTime;
        obby.transform.position = buceo + Vector3.right * (Mathf.Sin(Time.time * 3f) * 0.12f);
        if (enredado) BajarEnredado(); else anim.Inclinado = DeCabeza;
        // la camara lo alcanza de a poco
        Vector3 c = camara.transform.position;
        c.z = 0f;
        c.y = Mathf.Min(c.y, Mathf.Lerp(c.y, buceo.y - 0.5f, 1f - Mathf.Exp(-3.5f * Time.deltaTime)));
        c.x = Mathf.Lerp(c.x, buceo.x + 1.5f, 1f - Mathf.Exp(-1.2f * Time.deltaTime));
        camara.MoverSala(c);
    }

    void Salpicar(Vector3 o, int cuantas)
    {
        for (int i = 0; i < cuantas; i++)
        {
            float x = Random.Range(-1f, 1f);
            Color c = i % 3 == 0 ? Color.white : new Color(0f, 0.36f, 1f);
            PixelVolador.Lanzar(CinematicaTren.PixelBlanco, null, c, 0, 10, o + new Vector3(x * 0.6f, 0f, 0f), Vector3.one * (i % 2 == 0 ? 0.125f : 0.19f),
                                new Vector2(x * 3.5f, Random.Range(4f, 9f) * (1.2f - Mathf.Abs(x) * 0.6f)), Random.Range(0.7f, 1.1f));
        }
    }

    GameObject Signo()
    {
        Sonidos.Play(null, "enemigo_alerta");
        if (alerta == null) return null;
        var go = new GameObject("Susto");
        go.transform.position = obbyParado.position + Vector3.up * 1.25f;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = alerta;
        r.sortingOrder = 20;
        return go;
    }

    void Poner(Vector3 donde)
    {
        donde.z = obby.transform.position.z;
        obby.transform.position = donde;
        rb.position = donde;
        rb.linearVelocity = Vector2.zero;
        Physics2D.SyncTransforms();
    }

    IEnumerator Paneo(Vector3 a, Vector3 b, float dura)
    {
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            camara.MoverSala(Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / dura)));
            yield return null;
        }
        camara.MoverSala(b);
    }
}
