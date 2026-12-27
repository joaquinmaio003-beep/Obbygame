using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// EL TECHO DEL TREN: una pelea de camara quieta. hay que aguantar un minuto y medio (el reloj va arriba en el medio).
/// Va por RONDAS, una atras de otra:
/// 1) Caen del cielo 2 o 3 navecitas y se quedan flotando y disparandole a Obby. A veces tambien vienen
///    soldados: saltan desde atras del tren, o vienen parados arriba de una navecita y se tiran al techo.
///    Alguna navecita, al azar, se tira en picada contra Obby o cruza el techo a la carga. Si agarran a un
///    soldado, sale volando.
/// 2) A los 10 segundos titila un aviso rojo en el borde derecho y pasa un CARTEL que empuja a todos afuera de la
///    pantalla: navecitas y soldados. Obby lo tiene que esquivar: por el hueco que deja (saltando o quedandose abajo).
/// Cada ronda es un poco mas dificil. Al terminar el tiempo arranca la cinematica del final.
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
    public float navecitaFps = 8f;
    [Tooltip("Carteles parados en el techo: se saltan.")]
    public Sprite[] cartelesBajos;
    [Tooltip("Carteles que cuelgan de arriba.")]
    public Sprite[] cartelesAltos;

    [Header("El tiempo")]
    [Tooltip("Segundos que hay que aguantar.")]
    public float duracion = 90f;
    [Tooltip("El texto del reloj, arriba en el medio.")]
    public TMP_Text reloj;

    [Header("Cada ronda")]
    [Tooltip("Segundos desde que caen las navecitas hasta que aparece el aviso del cartel.")]
    public float ronda = 10f;
    [Tooltip("Cuantas navecitas caen: minimo y maximo.")]
    public Vector2Int navecitas = new Vector2Int(2, 3);
    [Tooltip("Segundos entre tiro y tiro de cada navecita: en la primera ronda y al final.")]
    public Vector2 cadaTiro = new Vector2(3.4f, 2.2f);
    [Tooltip("La bala que tiran.")]
    public GameObject bala;
    public AudioClip tiroSound;

    [Header("Caida suicida")]
    [Range(0f, 1f), Tooltip("Que tan seguido, en una ronda, una de las navecitas se tira en picada contra Obby (en la primera nunca).")]
    public float suicida = 0.6f;
    [Tooltip("Velocidad de la picada.")]
    public float velocidadPicada = 15f;

    [Header("Carga por el techo")]
    [Range(0f, 1f), Tooltip("Que tan seguido, en una ronda, una de las navecitas baja y cruza el techo a la carrera (en la primera nunca).")]
    public float carga = 0.5f;
    [Tooltip("Velocidad de la carga.")]
    public float velocidadCarga = 11f;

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
    public float aviso = 1.2f;
    [Tooltip("Velocidad con la que viene: en la primera ronda y al final.")]
    public Vector2 velocidad = new Vector2(11f, 15f);

    [Header("Lugar")]
    [Tooltip("Centro de la camara mientras dura.")]
    public Transform centroCamara;
    public float tamanoCamara = 6f;
    [Tooltip("Las paredes invisibles de los costados (se prenden solas).")]
    public Collider2D[] paredes;
    [Tooltip("Altura del techo, respecto de este objeto.")]
    public float alturaTecho;

    [Tooltip("La cinematica del final: la montana, el salto y el agua.")]
    public CinematicaFinalTren final;
    [Tooltip("Algo extra que quieras que pase cuando aguanto todo el tiempo (opcional).")]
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
    bool andando, hayCartel;
    float t;
    int segundosPuestos = -1;

    /// <summary>De 0 a 1: cuanto del tiempo ya paso.</summary>
    public float Avance => duracion <= 0f ? 1f : Mathf.Clamp01(t / duracion);
    public bool Andando => andando;

    void Awake()
    {
        Paredes(false);
        if (reloj != null) reloj.enabled = false;
    }

    /// <summary>La camara se queda quieta mirando el techo.</summary>
    public void PonerCamara(CameraFollow2D c)
    {
        if (c != null && centroCamara != null) c.EntrarASala(new Bounds(centroCamara.position, Vector3.zero), tamanoCamara);
    }

    /// <summary>Arranca el reloj y empiezan a venir. Lo llama SubidaAlTecho.</summary>
    public void Empezar(PlayerController2D quien)
    {
        control = quien;
        obby = quien.transform;
        vidas = quien.GetComponent<PlayerRespawn>();
        cuerpo = quien.GetComponent<Collider2D>();
        cam = Camera.main;
        Paredes(true);
        t = 0f;
        andando = true;
        if (reloj != null) reloj.enabled = true;
        StartCoroutine(Pelea());
    }

    void Paredes(bool si)
    {
        if (paredes == null) return;
        foreach (var p in paredes) if (p != null) p.enabled = si;
    }

    void Update()
    {
        if (!andando) return;
        t += Time.deltaTime;
        PonerReloj();

        // los que ya murieron se sacan del todo (si no, volverian al reponer el nivel)
        for (int i = soldados.Count - 1; i >= 0; i--)
        {
            var s = soldados[i];
            if (s != null && s.gameObject.activeSelf) continue;
            if (s != null) Destroy(s.gameObject);
            soldados.RemoveAt(i);
        }
    }

    void PonerReloj()
    {
        if (reloj == null) return;
        int s = Mathf.CeilToInt(Mathf.Max(0f, duracion - t));
        if (s == segundosPuestos) return;
        segundosPuestos = s;
        reloj.text = (s / 60) + ":" + (s % 60).ToString("00");
    }

    float Borde => cam.transform.position.x + cam.orthographicSize * cam.aspect;
    float Arriba => cam.transform.position.y + cam.orthographicSize;
    float Techo => transform.position.y + alturaTecho;

    // ---- las rondas ----

    IEnumerator Pelea()
    {
        yield return new WaitForSeconds(1.2f);   // un respiro al arrancar
        for (int numero = 0; duracion - t > 5f; numero++)
        {
            LlegarNavecitas(numero);
            // la ultima ronda se acorta para que el cartel pase justo cuando se termina el tiempo
            float hasta = Mathf.Min(t + ronda, duracion - aviso);
            while (t < hasta) yield return null;
            yield return Cartel();
            yield return new WaitForSeconds(0.6f);
        }
        while (t < duracion) yield return null;
        yield return Terminar();
    }

    IEnumerator Terminar()
    {
        andando = false;
        yield return new WaitForSeconds(0.8f);
        if (reloj != null) reloj.enabled = false;
        alTerminar?.Invoke();
        if (final != null && final.Empezar(control)) Paredes(false);
    }

    /// <summary>Gana de una: se van todos y arranca el final. Lo usa el truco de prueba (TrucoTren).</summary>
    public void GanarYa()
    {
        if (!andando) return;
        StopAllCoroutines();
        Limpiar();
        foreach (var s in senales) s.enabled = false;
        StartCoroutine(Terminar());
    }

    void LlegarNavecitas(int numero)
    {
        int cuantas = Random.Range(navecitas.x, navecitas.y + 1);
        int vienen = numero > 0 && Random.value < probabilidad ? Random.Range(1, maximo + 1) : 0;
        float cada = Mathf.Lerp(cadaTiro.x, cadaTiro.y, Avance);
        float carril = 2f * MedioAncho / cuantas;   // cada una en su pedazo de cielo: no se enciman

        for (int i = 0; i < cuantas; i++)
        {
            var n = new GameObject("Navecita").AddComponent<NavecitaDelTecho>();
            n.transform.SetParent(transform, true);
            float x = transform.position.x - MedioAncho + carril * (i + 0.5f) + Random.Range(-0.2f, 0.2f) * carril;
            n.Preparar(navecita, navecitaTira, navecitaCae, navecitaFps, new Vector2(x, Techo + Random.Range(4.7f, 6.2f)), Arriba + 2f, carril * 0.2f,
                       Random.Range(0f, 1.4f), bala, tiroSound, cada, obby, this);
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
        if (numero > 0 && Random.value < suicida)
            naves[primera + cualPica].TirarseEn(Random.Range(4f, 7.5f), velocidadPicada, Techo, vidas, cuerpo);
        if (numero > 0 && cuantas > 1 && Random.value < carga)
            naves[primera + (cualPica + Random.Range(1, cuantas)) % cuantas].CargarEn(Random.Range(2.5f, 4.5f), velocidadCarga, Techo,
                                                                                     2f * cam.transform.position.x - Borde, Borde, vidas, cuerpo);
        // los demas saltan desde atras del tren
        for (; vienen > 0 && Hay(desdeAbajo); vienen--) StartCoroutine(SaltarDesdeAbajo(Random.Range(1.5f, 5f)));
    }

    static bool Hay(GameObject[] lista) => lista != null && lista.Length > 0;

    IEnumerator SaltarDesdeAbajo(float espera)
    {
        yield return new WaitForSeconds(espera);
        if (hayCartel || !andando) yield break;   // ya viene el cartel: que no aparezca justo ahi
        // lejos de Obby: que no le aparezca encima
        float x = transform.position.x + Random.Range(-MedioAncho, MedioAncho);
        if (Mathf.Abs(x - obby.position.x) < 3f)
            x = obby.position.x + (obby.position.x > transform.position.x ? -1f : 1f) * Random.Range(3f, 5f);
        // arranca parado atras del vagon, que lo tapa entero: recien se lo ve cuando asoma por arriba del techo
        var s = Crear(desdeAbajo, new Vector3(x, Techo, 0f));
        if (s == null) yield break;
        float pies = s.Cuerpo.bounds.min.y;
        s.transform.position += Vector3.up * (Techo - EscondidoAbajo - pies);
        Physics2D.SyncTransforms();
        if (s is WarriorEnemy g) g.EntrarDeAtras(Techo + 1.1f, -1);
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
    bool Alcanzable(EnemigoBase s) => s != null && !s.Muerto && s.enabled && s.gameObject.activeSelf
                                      && Mathf.Abs(s.Cuerpo.bounds.min.y - Techo) < 0.6f;

    void Tirar(EnemigoBase s, bool muere)
    {
        float lado = s.transform.position.x >= obby.position.x ? 1f : -1f;   // siempre mas lejos de Obby
        float medio = transform.position.x;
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
