using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// AMBIENTE DE CUEVA: eco en los sonidos, gotas que caen del techo, polvo flotando en el aire y
/// brillos en los minerales. Todo hecho con codigo y pixelitos de un color (ningun dibujo nuevo).
/// Los pixeles usan la misma luz que los bloques: en lo oscuro casi no se ven y cerca de la
/// linterna de Obby o de los hongos se notan.
///
/// Se crea solo en los niveles de cueva (los que tienen la linterna de Obby prendida). Si queres
/// cambiar algo, ponelo a mano en un objeto de la escena y ajustalo: ahi ya no se crea otro.
/// Partes: este archivo (eco y polvo) y AmbienteCueva.Gotas.cs (gotas y brillos).
/// </summary>
public partial class AmbienteCueva : MonoBehaviour
{
    [Header("Eco")]
    [Tooltip("Los sonidos hacen eco (la musica no).")]
    public bool eco = true;
    [Tooltip("Que tanto eco: Cave es una cueva grande, StoneCorridor un pasillo de piedra.")]
    public AudioReverbPreset tipoDeEco = AudioReverbPreset.StoneCorridor;

    [Header("Polvo flotando")]
    public bool polvo = true;
    [Tooltip("Cuantas motas hay alrededor de la camara.")]
    public int cantidadPolvo = 45;
    public Color colorPolvo = new Color(0.75f, 0.85f, 1f, 1f);
    [Tooltip("Velocidad con la que flotan (unidades por segundo).")]
    public float velocidadPolvo = 0.12f;

    [Header("Tamano de los pixeles")]
    [Tooltip("Lo que mide un pixel del juego (los bloques de la cueva son de 16 pixeles por unidad).")]
    public float pixel = 1f / 16f;

    static Sprite s_pixel;   // un cuadradito blanco de 1x1, hecho por codigo
    Material material;       // el mismo de los bloques (con luz)
    int capaDibujo, ordenBloques;
    Camera cam;
    LayerMask piso;

    /// <summary>Lo crea si en la escena no hay uno (lo llama la linterna de Obby).</summary>
    public static void Asegurar()
    {
        if (FindFirstObjectByType<AmbienteCueva>() == null)
            new GameObject("Ambiente de cueva").AddComponent<AmbienteCueva>();
    }

    void Start()
    {
        cam = Camera.main;
        piso = LayerMask.GetMask("Grounded");

        // se dibuja con el material y la capa de los bloques de la cueva
        foreach (var tr in FindObjectsByType<UnityEngine.Tilemaps.TilemapRenderer>(FindObjectsSortMode.None))
        {
            if (tr.gameObject.layer != LayerMask.NameToLayer("Grounded")) continue;
            material = tr.sharedMaterial;
            capaDibujo = tr.sortingLayerID;
            ordenBloques = tr.sortingOrder;
            break;
        }

        if (eco) PonerEco();
        if (polvo) CrearPolvo();
        BuscarMinerales();
    }

    void Update()
    {
        if (cam == null) { cam = Camera.main; if (cam == null) return; }
        Rect vista = Vista(1f);
        if (polvo) MoverPolvo(vista);
        if (gotas) ActualizarGotas(vista);
        if (brillos) ActualizarBrillos(vista);
    }

    // ---- eco ----

    // Una zona de eco que sigue al que escucha (la camara) y lo cubre siempre.
    void PonerEco()
    {
        var oido = FindFirstObjectByType<AudioListener>();
        if (oido == null || oido.GetComponent<AudioReverbZone>() != null) return;
        var zona = oido.gameObject.AddComponent<AudioReverbZone>();
        zona.minDistance = 10000f;
        zona.maxDistance = 10000f;
        zona.reverbPreset = tipoDeEco;
    }

    // ---- pixeles ----

    static Sprite Pixel
    {
        get
        {
            if (s_pixel == null)
            {
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                s_pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }
            return s_pixel;
        }
    }

    // Un pixel suelto (hijo de este objeto), con la luz de los bloques. 'orden' se suma al de los bloques.
    SpriteRenderer NuevoPixel(string nombre, int orden)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = Pixel;
        if (material != null) r.sharedMaterial = material;
        r.sortingLayerID = capaDibujo;
        r.sortingOrder = ordenBloques + orden;
        return r;
    }

    // Lo que ve la camara, agrandado ('margen' unidades de cada lado).
    Rect Vista(float margen)
    {
        float alto = cam.orthographicSize * 2f, ancho = alto * cam.aspect;
        Vector2 c = cam.transform.position;
        return new Rect(c.x - ancho * 0.5f - margen, c.y - alto * 0.5f - margen, ancho + margen * 2f, alto + margen * 2f);
    }

    bool AdentroDeLaRoca(Vector2 p) => Physics2D.OverlapPoint(p, piso) != null;

    // ---- polvo flotando ----

    struct Mota { public Transform t; public SpriteRenderer r; public Vector2 pos, vel; public float fase, alfa; }
    Mota[] motas;

    void CrearPolvo()
    {
        motas = new Mota[Mathf.Max(0, cantidadPolvo)];
        Rect v = Vista(1f);
        for (int i = 0; i < motas.Length; i++)
        {
            var r = NuevoPixel("Polvo", -1);   // detras de los bloques: solo se ve en el aire
            float tam = pixel * (Random.value < 0.25f ? 2f : 1f);
            r.transform.localScale = new Vector3(tam, tam, 1f);
            motas[i] = new Mota {
                t = r.transform, r = r,
                pos = new Vector2(Random.Range(v.xMin, v.xMax), Random.Range(v.yMin, v.yMax)),
                // flotan lento, mas de costado y apenas para abajo
                vel = new Vector2(Random.Range(-1f, 1f), Random.Range(-0.6f, 0.3f)).normalized * velocidadPolvo * Random.Range(0.5f, 1.3f),
                fase = Random.value * 10f,
                alfa = Random.Range(0.2f, 0.6f) };
        }
    }

    void MoverPolvo(Rect v)
    {
        if (motas == null) return;
        float dt = Time.deltaTime, t = Time.time;
        for (int i = 0; i < motas.Length; i++)
        {
            ref Mota m = ref motas[i];
            m.pos += m.vel * dt;
            // se fue de la vista (o la camara se movio): reaparece del otro lado
            if (m.pos.x < v.xMin) m.pos.x += v.width; else if (m.pos.x > v.xMax) m.pos.x -= v.width;
            if (m.pos.y < v.yMin) m.pos.y += v.height; else if (m.pos.y > v.yMax) m.pos.y -= v.height;
            // se mece de costado y titila suave
            float vaiven = Mathf.Sin(t * 0.7f + m.fase) * 0.15f;
            m.t.position = new Vector3(m.pos.x + vaiven, m.pos.y, 0f);
            var c = colorPolvo;
            c.a = m.alfa * (0.55f + 0.45f * Mathf.Sin(t * 1.3f + m.fase * 2f));
            m.r.color = c;
        }
    }
}
