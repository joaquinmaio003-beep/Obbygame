using UnityEngine;

/// <summary>
/// BURBUJAS que suben por toda la pantalla, abajo del agua. Van con la camara: cuando una se va por arriba, entra
/// otra por abajo. El dibujo es la burbuja del coral.
/// </summary>
public class Burbujas : MonoBehaviour
{
    public Sprite dibujo;
    public int cantidad = 14;
    [Tooltip("Velocidad minima y maxima con la que suben.")]
    public Vector2 velocidad = new Vector2(0.7f, 2f);
    [Tooltip("Tamano minimo y maximo.")]
    public Vector2 tamano = new Vector2(0.6f, 1.4f);
    [Range(0f, 1f)] public float alfa = 0.7f;
    public int ordenDeDibujo = -5;
    [Tooltip("La superficie: mas arriba de esta altura no se ven.")]
    public float superficie = 1000f;

    Camera cam;
    SpriteRenderer[] todas;
    float[] vel, fase;

    void Start()
    {
        cam = Camera.main;
        todas = new SpriteRenderer[dibujo != null ? cantidad : 0];
        vel = new float[todas.Length];
        fase = new float[todas.Length];
        for (int i = 0; i < todas.Length; i++)
        {
            var go = new GameObject("Burbuja");
            go.transform.SetParent(transform, false);
            todas[i] = go.AddComponent<SpriteRenderer>();
            todas[i].sprite = dibujo;
            todas[i].sortingOrder = ordenDeDibujo;
            todas[i].color = new Color(1f, 1f, 1f, alfa);
            Poner(i, Random.Range(-1f, 1f));
        }
    }

    // 'donde': -1 = abajo de la pantalla, 1 = arriba.
    void Poner(int i, float donde)
    {
        float alto = cam.orthographicSize + 0.5f, ancho = cam.orthographicSize * cam.aspect + 0.5f;
        Vector2 c = cam.transform.position;
        vel[i] = Random.Range(velocidad.x, velocidad.y);
        fase[i] = Random.value * 6.28f;
        float e = Random.Range(tamano.x, tamano.y);
        todas[i].transform.localScale = new Vector3(e, e, 1f);
        todas[i].transform.position = new Vector3(c.x + Random.Range(-ancho, ancho), c.y + donde * alto, 0f);
    }

    void LateUpdate()
    {
        if (cam == null) return;
        float alto = cam.orthographicSize + 1f, ancho = cam.orthographicSize * cam.aspect + 1f;
        Vector2 c = cam.transform.position;
        for (int i = 0; i < todas.Length; i++)
        {
            Vector3 p = todas[i].transform.position;
            p.y += vel[i] * Time.deltaTime;
            p.x += Mathf.Sin(Time.time * 2f + fase[i]) * 0.25f * Time.deltaTime;
            todas[i].transform.position = p;
            if (p.y > c.y + alto) Poner(i, -1f);                         // se fue por arriba (o bajo la camara)
            else if (p.y < c.y - alto) Poner(i, 1f);                      // la camara subio
            else if (Mathf.Abs(p.x - c.x) > ancho) Poner(i, Random.Range(-1f, 1f));
            todas[i].enabled = todas[i].transform.position.y < superficie;
        }
    }
}
