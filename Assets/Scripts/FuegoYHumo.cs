using UnityEngine;

/// <summary>
/// ACA EXPLOTO ALGO: muchisimo humo, con partes negras y partes blancas. Es solo decorado: no lastima ni frena.
/// SE VE EN EL EDITOR sin darle play: move el objeto o cambia los numeros y el humo cambia en el momento.
/// Los fuegos son sus hijos ("Fuego"): objetos comunes, se mueven, se agrandan, se duplican (Ctrl+D) y se borran.
/// El humo usa la nubecita de los pies de Obby (Art/FX/dustpuff), agrandada y pintada.
/// </summary>
[ExecuteAlways]
public class FuegoYHumo : MonoBehaviour
{
    [System.Serializable]
    public class Humo
    {
        public int cuantas = 170;
        [Tooltip("De donde sale, para los costados de este objeto (X desde, X hasta).")]
        public Vector2 ancho = new Vector2(-9f, 3.1f);
        [Tooltip("Cuanto mas arriba de este objeto nace.")]
        public float altura = 0.3f;
        [Tooltip("Segundos que vive cada nube.")]
        public float vida = 5.5f;
        [Tooltip("Unidades por segundo para arriba.")]
        public float sube = 1.5f;
        [Tooltip("Cuanto se la lleva el viento mientras sube (negativo = a la izquierda).")]
        public float viento = -1.7f;
        [Tooltip("Tamano al nacer y al deshacerse.")]
        public Vector2 tamano = new Vector2(1.7f, 4.2f);
        [Range(0f, 1f)] public float opacidad = 0.78f;
        [Tooltip("-3 = atras de Obby. 1 = adelante de Obby. Los bloques estan en 2: con 3 o mas el humo les pasa por encima.")]
        public int capa = -3;

        [System.NonSerialized] public SpriteRenderer[] nubes;
        [System.NonSerialized] public float[] edad, corrida, vaiven, tono;   // edad de 0 a 1; de donde sale; con que ritmo ondula; 0 = negra, 1 = blanca
    }

    [Tooltip("Que el humo se mueva tambien en el editor. Destildado: se ve quieto (si te anda pesado).")]
    public bool moverEnElEditor = true;

    [Tooltip("La nubecita de los pies de Obby.")]
    public Sprite nube;

    [Header("Colores")]
    public Color negro = new Color(0.06f, 0.06f, 0.07f, 1f);
    public Color gris = new Color(0.33f, 0.33f, 0.36f, 1f);
    public Color blanco = new Color(0.72f, 0.72f, 0.77f, 1f);
    [Tooltip("Cuanta parte del humo es negra.")]
    [Range(0f, 1f)] public float parteNegra = 0.44f;
    [Tooltip("Cuanta parte es blanca. Lo que sobra es gris.")]
    [Range(0f, 1f)] public float parteBlanca = 0.32f;
    [Tooltip("Recien sale, iluminado por el fuego.")]
    public Color recienSale = new Color(0.6f, 0.34f, 0.2f, 1f);

    [Header("Humo")]
    [Tooltip("La columna grande.")]
    public Humo columna = new Humo();
    [Tooltip("El que se arrastra por el piso.")]
    public Humo bajito = new Humo
    {
        cuantas = 45, ancho = new Vector2(-9f, 3.6f), altura = -0.1f, vida = 4f, sube = 0.22f, viento = -0.8f,
        tamano = new Vector2(1.1f, 2.4f), opacidad = 0.38f, capa = 1
    };

    [Header("Luz del fuego (0 = sin luz)")]
    public Vector2 dondeLuz = new Vector2(-1f, 0.9f);
    public Color colorLuz = new Color(1f, 0.55f, 0.2f, 1f);
    public float intensidadLuz = 1.3f;
    public float radioLuz = 6f;

    Transform raiz;      // las nubes: se crean solas y no se guardan en la escena
    UnityEngine.Rendering.Universal.Light2D luz;
    float reloj;

    void OnEnable()
    {
        Armar();
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.update += EnElEditor;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += AntesDeRecompilar;
        }
#endif
    }

    void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EnElEditor;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= AntesDeRecompilar;
#endif
        Desarmar();
    }

    void Armar()
    {
        Desarmar();
        if (nube == null) return;
        raiz = new GameObject("Humo (se crea solo)").transform;
        if (Application.isPlaying) raiz.SetParent(transform, false);
#if UNITY_EDITOR
        else
        {
            raiz.gameObject.hideFlags = HideFlags.HideAndDontSave;
            Seguir();
        }
#endif
        Armar(columna);
        Armar(bajito);
        if (intensidadLuz > 0f)
        {
            luz = Luces.Punto(raiz, raiz.TransformPoint(dondeLuz), colorLuz, intensidadLuz, radioLuz, "Luz del fuego");
            luz.gameObject.hideFlags = raiz.gameObject.hideFlags;
        }
        Mover(0f);
#if UNITY_EDITOR
        // que el humo no moleste al hacer clic en los fuegos
        if (!Application.isPlaying) UnityEditor.SceneVisibilityManager.instance.DisablePicking(raiz.gameObject, true);
#endif
    }

    void Desarmar()
    {
        if (raiz != null)
        {
            if (Application.isPlaying) Destroy(raiz.gameObject);
            else DestroyImmediate(raiz.gameObject);
        }
        raiz = null;
        luz = null;
        columna.nubes = bajito.nubes = null;
    }

    void Armar(Humo h)
    {
        int n = Mathf.Clamp(h.cuantas, 0, 600);
        h.nubes = new SpriteRenderer[n];
        h.edad = new float[n];
        h.corrida = new float[n];
        h.vaiven = new float[n];
        h.tono = new float[n];
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("Nube");
            go.hideFlags = raiz.gameObject.hideFlags;
            go.transform.SetParent(raiz, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = nube;
            if (NubePolvo.MaterialPolvo != null) r.sharedMaterial = NubePolvo.MaterialPolvo;
            r.sortingOrder = h.capa;
            h.nubes[i] = r;
            h.edad[i] = (i * 37 % n + 0.5f) / n;   // repartidas: al empezar el nivel la columna ya esta formada
            Sortear(h, i, reloj - h.edad[i] * h.vida);
        }
    }

    // Una nube nueva. El color va por manchones: las que salen cerca y al mismo tiempo se parecen.
    static void Sortear(Humo h, int i, float nacio)
    {
        h.corrida[i] = Random.Range(h.ancho.x, h.ancho.y);
        h.vaiven[i] = Random.Range(0f, 6.28f);
        h.tono[i] = Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(h.corrida[i] * 1.25f - nacio * 1.5f) + Random.Range(-0.28f, 0.28f));
    }

    void Update()
    {
        if (Application.isPlaying && SeVe()) Mover(Time.deltaTime);
    }

    // Fuera de pantalla no se mueve: son mas de 200 nubes que nadie ve. Al volver sigue de donde estaba.
    bool SeVe()
    {
        float alto = columna.vida * columna.sube, lado = columna.ancho.y - columna.ancho.x;
        Vector2 centro = transform.TransformPoint((columna.ancho.x + columna.ancho.y + columna.viento) * 0.5f, columna.altura + alto * 0.5f, 0f);
        var medio = new Vector2((lado + Mathf.Abs(columna.viento) + columna.tamano.y) * 0.5f, (alto + columna.tamano.y) * 0.5f);
        return Pantalla.Ve(centro, medio * Mathf.Abs(transform.lossyScale.x), 1f);
    }

    void Mover(float dt)
    {
        reloj += dt;
        if (luz != null) luz.intensity = intensidadLuz * (0.8f + 0.4f * Mathf.PerlinNoise(reloj * 6f, 0.7f));
        Mover(columna, dt);
        Mover(bajito, dt);
    }

    void Mover(Humo h, float dt)
    {
        if (h.nubes == null) return;
        float paso = dt / Mathf.Max(0.1f, h.vida);
        for (int i = 0; i < h.nubes.Length; i++)
        {
            h.edad[i] += paso;
            if (h.edad[i] >= 1f) { h.edad[i] = Mathf.Repeat(h.edad[i], 1f); Sortear(h, i, reloj); }
            float k = h.edad[i];

            var t = h.nubes[i].transform;
            t.localPosition = new Vector3(h.corrida[i] + h.viento * k * k + 0.3f * Mathf.Sin(k * 6f + h.vaiven[i]), h.altura + k * h.vida * h.sube, 0f);
            t.localScale = Vector3.one * Mathf.Lerp(h.tamano.x, h.tamano.y, Mathf.Pow(k, 0.8f));

            Color c = h.tono[i] < parteNegra ? negro : h.tono[i] > 1f - parteBlanca ? blanco : gris;
            c = Color.Lerp(recienSale, c * Mathf.Lerp(0.85f, 1.15f, k), k / 0.1f);   // sale naranja; arriba se aclara un poquito
            c.a = h.opacidad * Mathf.Min(1f, k / 0.08f) * Mathf.Pow(1f - k, 0.8f);
            h.nubes[i].color = c;
        }
    }

#if UNITY_EDITOR
    bool cambio;
    double ultimo;

    // Al recompilar, Unity apaga la luz por su cuenta y despues la borraba el humo: apagada dos veces, "Assertion failed".
    // Se saca antes; el humo se arma solo de nuevo cuando termina.
    void AntesDeRecompilar()
    {
        UnityEditor.EditorApplication.update -= EnElEditor;
        Desarmar();
    }

    void OnValidate() { cambio = true; }   // tocaron un numero en el Inspector: se arma de nuevo en el proximo paso

    void Seguir()
    {
        raiz.SetPositionAndRotation(transform.position, transform.rotation);
        raiz.localScale = transform.lossyScale;
    }

    // Lo que hace que se vea y se mueva sin darle play (20 veces por segundo, para no hacer pesado el editor).
    void EnElEditor()
    {
        if (this == null || Application.isPlaying) return;
        double ahora = UnityEditor.EditorApplication.timeSinceStartup;
        float dt = (float)(ahora - ultimo);
        if (dt < 0.05f) return;
        ultimo = ahora;

        bool perdido = columna.nubes == null || (columna.nubes.Length > 0 && (columna.nubes[0] == null || columna.nubes[0].sharedMaterial == null));
        if (cambio || (perdido && nube != null)) { cambio = false; Armar(); }
        else if (raiz == null || (!moverEnElEditor && !transform.hasChanged)) return;
        if (raiz == null) return;
        transform.hasChanged = false;
        Seguir();
        if (moverEnElEditor) Mover(Mathf.Min(dt, 0.1f));
        UnityEditor.SceneView.RepaintAll();
    }

    // La pelotita naranja sirve para seleccionarlo con un clic.
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.9f);
        Gizmos.DrawSphere(transform.position, 0.2f);
    }

    // Seleccionado: de donde a donde sale el humo, y hasta donde llega.
    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.yellow;
        float alto = columna.vida * columna.sube;
        Gizmos.DrawWireCube(new Vector3((columna.ancho.x + columna.ancho.y) * 0.5f, columna.altura + alto * 0.5f, 0f), new Vector3(columna.ancho.y - columna.ancho.x, alto, 0f));
    }
#endif
}
