using UnityEngine;

/// <summary>
/// PAISAJE CON PROFUNDIDAD: capas de dibujos (nubes, lomas, bosque) que se repiten sin fin alrededor de la
/// camara. Las de lejos casi no se mueven y las de cerca pasan rapido.
/// - 'Velocidad' las hace correr solas (el paisaje que se ve desde el tren, o las nubes).
/// - 'Paralaje' las hace acompanar a la camara (1 = pegada, lejisimos; 0 = fija en el lugar).
/// - 'Relleno' tapa con un color liso lo que queda debajo de la capa: no se ven los troncos por abajo.
/// - 'Neblina' es un degrade del color del horizonte por delante de la capa: la aleja.
/// Todo queda detras del nivel (usa Orden y los dos siguientes).
/// </summary>
public class PaisajeEnMovimiento : MonoBehaviour
{
    [System.Serializable]
    public class Capa
    {
        public string nombre;
        [Tooltip("Los dibujos de la capa: a cada copia le toca uno al azar.")]
        public Sprite[] dibujos;
        [Tooltip("Altura donde apoya el dibujo (su borde de abajo), respecto de este objeto.")]
        public float altura;
        [Tooltip("Cuanto sube o baja cada copia al azar (las nubes).")]
        public float alturaAzar;
        public float escala = 1f;
        [Tooltip("Cuanto cambia el tamano de cada copia (0.2 = hasta un 20% mas grande o mas chica).")]
        [Range(0f, 0.6f)] public float escalaAzar;
        [Range(0f, 1f)] public float alfa = 1f;
        [Tooltip("Distancia entre una copia y la siguiente. 0 = pegadas (para el piso).")]
        public float separacion;
        [Tooltip("Cuanto se corre cada copia al azar, para que no queden parejas.")]
        public float azar;
        [Tooltip("Unidades por segundo que corre sola. Las de lejos, mas lentas.")]
        public float velocidad;
        [Range(0f, 1f)] public float paralaje;
        public int orden = -15;
        [Tooltip("Color liso de 'Relleno Desde' para abajo. Transparente = sin relleno.")]
        public Color relleno = Color.clear;
        public float rellenoDesde;
        [Tooltip("Degrade por delante de la capa: este color abajo y transparente arriba. Transparente = sin neblina.")]
        public Color neblina = Color.clear;
        public float neblinaAbajo, neblinaArriba;

        [System.NonSerialized] public Transform[] copias;
        [System.NonSerialized] public float[] corrida, subida;
        [System.NonSerialized] public float paso, corrio;
        [System.NonSerialized] public Transform grupo;   // sube y baja con la camara
    }

    public Capa[] capas;
    [Tooltip("Cuanto cubre a lo ancho alrededor de la camara. Tiene que ser mas que lo que ve.")]
    public float ancho = 28f;
    [Tooltip("Se ve solo si la camara esta a menos de esto (a lo ancho) de este objeto.")]
    public float alcance = 60f;
    [Tooltip("Vacio = el de siempre, le llega la luz del nivel. En la salida de la cueva va uno sin luz: afuera es de dia aunque adentro este oscuro.")]
    public Material material;

    /// <summary>1 = corre normal, 0 = quieto (las nubes siguen igual). Lo usa la cinematica del final del tren.</summary>
    public float Ritmo { get; set; } = 1f;

    Camera cam;
    float camY0;
    bool medido, visible = true;

    void Start()
    {
        cam = Camera.main;
        foreach (var c in capas) Armar(c);
    }

    void Armar(Capa c)
    {
        c.grupo = new GameObject(string.IsNullOrEmpty(c.nombre) ? "Capa" : c.nombre).transform;
        c.grupo.SetParent(transform, false);
        c.copias = new Transform[0];

        if (c.dibujos != null && c.dibujos.Length > 0 && c.dibujos[0] != null)
        {
            float suAncho = c.dibujos[0].bounds.size.x * c.escala;
            c.paso = c.separacion > 0f ? c.separacion : suAncho;
            int n = Mathf.CeilToInt((ancho + suAncho * (1f + c.escalaAzar) + c.azar * 2f) / c.paso) + 1;
            c.copias = new Transform[n];
            c.corrida = new float[n];
            c.subida = new float[n];
            c.corrio = c.velocidad != 0f || c.azar > 0f ? Random.Range(0f, c.paso * n) : 0f;
            for (int i = 0; i < n; i++)
            {
                var dibujo = c.dibujos[Random.Range(0, c.dibujos.Length)];
                float e = c.escala * (1f + Random.Range(-c.escalaAzar, c.escalaAzar));
                var sr = Dibujar(c, dibujo, c.orden, new Color(1f, 1f, 1f, c.alfa));
                sr.flipX = c.azar > 0f && Random.value < 0.5f;
                sr.transform.localScale = new Vector3(e, e, 1f);
                c.copias[i] = sr.transform;
                c.corrida[i] = Random.Range(-c.azar, c.azar);
                c.subida[i] = c.altura - dibujo.bounds.min.y * e + Random.Range(-c.alturaAzar, c.alturaAzar);
            }
        }

        const float Fondo = 30f;   // hasta donde baja el relleno
        if (c.relleno.a > 0f)
            Franja(Dibujar(c, CinematicaTren.PixelBlanco, c.orden + 1, c.relleno), c.rellenoDesde - Fondo, c.rellenoDesde);
        if (c.neblina.a > 0f && c.neblinaArriba > c.neblinaAbajo)
            Franja(Dibujar(c, Degrade, c.orden + 2, c.neblina), c.neblinaAbajo, c.neblinaArriba);
    }

    SpriteRenderer Dibujar(Capa c, Sprite s, int orden, Color color)
    {
        var go = new GameObject("Dibujo");
        go.transform.SetParent(c.grupo, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = color;
        sr.sortingOrder = orden;
        if (material != null) sr.sharedMaterial = material;
        return sr;
    }

    void Franja(SpriteRenderer sr, float abajo, float arriba)
    {
        sr.transform.localPosition = new Vector3(0f, (abajo + arriba) * 0.5f, 0f);
        sr.transform.localScale = new Vector3((ancho + 20f) / sr.sprite.bounds.size.x, (arriba - abajo) / sr.sprite.bounds.size.y, 1f);
    }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 v = cam.transform.position;
        bool ahora = Mathf.Abs(v.x - transform.position.x) < alcance;
        if (ahora != visible)
        {
            visible = ahora;
            foreach (var c in capas) c.grupo.gameObject.SetActive(visible);
        }
        if (!visible) return;
        if (!medido) { medido = true; camY0 = v.y; }

        foreach (var c in capas)
        {
            // el grupo va siempre centrado en la camara; lo que corre son las copias
            c.grupo.position = new Vector3(v.x, transform.position.y + (v.y - camY0) * c.paralaje, transform.position.z);
            if (c.copias.Length == 0) continue;
            float vuelta = c.paso * c.copias.Length;
            c.corrio = Mathf.Repeat(c.corrio + c.velocidad * (c.velocidad < 0.8f ? 1f : Ritmo) * Time.deltaTime, vuelta);
            float corre = c.corrio + v.x * (1f - c.paralaje);
            for (int i = 0; i < c.copias.Length; i++)
            {
                float x = Mathf.Repeat(i * c.paso - corre, vuelta) - vuelta * 0.5f + c.corrida[i];
                c.copias[i].localPosition = new Vector3(x, c.subida[i], 0f);
            }
        }
    }

    static Sprite s_degrade;
    /// <summary>Un degrade de 1x1 unidad hecho por codigo: opaco abajo, transparente arriba.</summary>
    public static Sprite Degrade
    {
        get
        {
            if (s_degrade != null) return s_degrade;
            const int N = 64;
            var t = new Texture2D(1, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
            {
                float a = 1f - y / (N - 1f);
                t.SetPixel(0, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
            t.Apply();
            s_degrade = Sprite.Create(t, new Rect(0, 0, 1, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);   // mide 1/64 x 1 unidad
            return s_degrade;
        }
    }
}
