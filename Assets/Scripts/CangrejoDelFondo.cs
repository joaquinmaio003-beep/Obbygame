using UnityEngine;

/// <summary>
/// CANGREJO DEL FONDO: vive en la loma de adelante del fondo de corales. Camina de costado, se para a mirar,
/// hace clac clac con las pinzas, y si Obby pasa cerca esconde los ojos del susto. Es solo decoracion.
/// Donde lo pongas en la escena es donde se lo ve cuando la camara pasa por ahi.
/// </summary>
[DefaultExecutionOrder(110)]   // despues de la capa donde camina
[RequireComponent(typeof(SpriteRenderer))]
public class CangrejoDelFondo : MonoBehaviour
{
    public Sprite[] quieto, camina, pinzas, susto;
    [Tooltip("La capa del fondo donde camina (Corales de cerca). Vacia = la busca solo.")]
    public Transform capa;
    [Tooltip("El mismo Parallax Effect que esa capa.")]
    [Range(0f, 1f)] public float paralaje = 0.35f;
    [Tooltip("Cuanto se aleja caminando para cada lado.")]
    public float rango = 4f;
    public float velocidad = 1.3f;
    [Tooltip("Si Obby pasa a menos de esto, se asusta. 0 = nunca.")]
    public float distanciaSusto = 3.5f;
    [Tooltip("La forma de la loma: altura del piso a lo largo de una repeticion del dibujo, desde el centro de la capa.")]
    public float[] loma;

    const float Repite = 32f;   // lo que mide el dibujo de la capa antes de repetirse

    SpriteRenderer sr;
    Transform cam;
    Sprite[] cuadros;
    float casa, capaX0, andado, meta, reloj, hasta, fps, calma;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        cam = Camera.main != null ? Camera.main.transform : null;
        casa = transform.position.x;
        if (capa == null) BuscarCapa();
        if (capa == null || cam == null || loma == null || loma.Length < 2) { enabled = false; return; }
        capaX0 = Mathf.Repeat(capa.position.x, Repite);   // todavia no se movio: todos los Start van antes
        Parar();
        reloj = Random.Range(0f, 1f);
    }

    // sin capa asignada: la del fondo que se mueve igual que el
    void BuscarCapa()
    {
        foreach (var p in FindObjectsByType<ParallaxBackground>(FindObjectsSortMode.None))
            if (Mathf.Abs(p.parallaxEffect - paralaje) < 0.01f) { capa = p.transform; return; }
    }

    void Poner(Sprite[] cual, float velocidadCuadros, float dura)
    {
        cuadros = cual;
        fps = velocidadCuadros;
        reloj = 0f;
        hasta = dura;
    }

    void Parar() { Poner(quieto, 8f, Random.Range(1.5f, 4f)); }

    void Elegir()
    {
        if (cuadros == camina && Random.value < 0.4f) { Poner(pinzas, 9f, pinzas.Length / 9f); return; }
        if (cuadros == camina) { Parar(); return; }
        meta = Random.Range(-rango, rango);
        Poner(camina, 10f, 99f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        reloj += dt;
        calma -= dt;

        if (cuadros == camina)
        {
            float d = meta - andado;
            sr.flipX = d < 0f;
            andado = Mathf.MoveTowards(andado, meta, velocidad * dt);
            if (Mathf.Abs(d) < 0.02f) Elegir();
        }
        else if (reloj >= hasta) Elegir();

        // pegado a la capa: ella salta de a una repeticion, el cangrejo no
        float corrida = cam.position.x * paralaje;
        float c = capa.position.x - capaX0;
        c -= Repite * Mathf.Round((c - corrida) / Repite);
        float enLaCapa = casa * (1f - paralaje) + andado;

        float u = Mathf.Repeat(enLaCapa - capaX0, Repite) / Repite * loma.Length;
        int i = (int)u % loma.Length;
        float y = Mathf.Lerp(loma[i], loma[(i + 1) % loma.Length], u - (int)u);
        transform.position = new Vector3(enLaCapa + c, capa.position.y + y, transform.position.z);

        if (calma <= 0f && ObbyCerca())
        {
            calma = 7f;
            Poner(susto, 9f, susto.Length / 9f);
        }
        sr.sprite = cuadros[(int)(reloj * fps) % cuadros.Length];
    }

    bool ObbyCerca()
    {
        if (distanciaSusto <= 0f || CameraFollow2D.Principal == null || CameraFollow2D.Principal.target == null) return false;
        Vector2 d = CameraFollow2D.Principal.target.position - transform.position;
        return Mathf.Abs(d.x) < distanciaSusto && Mathf.Abs(d.y) < 5f;
    }
}
