using UnityEngine;

/// <summary>
/// CIELO: un degrade que llena la pantalla detras de todo (mas azul arriba, mas claro en el horizonte).
/// Va pegado a la camara. Hecho por codigo, sin dibujos.
/// </summary>
public class Cielo : MonoBehaviour
{
    public Color arriba = new Color(0.27f, 0.55f, 0.88f, 1f);
    public Color horizonte = new Color(0.8f, 0.92f, 0.98f, 1f);
    [Tooltip("Que parte de la pantalla (desde abajo) ya es del color del horizonte.")]
    [Range(0f, 0.9f)] public float alturaHorizonte = 0.25f;
    public int orden = -100;
    [Tooltip("Vacio = el de siempre, le llega la luz del nivel. En la salida de la cueva va uno sin luz: afuera es de dia aunque adentro este oscuro.")]
    public Material material;

    Camera cam;
    Transform quad;
    Sprite sprite;
    Texture2D tex;

    void Start()
    {
        cam = Camera.main;
        const int N = 128;
        tex = new Texture2D(1, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
        {
            float k = Mathf.InverseLerp(alturaHorizonte, 1f, y / (N - 1f));
            tex.SetPixel(0, y, Color.Lerp(horizonte, arriba, k));
        }
        tex.Apply();
        sprite = Sprite.Create(tex, new Rect(0, 0, 1, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);   // 1/N x 1 unidad

        var go = new GameObject("Degrade");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = orden;
        if (material != null) sr.sharedMaterial = material;
        quad = go.transform;
    }

    void LateUpdate()
    {
        if (cam == null || quad == null) return;
        float alto = cam.orthographicSize * 2f + 1f, ancho = alto * cam.aspect + 1f;
        Vector3 c = cam.transform.position;
        quad.position = new Vector3(c.x, c.y, 0f);
        quad.localScale = new Vector3(ancho * tex.height, alto, 1f);
    }

    void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (tex != null) Destroy(tex);
    }
}
