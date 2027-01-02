using UnityEngine;

/// <summary>
/// Borde blanco de un pixel alrededor de algo que se puede agarrar (o del lugar donde hay que llevarlo). Es un dibujo aparte
/// con la silueta un pixel mas grande, puesto atras: asi queda parejo, sin bordes dobles. Late suave y se ve igual en lo
/// oscuro, porque no le afecta la luz.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ContornoBlanco : MonoBehaviour
{
    [Range(0f, 1f)] public float minimo = 0.55f;
    [Range(0f, 1f)] public float maximo = 1f;
    public float velocidad = 4f;
    [Tooltip("Un blanco apenas apagado: con blanco puro se prende el brillo de la imagen (Bloom) y el borde se derrama.")]
    public Color color = new Color(0.7f, 0.72f, 0.76f, 1f);
    [Tooltip("Destildado: arranca apagado (la caja, hasta que Obby lleva algo).")]
    public bool prendido = true;

    static Material s_blanco;
    SpriteRenderer sr;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (s_blanco == null)
        {
            var sh = Shader.Find("Obby/SpriteFlash");
            if (sh != null) s_blanco = new Material(sh);
        }
        if (s_blanco != null) sr.sharedMaterial = s_blanco;
        sr.enabled = prendido;
    }

    public void Prender(bool si)
    {
        prendido = si;
        if (sr != null) sr.enabled = si;
    }

    void Update()
    {
        if (!prendido) return;
        Color c = color;
        c.a = Mathf.Lerp(minimo, maximo, 0.5f + 0.5f * Mathf.Sin(Time.time * velocidad));
        sr.color = c;
    }
}
