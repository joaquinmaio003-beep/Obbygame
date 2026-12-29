using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Rayo de sol que entra entre los arboles. Usa mezcla ADITIVA (suma luz sobre el fondo)
/// y "respira": late suave de intensidad y se balancea un poquito, como si el follaje
/// se moviera. Adentro se le mueven haces finitos y sombras de hojas (Vida). Cada rayo arranca con un desfase al azar para que no latan todos iguales.
///
/// Setup:
/// - GameObject con SpriteRenderer, sprite = Art/FX/lightshaft.
/// - Escalalo largo y finito, rotalo en diagonal (ej: Z entre -20 y -35).
/// - Order in Layer adelante de los troncos y arbustos del fondo (-16) y atras de las hojas de arriba (-14 y -13): -15.
/// - Agregale este script.
/// - (Opcional) Luz del piso: un hijo con Light 2D (Point) donde el rayo pega en el suelo.
///   La encuentra sola y late junto con el rayo.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class LightShaft : MonoBehaviour
{
    [Header("Color e intensidad")]
    [Tooltip("Color del rayo. Un blanco calido/amarillento queda natural.")]
    public Color shaftColor = new Color(1f, 0.95f, 0.75f, 1f);
    [Range(0f, 1f)]
    [Tooltip("Intensidad minima del latido.")]
    public float minIntensity = 0.22f;
    [Range(0f, 1f)]
    [Tooltip("Intensidad maxima del latido. Subilo para un sol mas fuerte.")]
    public float maxIntensity = 0.45f;
    [Tooltip("Que tan rapido late (ciclos por segundo). Bajo = mas calmo.")]
    public float pulseSpeed = 0.35f;

    [Header("Balanceo (follaje moviendose)")]
    [Tooltip("Cuantos grados se balancea. 0 = quieto.")]
    public float swayAngle = 1.5f;
    [Tooltip("Que tan rapido se balancea.")]
    public float swaySpeed = 0.25f;

    [Header("Desvanecer (fade)")]
    [Range(0f, 1f)]
    [Tooltip("Que parte del rayo, desde la punta de abajo, se va apagando de a poco. 0 = corta de golpe.")]
    public float fadeBottom = 0.4f;
    [Range(0f, 1f)]
    [Tooltip("Cuanto se apaga hacia los costados. 0 = bordes rectos, 1 = solo brilla el centro.")]
    public float fadeSides = 0.6f;

    [Header("Vida (haces y hojas)")]
    [Range(0f, 1f)]
    [Tooltip("Haces finitos que se corren despacio adentro del rayo, y sombras de hojas que pasan. 0 = quieto. No cambia cuanto brilla.")]
    public float vida = 0.7f;
    [Range(0f, 0.5f)]
    [Tooltip("Cuanto tiembla la luz del piso, como si pasaran hojas por arriba. 0 = quieta.")]
    public float hojasEnElPiso = 0.18f;

    [Header("De donde sale")]
    [Tooltip("Sigue para arriba hasta el techo que tenga encima o hasta salirse de la pantalla. Destildar si ya tiene el largo justo (la boca de una cueva).")]
    public bool hastaArriba = true;
    [Range(0f, 1f)]
    [Tooltip("El rayo pasa por atras de las hojas de arriba. Abajo, cerca del piso, otra luz mas suave les cae encima a Obby y a los soldados: cuanto brilla comparada con el rayo.")]
    public float sobreLosPersonajes = 0.5f;

    [Header("Luz del piso")]
    [Tooltip("Light 2D que ilumina el suelo donde pega el rayo; late junto con el. Vacio = la busca entre los hijos. La intensidad que le pongas es la que tiene con el rayo a medio latido.")]
    public Light2D floorLight;

    static Material sharedAdditive;   // un solo material para todos los rayos

    static readonly int s_fadeBottom = Shader.PropertyToID("_FadeBottom");
    static readonly int s_fadeSides = Shader.PropertyToID("_FadeSides");
    static readonly int s_vida = Shader.PropertyToID("_Vida");
    static readonly int s_semilla = Shader.PropertyToID("_Semilla");
    static readonly int s_largo = Shader.PropertyToID("_Largo");
    static readonly int s_corte = Shader.PropertyToID("_Corte");
    const float SaleDePantalla = 20f;   // cuanto sigue para arriba si no hay techo
    float largo = 1f;
    const int OrdenAdelante = 1;        // sobre Obby y los soldados, abajo del piso (2)
    const float AltoAdelante = 6.5f;    // hasta donde llega esa luz, desde la punta de abajo (2 van adentro del piso)
    SpriteRenderer adelante;
    MaterialPropertyBlock mpb;
    float fadePuestoAbajo = -1f, fadePuestoCostados = -1f, vidaPuesta = -1f;   // lo ultimo que se mando al shader

    SpriteRenderer sr;
    float baseZ;
    float seed;
    float floorBase;   // intensidad de la luz del piso puesta en el Inspector

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();

        if (sharedAdditive == null)
        {
            var sh = Shader.Find("Obby/SpriteAdditive");
            if (sh != null) sharedAdditive = new Material(sh);
        }
        if (sharedAdditive != null) sr.sharedMaterial = sharedAdditive;

        baseZ = transform.localEulerAngles.z;
        seed = Random.value * 10f;    // desfase para que cada rayo lata distinto

        if (floorLight == null) floorLight = GetComponentInChildren<Light2D>();
        if (floorLight != null) floorBase = floorLight.intensity;
    }

    // El dibujo termina en el aire: se lo alarga hasta el techo que tenga arriba o, si hay cielo, hasta salir de la
    // pantalla. Va en un hijo, asi el polvo queda donde estaba.
    void SeguirParaArriba()
    {
        if (sr.sprite == null || !hastaArriba) return;
        float alto = sr.sprite.bounds.size.y, escala = Mathf.Abs(transform.lossyScale.y);
        if (alto * escala < 0.1f) return;
        Vector2 arriba = transform.up, punta = (Vector2)transform.position + arriba * (alto * escala * 0.5f);
        int piso = LayerMask.GetMask("Grounded");
        if (Physics2D.OverlapPoint(punta, piso) != null) return;   // ya sale de adentro de un techo

        float sigue = SaleDePantalla;
        var h = Physics2D.Raycast(punta, arriba, SaleDePantalla, piso);
        if (h.collider != null && (h.rigidbody == null || h.rigidbody.bodyType == RigidbodyType2D.Static)) sigue = h.distance + 1.5f;   // se mete un poco: no se ve el borde
        largo = 1f + sigue / (alto * escala);

        var haz = Copia("Haz", sr.sortingOrder);
        haz.transform.localPosition = new Vector3(0f, alto * 0.5f * (largo - 1f), 0f);
        haz.transform.localScale = new Vector3(1f, largo, 1f);
        sr.enabled = false;
        sr = haz;
    }

    SpriteRenderer Copia(string nombre, int orden)
    {
        var c = new GameObject(nombre).AddComponent<SpriteRenderer>();
        c.transform.SetParent(transform, false);
        c.sprite = sr.sprite;
        c.sharedMaterial = sr.sharedMaterial;
        c.sortingLayerID = sr.sortingLayerID;
        c.sortingOrder = orden;
        c.flipX = sr.flipX;
        return c;
    }

    // Recien aca: en Awake el piso puede no tener todavia sus colliders.
    void Start()
    {
        LuzEnElPiso();
        if (hastaArriba && sobreLosPersonajes > 0f && sr.sortingOrder < OrdenAdelante && sr.sprite != null) adelante = Copia("Haz de adelante", OrdenAdelante);
        SeguirParaArriba();
    }

    // La luz del piso va justo donde pega el rayo.
    void LuzEnElPiso()
    {
        if (floorLight == null || !hastaArriba || sr.sprite == null) return;
        Vector2 abajo = -transform.up;
        float medio = sr.sprite.bounds.extents.y * Mathf.Abs(transform.lossyScale.y);
        var h = Physics2D.Raycast(transform.position, abajo, medio + 1f, LayerMask.GetMask("Grounded"));
        if (h.collider == null || h.distance < 0.5f) return;
        Vector3 p = h.point - abajo * 0.3f;
        p.z = floorLight.transform.position.z;
        floorLight.transform.position = p;
    }

    void Update()
    {
        // fade: solo se manda cuando cambia (asi se puede ajustar en vivo durante el Play)
        if (fadeBottom != fadePuestoAbajo || fadeSides != fadePuestoCostados || vida != vidaPuesta)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            sr.GetPropertyBlock(mpb);
            mpb.SetFloat(s_fadeBottom, fadeBottom);
            mpb.SetFloat(s_fadeSides, fadeSides);
            mpb.SetFloat(s_vida, vida);
            mpb.SetFloat(s_semilla, seed);
            mpb.SetFloat(s_largo, largo);
            sr.SetPropertyBlock(mpb);
            if (adelante != null)
            {
                mpb.SetFloat(s_largo, 1f);
                mpb.SetFloat(s_corte, AltoAdelante / (sr.sprite.bounds.size.y * Mathf.Abs(transform.lossyScale.y)));
                adelante.SetPropertyBlock(mpb);
                mpb.SetFloat(s_corte, 0f);
            }
            fadePuestoAbajo = fadeBottom;
            fadePuestoCostados = fadeSides;
            vidaPuesta = vida;
        }

        // latido suave de intensidad
        float t = (Mathf.Sin((Time.time + seed) * pulseSpeed * Mathf.PI * 2f) + 1f) * 0.5f;
        Color c = shaftColor;
        c.a = Mathf.Lerp(minIntensity, maxIntensity, t);
        sr.color = c;
        if (adelante != null) adelante.color = new Color(c.r, c.g, c.b, c.a * sobreLosPersonajes);

        // la luz del piso sube y baja en la MISMA proporcion que el rayo
        // (a medio latido queda justo en la intensidad que tiene en el Inspector)
        if (floorLight != null)
        {
            float medio = (minIntensity + maxIntensity) * 0.5f;
            float hojas = 1f + (Mathf.PerlinNoise(Time.time * 0.55f, seed * 3f) - 0.5f) * 2f * hojasEnElPiso;
            floorLight.intensity = (medio > 0f ? floorBase * (c.a / medio) : floorBase) * hojas;
        }

        // balanceo apenas perceptible
        if (swayAngle > 0f)
        {
            float s = Mathf.Sin((Time.time + seed) * swaySpeed * Mathf.PI * 2f) * swayAngle;
            transform.localRotation = Quaternion.Euler(0f, 0f, baseZ + s);
        }
    }
}
