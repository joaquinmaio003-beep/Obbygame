using UnityEngine;

/// <summary>
/// POZO NEGRO: un rectangulo negro para tapar los huecos del nivel donde no hay nada. Si Obby cae
/// adentro se pierde en lo negro y, ya tapado del todo, pierde una vida y vuelve al ultimo
/// checkpoint (igual que caerse a un pozo).
/// Arriba se difumina (de transparente a negro), asi parece oscuridad y no un rectangulo recortado.
/// Se dibuja detras de las estructuras pero delante de Obby, asi se pierde en lo negro al caer.
/// La camara nunca baja mas que el fondo de un pozo que este a la vista (no se ve lo de abajo).
///
/// Uso: arrastra el prefab Prefab/PozoNegro al nivel y estiralo con la Escala (X = ancho,
/// Y = alto) hasta tapar el hueco. El collider se estira solo con el dibujo.
/// El dibujo es un degrade hecho por codigo (ningun dibujo).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class PozoNegro : MonoBehaviour
{
    [Tooltip("Color del pozo.")]
    public Color color = Color.black;
    [Tooltip("Cuanto mide el borde difuminado de arriba, en unidades (no cambia al estirarlo). 0 = borde recto.")]
    [Min(0f)] public float difuminado = 1.5f;
    [Tooltip("Orden de dibujo. 1 = detras de las estructuras (los bloques van en 2, que lo tapan) pero delante de Obby (0), asi se pierde en lo negro al caer.")]
    public int ordenDeDibujo = 1;
    [Tooltip("Destildado: no mata, es solo oscuridad (la caida al tren del nivel 8).")]
    public bool mata = true;

    /// <summary>Todos los pozos del nivel (la camara no baja mas que el fondo de los que se ven).</summary>
    public static readonly System.Collections.Generic.List<PozoNegro> Todos = new();

    /// <summary>Lo que ocupa el pozo en el mundo (el dibujo es de 1x1 y la escala lo estira).</summary>
    public Bounds Limites
    {
        get
        {
            Vector3 s = transform.lossyScale;
            return new Bounds(transform.position, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), 0f));
        }
    }

    const int Res = 32;   // pixeles del degrade (alto y ancho de la textura)

    Texture2D tex;
    Sprite sprite;
    float altoHecho = -1f, difuminadoHecho = -1f;

    void OnEnable()
    {
        if (!Todos.Contains(this)) Todos.Add(this);
        Armar();
    }

    void OnDisable() { Todos.Remove(this); }

    // Unity no deja cambiar el dibujo mientras valida el Inspector: se arma un instante despues
    void OnValidate()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Armar(); };
#endif
    }

    // en el editor, si lo estiras se rehace el degrade para que el borde siga midiendo lo mismo
    void Update()
    {
        if (!Application.isPlaying && !Mathf.Approximately(transform.lossyScale.y, altoHecho)) Armar();
    }

    void Armar()
    {
        var sr = GetComponent<SpriteRenderer>();
        float alto = Mathf.Abs(transform.lossyScale.y);
        if (sprite == null || !Mathf.Approximately(alto, altoHecho) || !Mathf.Approximately(difuminado, difuminadoHecho))
            HacerDegrade(alto);
        if (sr.sprite != sprite) sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Simple;
        sr.color = color;
        sr.sortingOrder = ordenDeDibujo;

        var caja = GetComponent<BoxCollider2D>();
        caja.isTrigger = true;
        caja.offset = Vector2.zero;
        caja.size = Vector2.one;   // 1x1 como el dibujo: la escala estira los dos
    }

    // Textura blanca: opaca abajo y transparente arriba en los ultimos 'difuminado' unidades.
    void HacerDegrade(float alto)
    {
        altoHecho = alto;
        difuminadoHecho = difuminado;
        if (tex == null)
        {
            tex = new Texture2D(Res, Res, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
        }
        float parte = alto > 0.001f ? Mathf.Clamp01(difuminado / alto) : 0f;   // que parte de arriba se difumina
        var px = new Color32[Res * Res];
        for (int y = 0; y < Res; y++)
        {
            float h = (y + 0.5f) / Res;                                    // 0 abajo, 1 arriba
            float a = parte <= 0f ? 1f : Mathf.Clamp01((1f - h) / parte);
            a = a * a * (3f - 2f * a);                                     // suave en las dos puntas
            byte b = (byte)Mathf.RoundToInt(a * 255f);
            for (int x = 0; x < Res; x++) px[y * Res + x] = new Color32(255, 255, 255, b);
        }
        tex.SetPixels32(px);
        tex.Apply();
        if (sprite == null)
        {
            sprite = Sprite.Create(tex, new Rect(0, 0, Res, Res), new Vector2(0.5f, 0.5f), Res);   // 1x1 unidad
            sprite.hideFlags = HideFlags.DontSave;
        }
    }

    void OnDestroy()
    {
        Borrar(sprite);
        Borrar(tex);
    }

    static void Borrar(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    // No muere al tocar el borde: sigue cayendo, lo negro lo va tapando (se dibuja delante de Obby)
    // y recien cuando quedo ENTERO adentro de la parte negra (debajo del difuminado) pierde una
    // vida y vuelve al checkpoint. Asi no se lo ve morir arriba de lo negro.
    void OnTriggerStay2D(Collider2D other)
    {
        if (!Application.isPlaying || !mata) return;
        var obby = other.GetComponentInParent<PlayerRespawn>();
        if (obby == null) return;
        Bounds b = Limites;
        float negroDesde = b.max.y - Mathf.Min(difuminado, b.size.y * 0.5f);   // donde ya es negro del todo
        if (other.bounds.max.y < negroDesde) obby.Respawn();
    }

    // Por si el pozo es bajito y lo atraviesa entero antes de quedar tapado: al salir por abajo, muere igual.
    void OnTriggerExit2D(Collider2D other)
    {
        if (!Application.isPlaying || !mata) return;
        var obby = other.GetComponentInParent<PlayerRespawn>();
        if (obby != null && other.bounds.center.y < Limites.min.y) obby.Respawn();
    }
}
