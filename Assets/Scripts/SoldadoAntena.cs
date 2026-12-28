using System.Collections;
using UnityEngine;

/// <summary>
/// EL SOLDADO DE LA ANTENA (final del Nivel 4). Esta del otro lado de la pared que rompe el jefe al escaparse: lo ve
/// pasar corriendo, se queda mirando como se va, se da vuelta y ve a Obby: salta del susto, agarra la baliza que tenia
/// parada al lado, se la sube a la cabeza y sale rajando para la cueva (en el camino tropieza). Se mete en la boca y se pierde atras de la roca. Es solo de la cinematica: no pega ni se le puede pegar.
///
/// Uso: ponelo parado en el piso, atras de la pared, a la altura que sea (se apoya solo). Lo arranca JefeCaballero.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SoldadoAntena : MonoBehaviour
{
    [Header("Dibujos")]
    [Tooltip("Parado, sin la baliza en la mano.")]
    public Sprite[] quieto;
    [Tooltip("Mirando con los ojos grandes al jefe.")]
    public Sprite[] mira;
    [Tooltip("Ve a Obby: los primeros 5 son el salto, los ultimos 2 el temblor (se repiten).")]
    public Sprite[] susto;
    [Tooltip("Agarra la baliza del piso y se la sube a la cabeza (mirando a la derecha).")]
    public Sprite[] agarra;
    [Tooltip("La baliza parada en el piso: 0 = derecha, los demas se bambolea.")]
    public Sprite[] baliza;
    public Sprite[] corre;
    public Sprite[] tropieza;
    [Tooltip("El '!' cuando ve a Obby.")]
    public Sprite alerta;

    [Header("La huida")]
    public float velocidad = 9.5f;
    [Tooltip("Hasta donde corre (X). Ahi desaparece: tiene que quedar tapado por las rocas.")]
    public float hastaX = 31.5f;
    [Tooltip("Hasta donde lo sigue la camara (X).")]
    public float camaraHastaX = 23f;
    [Tooltip("Donde tropieza (X).")]
    public float tropiezaX = 12.5f;
    [Tooltip("Capas del piso.")]
    public LayerMask piso = 1 << 3;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip veAlJefe;
    public AudioClip veAObby;
    public AudioClip paso;

    const int CuadrosDelSalto = 5;
    const float PieAlCentro = 0.5f;    // del centro del dibujo a la suela, con escala 1

    SpriteRenderer dibujo, parada;    // el, y la baliza en el piso (aparte: no se da vuelta con el)
    CameraFollow2D camara;
    Transform enfoque;                // lo que mira la camara: el, hasta cierto punto
    float cuadro, sueloY;

    /// <summary>Esta haciendo su parte: la camara es suya.</summary>
    public bool Actuando { get; private set; }

    void Awake()
    {
        dibujo = GetComponent<SpriteRenderer>();
        dibujo.enabled = false;       // no se tiene que ver durante la pelea
        var h = Physics2D.Raycast(transform.position + Vector3.up, Vector2.down, 6f, piso);
        sueloY = (h.collider != null ? h.point.y : transform.position.y - 1f) + PieAlCentro * Mathf.Abs(transform.localScale.y);
        transform.position = new Vector3(transform.position.x, sueloY, transform.position.z);
    }

    /// <summary>El jefe ya salio corriendo para este lado: aparece en su lugar, tranquilo.</summary>
    public void Aparecer()
    {
        dibujo.enabled = true;
        dibujo.sprite = quieto[0];
        Mirar(-1);
        var go = new GameObject("Baliza");
        go.transform.position = transform.position;
        go.transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, 1f);
        parada = go.AddComponent<SpriteRenderer>();
        parada.sprite = baliza[0];
        parada.sharedMaterial = dibujo.sharedMaterial;
        parada.sortingLayerID = dibujo.sortingLayerID;
        parada.sortingOrder = dibujo.sortingOrder;
    }

    // esperando, todavia no sabe nada
    void Update() { if (dibujo.enabled && !Actuando) Animar(quieto, 5f); }

    /// <summary>El jefe acaba de romper la pared y viene para aca.</summary>
    public void Empezar(Transform jefe, PlayerController2D obby)
    {
        if (Actuando || !dibujo.enabled) return;
        Actuando = true;
        StartCoroutine(Escena(jefe, obby));
    }

    IEnumerator Escena(Transform jefe, PlayerController2D obby)
    {
        camara = CameraFollow2D.Principal;
        enfoque = new GameObject("Mira al soldado").transform;
        SeguirCamara();
        if (camara != null) camara.Enfocar(enfoque, true);
        if (obby != null) obby.BloquearControl(this, true);   // la camara no esta con el

        // 1) lo ve venir, y lo sigue con la mirada cuando pasa de largo
        Sonidos.Play(veAlJefe, "enemigo_susto");
        Mirar(-1);
        for (float t = 0f; t < 2f && jefe.position.x < transform.position.x; t += Time.deltaTime) { Animar(mira, 10f); yield return null; }

        // 2) lo mira irse; el viento que dejo le bambolea la baliza
        Mirar(1);
        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            Animar(mira, 6f);
            parada.sprite = baliza[t < 0.8f ? (int)(t * 11f) % baliza.Length : 0];
            yield return null;
        }
        yield return Durante(quieto, 5f, 0.45f);

        // 3) mira para el otro lado: Obby. Salta del susto y se queda temblando
        Mirar(-1);
        yield return Durante(quieto, 5f, 0.45f);
        var signo = Signo();
        Sonidos.Play(veAObby, "enemigo_alerta");
        yield return UnaVez(susto, CuadrosDelSalto, 11f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            dibujo.sprite = susto[CuadrosDelSalto + (int)(t * 18f) % (susto.Length - CuadrosDelSalto)];
            yield return null;
        }
        if (signo != null) Destroy(signo);

        // 4) agarra la baliza, se la sube a la cabeza y raja para la cueva; en el camino se le vuela y la ataja
        Mirar(1);
        parada.enabled = false;   // desde aca esta en el dibujo de el
        yield return UnaVez(agarra, agarra.Length, 11f);
        cuadro = 0f;
        yield return Correr(tropiezaX);
        cuadro = 0f;
        while (cuadro < tropieza.Length - 0.1f)
        {
            dibujo.sprite = tropieza[Mathf.Min((int)cuadro, tropieza.Length - 1)];
            cuadro += Time.deltaTime * 13f;
            Avanzar(velocidad * 0.6f);
            yield return null;
        }
        cuadro = 0f;
        yield return Correr(hastaX);

        // 5) ya no esta: la camara vuelve con Obby
        dibujo.enabled = false;
        if (camara != null) camara.SoltarFoco();
        if (obby != null) obby.BloquearControl(this, false);
        Destroy(enfoque.gameObject);
        Actuando = false;
    }

    IEnumerator Correr(float hasta)
    {
        int ultimo = -1;
        while (transform.position.x < hasta)
        {
            Animar(corre, 14f);
            int va = (int)cuadro;
            if (va != ultimo && (va == 1 || va == 4)) Sonidos.PlayEn(paso, "paso", transform.position);
            ultimo = va;
            Avanzar(velocidad);
            yield return null;
        }
    }

    // Los primeros 'cuantos' cuadros, una sola vez.
    IEnumerator UnaVez(Sprite[] anim, int cuantos, float fps)
    {
        for (int i = 0; i < cuantos; i++) { dibujo.sprite = anim[i]; yield return new WaitForSeconds(1f / fps); }
    }

    IEnumerator Durante(Sprite[] anim, float fps, float segundos)
    {
        cuadro = 0f;
        for (float t = 0f; t < segundos; t += Time.deltaTime) { Animar(anim, fps); yield return null; }
    }

    void Animar(Sprite[] anim, float fps)
    {
        cuadro = (cuadro + Time.deltaTime * fps) % anim.Length;
        dibujo.sprite = anim[(int)cuadro];
        SeguirCamara();
    }

    void Avanzar(float v)
    {
        transform.position += Vector3.right * (v * Time.deltaTime);
        SeguirCamara();
    }

    void SeguirCamara()
    {
        if (enfoque != null) enfoque.position = new Vector3(Mathf.Min(transform.position.x, camaraHastaX), transform.position.y, 0f);
    }

    void Mirar(int lado)
    {
        var s = transform.localScale;
        s.x = Mathf.Abs(s.x) * lado;
        transform.localScale = s;
    }

    GameObject Signo()
    {
        if (alerta == null) return null;
        var go = new GameObject("Alerta");
        go.transform.position = transform.position + Vector3.up * (0.7f * transform.localScale.y);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = alerta;
        r.sharedMaterial = dibujo.sharedMaterial;
        r.sortingOrder = 5;
        return go;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, new Vector3(hastaX, transform.position.y, 0f));
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(new Vector3(tropiezaX, transform.position.y, 0f), 0.4f);
    }
}
