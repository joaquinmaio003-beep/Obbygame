using UnityEngine;

/// <summary>
/// PECES DEL FONDO: un cardumen (o un pez solo) que cruza la pantalla nadando por detras del nivel, espera un
/// rato y vuelve a pasar a otra altura. Es solo decoracion. Aparecen al darle Play: en la escena no se ven.
/// </summary>
[DefaultExecutionOrder(110)]   // despues de la camara
public class PecesDelFondo : MonoBehaviour
{
    public Sprite[] nada;
    [Tooltip("Opcional: cada tanto hace esto mientras pasa (el pez grande muerde).")]
    public Sprite[] muerde;
    public int cantidad = 5;
    [Tooltip("Cuanto se separan entre ellos, a lo ancho y a lo alto.")]
    public Vector2 separados = new Vector2(3f, 1.2f);
    public float velocidad = 2f;
    public float fps = 11f;
    [Tooltip("1 = lejisimos (acompana a la camara), 0 = a la altura de Obby.")]
    [Range(0f, 1f)] public float paralaje = 0.7f;
    [Tooltip("Entre que alturas pasa.")]
    public float alturaMin = -2f, alturaMax = 4f;
    [Tooltip("Segundos que tarda en volver a pasar.")]
    public float esperaMin = 2f, esperaMax = 6f;
    public int orden = -37;
    [Tooltip("Tildado: al empezar el nivel ya se los ve.")]
    public bool empiezaALaVista = true;

    class Pez { public SpriteRenderer sr; public Vector2 lugar; public float fase, muerdeEn; }

    Camera cam;
    Pez[] peces;
    float x, y, camX, espera;
    int dir;

    void Start()
    {
        cam = Camera.main;
        if (cam == null || nada == null || nada.Length == 0) { enabled = false; return; }
        camX = cam.transform.position.x;
        peces = new Pez[Mathf.Max(1, cantidad)];
        for (int i = 0; i < peces.Length; i++)
        {
            var go = new GameObject("Pez");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = orden;
            peces[i] = new Pez { sr = sr };
        }
        Salir();
        if (empiezaALaVista) x = Random.Range(-6f, 6f);
        else { espera = Random.Range(esperaMin, esperaMax); Mostrar(false); }
    }

    float Limite => cam.orthographicSize * cam.aspect + separados.x + 4f;

    void Salir()
    {
        dir = Random.value < 0.5f ? -1 : 1;
        x = -dir * Limite;
        y = Random.Range(alturaMin, alturaMax);
        for (int i = 0; i < peces.Length; i++)
        {
            var p = peces[i];
            // repartidos parejo a lo ancho, con un poco de desorden: no se enciman
            float k = peces.Length > 1 ? i / (peces.Length - 1f) * 2f - 1f : 0f;
            p.lugar = new Vector2(k * separados.x + Random.Range(-0.4f, 0.4f), Random.Range(-separados.y, separados.y));
            p.fase = Random.Range(0f, 10f);
            p.muerdeEn = Time.time + Random.Range(2f, 4f);
            p.sr.flipX = dir < 0;
        }
        Mostrar(true);
    }

    void Mostrar(bool si) { foreach (var p in peces) p.sr.enabled = si; }

    void LateUpdate()
    {
        Vector3 c = cam.transform.position;
        float corrio = c.x - camX;
        camX = c.x;

        if (espera > 0f)
        {
            espera -= Time.deltaTime;
            if (espera <= 0f) Salir();
            else return;
        }

        x += dir * velocidad * Time.deltaTime - corrio * (1f - paralaje);
        if (Mathf.Abs(x) > Limite + 0.5f)
        {
            espera = Mathf.Max(0.01f, Random.Range(esperaMin, esperaMax));
            Mostrar(false);
            return;
        }

        foreach (var p in peces)
        {
            float t = Time.time + p.fase;
            p.sr.transform.position = new Vector3(c.x + x + p.lugar.x, y + p.lugar.y + Mathf.Sin(t * 1.3f) * 0.18f, 0f);

            float mordiendo = Time.time - p.muerdeEn;
            if (muerde != null && muerde.Length > 0 && mordiendo >= 0f)
            {
                int k = (int)(mordiendo * 9f);
                if (k < muerde.Length) { p.sr.sprite = muerde[k]; continue; }
                p.muerdeEn = Time.time + Random.Range(3f, 5f);
            }
            p.sr.sprite = nada[(int)(t * fps) % nada.Length];
        }
    }
}
