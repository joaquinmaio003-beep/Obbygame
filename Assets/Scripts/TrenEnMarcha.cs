using UnityEngine;

/// <summary>
/// Hace que el tren PAREZCA andando. El tren esta quieto en el nivel: lo que corre es el viento, unas
/// rayitas claras que cruzan la pantalla para atras (y las ruedas, que las gira AnimacionLoop). Asi
/// Obby camina y salta por los techos sin resbalar ni trabarse.
/// Las rayitas son pixeles de un color hechos por codigo. Lejos del tren no hace nada.
///
/// Tambien pone el ruido del tren y el traqueteo: cada "tac-tac" tiembla apenas la camara, los vagones
/// de 'Vagones' pegan un saltito de un pixel y las valijas tambien. Hay uno afuera y otro adentro.
/// </summary>
public class TrenEnMarcha : MonoBehaviour
{
    [Header("Viento")]
    [Tooltip("Cuantas rayitas hay a la vista.")]
    public int cantidad = 16;
    [Tooltip("Velocidad minima y maxima (unidades por segundo). Mas alto = el tren parece ir mas rapido.")]
    public Vector2 velocidad = new Vector2(20f, 34f);
    [Tooltip("Largo minimo y maximo de cada rayita, en unidades.")]
    public Vector2 largo = new Vector2(0.6f, 2f);
    public Color color = new Color(1f, 1f, 1f, 0.45f);
    [Tooltip("Orden de dibujo (negativo = detras del tren y de Obby).")]
    public int ordenDeDibujo = -3;
    [Tooltip("Hasta que distancia del tren se ve el viento.")]
    public float alcance = 60f;

    [Header("Ruido y traqueteo")]
    [Tooltip("El tren andando (en loop). Vacio = el de fabrica.")]
    public AudioClip andandoSound;
    [Range(0f, 1f)] public float volumen = 0.4f;
    [Tooltip("Cuanto tiembla la camara con cada golpe de las vias. 0 = nada.")]
    public float temblor = 0.03f;
    [Tooltip("Los dibujos que saltan un pixel con cada golpe (los vagones por dentro).")]
    public Transform[] vagones;

    const float Pixel = 1f / 16f;   // lo que mide un pixel del tren
    const float CadaGolpe = 1.15f, SegundoGolpe = 0.18f;   // el "tac-tac" del sonido de fabrica

    Camera cam;
    Transform[] rayas;
    float[] vel;
    bool andando;
    AudioSource motor;
    int golpe = -1;
    float saltoHasta;
    int saltan;             // en cada golpe salta la mitad de los vagones
    float[] alturas;
    CameraFollow2D camara;

    void Start()
    {
        cam = Camera.main;
        var sprite = CinematicaTren.PixelBlanco;
        rayas = new Transform[Mathf.Max(0, cantidad)];
        vel = new float[rayas.Length];
        for (int i = 0; i < rayas.Length; i++)
        {
            var go = new GameObject("Viento");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = ordenDeDibujo;
            rayas[i] = go.transform;
            go.SetActive(false);
        }

        camara = CameraFollow2D.Principal;
        alturas = new float[vagones != null ? vagones.Length : 0];
        for (int i = 0; i < alturas.Length; i++) if (vagones[i] != null) alturas[i] = vagones[i].localPosition.y;
        var clip = Sonidos.O(andandoSound, "tren_andando");
        if (clip != null)
        {
            motor = gameObject.AddComponent<AudioSource>();
            motor.clip = clip;
            motor.loop = true;
            motor.playOnAwake = false;
            motor.spatialBlend = 0f;
            motor.volume = 0f;
        }
    }

    // El ruido sube y baja de a poco al llegar y al irse; con el juego en pausa no suena.
    void Sonar(bool cerca)
    {
        if (motor == null) return;
        float general = AudioManager.Instance != null ? AudioManager.Instance.sfxVolume : 1f;
        float objetivo = cerca && Time.timeScale > 0f ? volumen * general : 0f;
        motor.volume = Mathf.MoveTowards(motor.volume, objetivo, Time.unscaledDeltaTime * 1.5f);
        if (motor.volume > 0.001f && !motor.isPlaying) motor.Play();
        else if (motor.volume <= 0.001f && motor.isPlaying) motor.Stop();
    }

    // El traqueteo, a tiempo con el sonido.
    void Traquetear()
    {
        float t = motor != null && motor.isPlaying && andandoSound == null ? motor.time : Time.time;
        int g = Mathf.FloorToInt(t / CadaGolpe) * 2 + (Mathf.Repeat(t, CadaGolpe) >= SegundoGolpe ? 1 : 0);
        if (g != golpe)
        {
            golpe = g;
            saltan = g & 1;
            saltoHasta = Time.time + 0.08f;
            if (temblor > 0f && camara != null) camara.Shake(0.08f, temblor);
            Valija.Saltito(0.08f);
        }
        for (int i = 0; i < alturas.Length; i++)
        {
            if (vagones[i] == null) continue;
            Vector3 p = vagones[i].localPosition;
            p.y = alturas[i] + (Time.time < saltoHasta && (i & 1) == saltan ? Pixel : 0f);
            vagones[i].localPosition = p;
        }
    }

    /// <summary>Se corta el viento, el ruido (de a poco) y el traqueteo: el tren se va y nos quedamos.</summary>
    public void Parar() { parado = true; }
    bool parado;

    void LateUpdate()
    {
        if (cam == null) return;
        Vector2 c = cam.transform.position;
        bool cerca = !parado && Mathf.Abs(c.x - transform.position.x) < alcance;
        float alto = cam.orthographicSize, ancho = alto * cam.aspect + largo.y;

        if (cerca != andando)
        {
            andando = cerca;
            for (int i = 0; i < rayas.Length; i++)
            {
                rayas[i].gameObject.SetActive(cerca);
                if (cerca) Poner(i, c.x + Random.Range(-ancho, ancho), c.y, alto);   // ya repartidas por la pantalla
            }
        }
        Sonar(cerca);
        if (!cerca) return;
        Traquetear();

        for (int i = 0; i < rayas.Length; i++)
        {
            rayas[i].position += Vector3.left * (vel[i] * Time.deltaTime);
            if (rayas[i].position.x < c.x - ancho) Poner(i, c.x + ancho + Random.Range(0f, 6f), c.y, alto);
        }
    }

    void Poner(int i, float x, float y, float alto)
    {
        vel[i] = Random.Range(velocidad.x, velocidad.y);
        rayas[i].position = new Vector3(x, y + Random.Range(-alto, alto), transform.position.z);
        rayas[i].localScale = new Vector3(Random.Range(largo.x, largo.y), Pixel, 1f);
    }
}
