using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// EL PEZ DEL BARCO HUNDIDO. Solo sabe moverse y cambiar de dibujo: lo maneja BarcoHundido.
/// Es el pez abisal del autor, animado pieza por pieza (cola, mandibula, antena). Los dibujos miran a la derecha.
/// Con un solo cuadro por gesto tambien anda (se mece solo).
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PezMonstruo : MonoBehaviour
{
    public enum Gesto { Nada, Abre, Muerde, Atrapado, Toma, Embiste, Choca }

    [Header("Dibujos (mirando a la derecha)")]
    [Tooltip("Nadando, con la boca cerrada.")]
    public Sprite[] nada;
    [Tooltip("Persiguiendo o embistiendo, con la boca abierta.")]
    public Sprite[] abre;
    [Tooltip("Mordiendo.")]
    public Sprite[] muerde;
    [Tooltip("Atrapado en la red. Vacio = usa los de nadar.")]
    public Sprite[] atrapado;
    [Header("Contra la compuerta")]
    [Tooltip("Tomando carrera, con los ojos entrecerrados.")]
    public Sprite[] toma;
    [Tooltip("Lanzado de cabeza.")]
    public Sprite[] embiste;
    [Tooltip("El choque: se aplasta, abre la boca y queda mareado. Pasa una sola vez y queda en el ultimo.")]
    public Sprite[] choca;
    public float cuadrosPorSegundo = 10f;

    [Header("Tamano")]
    [Tooltip("Cuantas veces mas grande que el dibujo. 3 = gigante: tapa toda la compuerta.")]
    public float tamano = 3f;

    [Header("Medidas del dibujo, en unidades (se agrandan solas con el tamano)")]
    [Tooltip("Del medio del pez hasta la boca.")]
    public float hastaLaBoca = 1.05f;
    [Tooltip("Del medio hasta la punta de adelante: con eso golpea la compuerta.")]
    public float hastaAdelante = 1.7f;
    [Tooltip("Del medio hasta la panza: asi queda apoyado en el piso cuando lo atrapan.")]
    public float hastaAbajo = 0.95f;

    [Header("La lucecita de la antena y los ojos")]
    public Vector2 farolito = new Vector2(1.58f, 0.3f);
    public Color colorFarolito = new Color(1f, 0.5f, 0.24f, 1f);
    public float fuerzaFarolito = 1f;
    public float radioFarolito = 5f;
    public Vector2 ojos = new Vector2(-0.2f, 0.25f);
    public Color colorOjos = new Color(0.35f, 0.95f, 0.7f, 1f);
    public float fuerzaOjos = 0.5f;

    SpriteRenderer sr;
    Sprite[] cuadros;
    Gesto gesto;
    float desde;

    public float HastaLaBoca => hastaLaBoca * tamano;
    public float HastaAdelante => hastaAdelante * tamano;
    public float HastaAbajo => hastaAbajo * tamano;
    public int Orden => sr != null ? sr.sortingOrder : 0;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        cuadros = nada;
        Mirar(1);
        if (fuerzaFarolito > 0f) Luces.Punto(transform, transform.TransformPoint(farolito), colorFarolito, fuerzaFarolito, radioFarolito, "Farolito del pez");
        if (fuerzaOjos > 0f) Luces.Punto(transform, transform.TransformPoint(ojos), colorOjos, fuerzaOjos, 3.5f, "Ojos del pez");
    }

    public void Hacer(Gesto g)
    {
        if (gesto == g && cuadros != null) return;
        gesto = g;
        desde = Time.time;
        Sprite[] c = g == Gesto.Abre ? abre : g == Gesto.Muerde ? muerde : g == Gesto.Atrapado ? atrapado
                   : g == Gesto.Toma ? toma : g == Gesto.Embiste ? embiste : g == Gesto.Choca ? choca : nada;
        cuadros = c != null && c.Length > 0 ? c : nada;
    }

    public void Mirar(int lado) { transform.localScale = new Vector3(lado < 0 ? -tamano : tamano, tamano, 1f); }

    /// <summary>Adentro del barco pasa por delante de los muebles y de Obby. Afuera va por atras del barco: se lo ve por los agujeros y las ventanas.</summary>
    public void Delante(bool si) { if (sr != null) sr.sortingOrder = si ? 4 : -14; }

    void Update()
    {
        if (cuadros == null || cuadros.Length == 0) return;
        float rapido = gesto == Gesto.Toma || gesto == Gesto.Embiste ? 1.8f : gesto == Gesto.Choca ? 1.3f : 1f;
        int i = (int)((Time.time - desde) * cuadrosPorSegundo * rapido);
        sr.sprite = cuadros[gesto == Gesto.Choca ? Mathf.Min(i, cuadros.Length - 1) : i % cuadros.Length];
        // con un solo dibujo se mece, asi no queda duro
        float giro = cuadros.Length == 1 && gesto != Gesto.Atrapado ? Mathf.Sin(Time.time * 7f) * 3f : 0f;
        transform.localRotation = Quaternion.Euler(0f, 0f, giro);
    }
}
