using UnityEngine;

/// <summary>
/// CIELO: un degrade que llena la pantalla detras de todo (mas azul arriba, mas claro en el horizonte).
/// Va pegado a la camara. Hecho por codigo, sin dibujos.
/// En el editor, sin darle Play, tambien se ve: llena la ventana Scene (y no se guarda en la escena).
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(100)]   // despues de la camara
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
        if (!Application.isPlaying) return;
        cam = Camera.main;
        Crear().transform.SetParent(transform, false);
    }

    void LateUpdate()
    {
        if (Application.isPlaying) Llenar(cam);
    }

    void OnDestroy()
    {
        if (!Application.isPlaying) return;
        if (sprite != null) Destroy(sprite);
        if (tex != null) Destroy(tex);
    }

    GameObject Crear()
    {
        const int N = 128;
        tex = new Texture2D(1, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Pintar();
        sprite = Sprite.Create(tex, new Rect(0, 0, 1, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);   // 1/N x 1 unidad

        var go = new GameObject("Degrade");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = orden;
        if (material != null) sr.sharedMaterial = material;
        quad = go.transform;
        return go;
    }

    void Pintar()
    {
        int n = tex.height;
        for (int y = 0; y < n; y++)
        {
            float k = Mathf.InverseLerp(alturaHorizonte, 1f, y / (n - 1f));
            tex.SetPixel(0, y, Color.Lerp(horizonte, arriba, k));
        }
        tex.Apply();
    }

    void Llenar(Camera c)
    {
        if (c == null || quad == null) return;
        float alto = c.orthographicSize * 2f + 1f, ancho = alto * c.aspect + 1f;
        Vector3 p = c.transform.position;
        quad.position = new Vector3(p.x, p.y, 0f);
        quad.localScale = new Vector3(ancho * tex.height, alto, 1f);
    }

#if UNITY_EDITOR
    // Solo para verlo mientras se edita. En el juego no corre nada de esto.
    void OnEnable()
    {
        if (Application.isPlaying) return;
        var go = Crear();
        go.hideFlags = tex.hideFlags = sprite.hideFlags = HideFlags.HideAndDontSave;
        UnityEditor.SceneVisibilityManager.instance.DisablePicking(go, false);   // que no moleste al hacer clic
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += AntesDeDibujar;
    }

    void OnDisable()
    {
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= AntesDeDibujar;
        if (quad == null || quad.gameObject.hideFlags != HideFlags.HideAndDontSave) return;   // el del juego no se toca
        DestroyImmediate(quad.gameObject);
        if (sprite != null) DestroyImmediate(sprite);
        if (tex != null) DestroyImmediate(tex);
    }

    void AntesDeDibujar(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
    {
        if (c.cameraType == CameraType.SceneView || c.cameraType == CameraType.Game) Llenar(c);
    }

    void OnValidate()
    {
        if (!Application.isPlaying && tex != null) Pintar();   // cambiar los colores se ve al toque
    }
#endif
}
