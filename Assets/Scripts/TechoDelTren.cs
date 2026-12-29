using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// EL TECHO DEL TREN: Obby persigue al soldado de la baliza corriendo por los techos (ver TechoDelTren.Persecucion).
/// Mientras corre, todo el tiempo:
/// 1) Caen del cielo 2 o 3 navecitas y se quedan flotando y disparandole a Obby. A veces tambien vienen
///    soldados: saltan desde atras del tren, o vienen parados arriba de una navecita y se tiran al techo.
///    Alguna navecita, al azar, se tira en picada contra Obby o cruza el techo a la carga. Si agarran a un
///    soldado, sale volando.
/// 2) Uno atras del otro, titila un aviso rojo en el borde derecho y pasa un CARTEL que empuja a todos afuera de la
///    pantalla: navecitas y soldados. Obby lo tiene que esquivar: por el hueco que deja (saltando o quedandose abajo).
/// Cuanto mas avanza, mas dificil. Cuando alcanza al soldado arranca la cinematica del final.
///
/// DIBUJOS: arrastralos a Navecita, Carteles Bajos y Carteles Altos. Mientras esten vacios usa rectangulos
/// de color, para probar. Va en el Nivel 9. La arranca SubidaAlTecho cuando Obby ya esta arriba.
/// </summary>
public partial class TechoDelTren : MonoBehaviour
{
    [Header("Dibujos (vacio = rectangulos de color para probar)")]
    [Tooltip("La navecita flotando, en orden (en loop). Dibujada mirando a la derecha.")]
    public Sprite[] navecita;
    [Tooltip("Tirando, una vez por tiro: la bala sale en el tercer cuadro. Vacio = sigue con la de flotar.")]
    public Sprite[] navecitaTira;
    [Tooltip("Cayendo del cielo (en loop). Vacio = la de flotar.")]
    public Sprite[] navecitaCae;
    [Tooltip("Tirandose en picada o a la carga, con la espada (en loop). Vacio = la de flotar.")]
    public Sprite[] navecitaAtaca;
    [Tooltip("El fuego de la cola, en loop: el de siempre, y el grande para cuando frena al llegar o ataca. Vacio = sin fuego.")]
    public Sprite[] navecitaFuego;
    public Sprite[] navecitaFuegoFuerte;
    [Tooltip("La torreta, apuntando a la derecha: quieta, cargando, a punto, culatazo y volviendo. Vacio = tira por la boca del caballo.")]
    public Sprite[] torreta;
    [Tooltip("El fogonazo del tiro, una vez, para la derecha.")]
    public Sprite[] fogonazo;
    public float navecitaFps = 8f;
    [Tooltip("Carteles parados en el techo: se saltan.")]
    public Sprite[] cartelesBajos;
    [Tooltip("Carteles que cuelgan de arriba.")]
    public Sprite[] cartelesAltos;

    [Header("Cada tanda")]
    [Tooltip("Cuantas navecitas caen: minimo y maximo.")]
    public Vector2Int navecitas = new Vector2Int(2, 3);
    [Tooltip("Cuantas puede haber a la vez, como mucho.")]
    public int navecitasJuntas = 4;
    [Tooltip("Segundos entre tiro y tiro de cada navecita: en la primera ronda y al final.")]
    public Vector2 cadaTiro = new Vector2(2.4f, 1.6f);
    [Tooltip("La bala que tiran.")]
    public GameObject bala;
    public AudioClip tiroSound;

    [Header("Caida suicida")]
    [Range(0f, 1f), Tooltip("Que tan seguido, en una ronda, una de las navecitas se tira en picada contra Obby (en la primera nunca).")]
    public float suicida = 0.6f;
    [Tooltip("Velocidad de la picada.")]
    public float velocidadPicada = 18f;

    [Header("Carga por el techo")]
    [Range(0f, 1f), Tooltip("Que tan seguido, en una ronda, una de las navecitas baja y cruza el techo a la carrera (en la primera nunca).")]
    public float carga = 0.5f;
    [Tooltip("Velocidad de la carga.")]
    public float velocidadCarga = 14f;

    [Header("Soldados")]
    [Tooltip("Los que saltan desde atras del tren (con WarriorEnemy).")]
    public GameObject[] desdeAbajo;
    [Tooltip("Los que vienen arriba de una navecita y se tiran al techo.")]
    public GameObject[] enNavecita;
    [Range(0f, 1f), Tooltip("Que tan seguido vienen soldados en una ronda (en la primera nunca).")]
    public float probabilidad = 0.7f;
    [Tooltip("Cuantos como mucho por ronda.")]
    public int maximo = 2;

    [Header("El cartel")]
    [Tooltip("Segundos de aviso antes de que aparezca.")]
    public float aviso = 0.65f;
    [Tooltip("Velocidad con la que viene: en la primera ronda y al final.")]
    public Vector2 velocidad = new Vector2(17f, 23f);

    [Header("Lugar")]
    [Tooltip("Centro de la camara mientras dura.")]
    public Transform centroCamara;
    public float tamanoCamara = 6f;
    [Tooltip("Las paredes invisibles de los costados (se prenden y se mueven solas).")]
    public Collider2D paredAtras;
    public Collider2D paredAdelante;
    [Tooltip("Altura del techo, respecto de este objeto.")]
    public float alturaTecho;

    [Tooltip("La cinematica del final: la montana, el salto y el agua.")]
    public CinematicaFinalTren final;
    [Tooltip("Algo extra que quieras que pase cuando lo alcanza (opcional).")]
    public UnityEvent alTerminar;

    const float MedioAncho = 7.5f;                    // de punta a punta de lo que ocupan navecitas y soldados
    const float EscondidoAbajo = 2.2f;                // cuanto mas abajo del techo tiene los pies el que espera atras del vagon
    const float AltoBajo = 1.2f;                      // el cartel que se salta (de prueba)
    const float HuecoSaltando = 4.3f, HuecoAbajo = 1.15f;   // desde donde empieza el de arriba en cada caso

    readonly List<NavecitaDelTecho> naves = new();
    readonly List<EnemigoBase> soldados = new();
    class Empujado { public Transform t; public GameObject quien; public float atras, giro, fase; public Vector3 base0; }
    readonly List<Empujado> empujados = new();        // los que se esta llevando el cartel
    readonly List<SpriteRenderer> partes = new();     // los pedazos del cartel que esta pasando
    readonly List<SpriteRenderer> senales = new();
    PlayerRespawn vidas;
    PlayerController2D control;
    Transform obby;
    Collider2D cuerpo;
    Camera cam;
    bool andando;

    public bool Andando => andando;

    void Awake()
    {
        Paredes(false);
    }

    /// <summary>Arranca la persecucion. Lo llama SubidaAlTecho.</summary>
    public void Empezar(PlayerController2D quien)
    {
        control = quien;
        obby = quien.transform;
        vidas = quien.GetComponent<PlayerRespawn>();
        cuerpo = quien.GetComponent<Collider2D>();
        cam = Camera.main;
        arranco = obby.position.x;
        camAntes = centroX = cam.transform.position.x;
        MoverParedes();
        Paredes(true);
        andando = true;
        StartCoroutine(Persecucion());
    }

    void Paredes(bool si)
    {
        if (paredAtras != null) paredAtras.enabled = si;
        if (paredAdelante != null) paredAdelante.enabled = si;
    }

    void Update()
    {
        if (!andando) return;
        Acompanar();
        MoverParedes();

        // los que ya murieron se sacan del todo (si no, volverian al reponer el nivel)
        for (int i = soldados.Count - 1; i >= 0; i--)
        {
            var s = soldados[i];
            if (s != null && s.gameObject.activeSelf) continue;
            if (s != null) Destroy(s.gameObject);
            soldados.RemoveAt(i);
        }
    }

    float Borde => cam.transform.position.x + cam.orthographicSize * cam.aspect;
    float Arriba => cam.transform.position.y + cam.orthographicSize;
    float Techo => transform.position.y + alturaTecho;

    // ---- las rondas ----

    IEnumerator Terminar()
    {
        andando = false;
        Limpiar();
        foreach (var s in senales) s.enabled = false;
        control.BloquearControl(this, true);   // lo alcanzo: desde aca es todo cinematica
        control.MoverSolo = 0f;
        yield return new WaitForSeconds(0.3f);
        ClavarCamara();
        alTerminar?.Invoke();
        if (final != null) final.soldado = actor;
        if (final != null && final.Empezar(control)) Paredes(false);
    }

    /// <summary>Gana de una: se van todos y arranca el final. Lo usa el truco de prueba (TrucoTren).</summary>
    public void GanarYa()
    {
        if (!andando) return;
        StopAllCoroutines();
        Limpiar();
        foreach (var s in senales) s.enabled = false;
        // como si ya hubiera llegado hasta el soldado (que capaz todavia venia corriendo: se frena y aparece en su lugar)
        SoldadoListo();
        if (CameraFollow2D.Principal != null) CameraFollow2D.Principal.SoltarFoco();
        Paredes(false);
        obby.position = new Vector3(loAlcanza, Techo + 0.7f, obby.position.z);
        var rb = obby.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = obby.position; rb.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
        PonerCamara(CameraFollow2D.Principal);
        StartCoroutine(Terminar());
    }

    void LlegarNavecitas(int numero)
    {
        naves.RemoveAll(n => n == null);
        int cuantas = Mathf.Min(Random.Range(navecitas.x, navecitas.y + 1), navecitasJuntas - naves.Count);
        if (cuantas < 0) cuantas = 0;
        int vienen = numero > 0 && Random.value < probabilidad ? Random.Range(1, maximo + 1) : 0;
        float cada = Mathf.Lerp(cadaTiro.x, cadaTiro.y, Avance);
        float carril = 2f * MedioAncho / Mathf.Max(1, cuantas);   // cada una en su pedazo de cielo: no se enciman

        for (int i = 0; i < cuantas; i++)
        {
            var n = new GameObject("Navecita").AddComponent<NavecitaDelTecho>();
            n.transform.SetParent(transform, true);
            float x = centroX - MedioAncho + carril * (i + 0.5f) + Random.Range(-0.2f, 0.2f) * carril;
            n.Preparar(navecita, navecitaTira, navecitaCae, navecitaFps, new Vector2(x, Techo + Random.Range(4.7f, 6.2f)), Arriba + 2f, carril * 0.2f,
                       Random.Range(0f, 0.5f), bala, tiroSound, cada, obby, this);
            naves.Add(n);

            // algun soldado viene parado arriba
            if (vienen > 0 && Hay(enNavecita) && Random.value < 0.5f)
            {
                vienen--;
                var s = Crear(enNavecita, n.transform.position);
                if (s != null) n.Llevar(s);
            }
        }
        // los ataques especiales: a dos navecitas distintas
        int primera = naves.Count - cuantas, cualPica = Random.Range(0, cuantas);
        if (cuantas > 0 && numero > 0 && Random.value < suicida)
            naves[primera + cualPica].TirarseEn(Random.Range(0.7f, 1.3f), velocidadPicada, Techo, vidas, cuerpo);
        if (numero > 0 && cuantas > 1 && Random.value < carga)
            naves[primera + (cualPica + Random.Range(1, cuantas)) % cuantas].CargarEn(Random.Range(0.2f, 0.6f), velocidadCarga, Techo,
                                                                                     2f * cam.transform.position.x - Borde, Borde, vidas, cuerpo);
        // los demas saltan desde atras del tren
        for (; vienen > 0 && Hay(desdeAbajo); vienen--) StartCoroutine(SaltarDesdeAbajo(Random.Range(0f, 1.2f)));
    }

    static bool Hay(GameObject[] lista) => lista != null && lista.Length > 0;

    IEnumerator SaltarDesdeAbajo(float espera)
    {
        yield return new WaitForSeconds(espera);
        if (!andando) yield break;
        // adelante de Obby, que viene corriendo: con lugar para verlo
        float x = ConTecho(Mathf.Min(obby.position.x + Random.Range(8f, 11f), loAlcanza + 2f));
        // arranca parado atras del vagon, que lo tapa entero: recien se lo ve cuando asoma por arriba del techo
        var s = Crear(desdeAbajo, new Vector3(x, Techo, 0f));
        if (s == null) yield break;
        if (s.Treparse(Techo, -1)) yield break;   // se trepa por el borde de atras; sin ese dibujo, salta
        float pies = s.Cuerpo.bounds.min.y;
        s.transform.position += Vector3.up * (Techo - EscondidoAbajo - pies);
        Physics2D.SyncTransforms();
        if (s is WarriorEnemy g) g.EntrarDeAtras(Techo + 1.1f, -1);
    }

    // Un lugar con techo para agarrarse: si cae justo en la union de dos vagones, un poco mas adelante.
    float ConTecho(float x)
    {
        for (float corre = 0f; corre < 3f; corre += 0.6f)
            if (HayTecho(x + corre - 0.6f) && HayTecho(x + corre + 0.6f)) return x + corre;
        return x;
    }

    bool HayTecho(float x)
    {
        var h = Physics2D.Raycast(new Vector2(x, Techo + 0.5f), Vector2.down, 0.8f, LayerMask.GetMask("Grounded"));
        return h.collider != null && Mathf.Abs(h.point.y - Techo) < 0.25f;
    }

    EnemigoBase Crear(GameObject[] lista, Vector3 donde)
    {
        var prefab = lista[Random.Range(0, lista.Length)];
        if (prefab == null) return null;
        var go = Instantiate(prefab, donde, Quaternion.identity);
        var s = go.GetComponent<EnemigoBase>();
        if (s == null) { Debug.LogWarning("TechoDelTren: " + prefab.name + " no es un soldado.", this); Destroy(go); return null; }
        s.sleepDistance = 0f;
        s.maxDropHeight = 0.5f;   // que no se baje solo del techo
        if (s is WarriorEnemy g) { g.detectRange = 30f; g.MantenerDistancia(1.2f); }
        Physics2D.SyncTransforms();
        soldados.Add(s);
        return s;
    }

    // ---- soldados que salen volando ----

    /// <summary>Se estrello una navecita: al que agarra de lleno lo mata, a los de al lado los tira. Todos para el lado contrario a Obby.</summary>
    public void Explosion(Vector2 donde)
    {
        foreach (var s in soldados)
        {
            if (!Alcanzable(s)) continue;
            float d = Mathf.Abs(s.transform.position.x - donde.x);
            if (d < 1.3f) Tirar(s, true);
            else if (d < 2.8f) Tirar(s, false);
        }
    }

    /// <summary>Pasa una navecita en carga por esta altura del techo: se lleva por delante a los soldados.</summary>
    public void Atropellar(float x)
    {
        foreach (var s in soldados)
            if (Alcanzable(s) && Mathf.Abs(s.transform.position.x - x) < 1.5f) Tirar(s, Random.value < 0.5f);
    }

    // Vivo, suelto (no arriba de una navecita ni ya volando) y parado en el techo.
    bool Alcanzable(EnemigoBase s) => s != null && !s.Muerto && s.enabled && s.gameObject.activeSelf && !s.Escondido
                                      && Mathf.Abs(s.Cuerpo.bounds.min.y - Techo) < 0.6f;

    void Tirar(EnemigoBase s, bool muere)
    {
        float lado = s.transform.position.x >= obby.position.x ? 1f : -1f;   // siempre mas lejos de Obby
        float medio = centroX;
        s.SalirVolando(new Vector2(lado * Random.Range(6f, 8f), Random.Range(8f, 10f)), muere, medio - MedioAncho - 1f, medio + MedioAncho + 1.5f);
        Sonidos.Play(null, "pina_impacto", 0.7f);
    }

    void OnDrawGizmos()
    {
        if (centroCamara == null) return;
        Gizmos.color = new Color(0.3f, 0.8f, 1f);
        Gizmos.DrawWireCube(centroCamara.position, new Vector3(tamanoCamara * 2f * 16f / 9f, tamanoCamara * 2f, 0f));
    }
}
