using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Parte de Taladro: ROMPER ESTRUCTURAS. Escondido adentro de una pared o un techo (se dibuja
// detras de los bloques), al bajar rompe en pixeles todo lo que atraviesa y aparece de la nada.
// Al volver al checkpoint los bloques vuelven y el taladro se esconde de nuevo.
public partial class Taladro
{
    [Header("Romper estructuras")]
    [Tooltip("Al bajar rompe en pixeles los bloques del nivel que atraviesa. Ponelo escondido adentro de una pared o un techo y aparece de la nada. Al volver al checkpoint los bloques vuelven.")]
    public bool romperEstructuras = false;

    // un bloque roto, para volver a ponerlo
    struct BloqueRoto
    {
        public Tilemap tm; public Vector3Int celda; public TileBase tile;
        public Color color; public Matrix4x4 giro; public TileFlags flags;
    }

    static readonly List<Taladro> todos = new();
    static readonly List<BloqueRoto> rotos = new();
    static readonly Collider2D[] s_romper = new Collider2D[16];

    static List<Tilemap> mapas;   // los pisos y paredes que se pueden romper (de la escena actual)
    bool bajando;
    float ultimoGolpe = -1f;

    void OnEnable()  { if (!todos.Contains(this)) todos.Add(this); }
    void OnDestroy() { todos.Remove(this); }

    /// <summary>
    /// Vuelve a poner los bloques que rompieron los taladros y los esconde de nuevo arriba
    /// (los que tienen punto de activacion vuelven a esperar a Obby).
    /// Lo llama PlayerRespawn al volver a un checkpoint.
    /// </summary>
    public static void ResetAll()
    {
        for (int i = 0; i < rotos.Count; i++)
        {
            var r = rotos[i];
            if (r.tm == null) continue;   // otra escena
            r.tm.SetTile(r.celda, r.tile);
            r.tm.SetTileFlags(r.celda, TileFlags.None);
            r.tm.SetColor(r.celda, r.color);
            r.tm.SetTransformMatrix(r.celda, r.giro);
            r.tm.SetTileFlags(r.celda, r.flags);
        }
        rotos.Clear();

        foreach (var t in todos)
            if (t != null && (t.romperEstructuras || t.activarEn != null) && t.isActiveAndEnabled) t.Reiniciar();
    }

    // arranca el ciclo de cero, escondido en su lugar
    void Reiniciar()
    {
        StopAllCoroutines();
        bajando = false;
        rb.position = inicio;
        transform.position = new Vector3(inicio.x, inicio.y, transform.position.z);
        PonerFuego(false);
        // el punto de activacion se arma de nuevo desde donde reaparecio Obby: si ya lo habia
        // pasado, no baja de golpe a lo lejos; espera a que lo vuelva a cruzar
        if (activarEn != null && obby != null)
            ladoInicial = obby.transform.position.x < activarEn.position.x ? -1 : 1;
        StartCoroutine(Ciclo());
    }

    // Ese punto esta dentro de lo que muestra la camara (con un poquito de margen)?
    internal static bool EnPantalla(Vector2 punto)
    {
        var c = Pantalla.Camara;
        if (c == null) return false;
        Vector3 v = c.WorldToViewportPoint(punto);
        return v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
    }

    static void BuscarMapas()
    {
        mapas = new List<Tilemap>();
        int capa = LayerMask.NameToLayer("Grounded");
        // los del piso (capa Grounded) y el de los minerales que va encima de la roca (si no, al
        // romper la roca el mineral quedaba flotando)
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
            if (tm.gameObject.layer == capa || tm.name == "Minerales") mapas.Add(tm);
    }

    // Rompe lo que tenga el cuerpo del taladro encima mientras baja.
    void Romper()
    {
        if (!romperEstructuras || !bajando) return;
        Bounds b = col.bounds;
        int rotas = RomperArea((Vector2)b.min + new Vector2(0.05f, 0.05f), (Vector2)b.max - new Vector2(0.05f, 0.05f));
        if (rotas > 0 && Time.time - ultimoGolpe > 0.12f)
        {
            ultimoGolpe = Time.time;
            EfectoRomper(b.center, rb);
        }
    }

    /// <summary>
    /// Rompe en pixeles los bloques del nivel (y las cosas rompibles) que haya en esa caja.
    /// Vuelven al volver al checkpoint (ResetAll). Lo usan los dos taladros.
    /// 'toca' (opcional): solo rompe lo que esa forma toca de verdad (ej: la punta en triangulo),
    /// no todo lo que cae en la caja.
    /// </summary>
    internal static int RomperArea(Vector2 min, Vector2 max, System.Func<Bounds, bool> toca = null)
    {
        // la primera vez en cada escena (los de la escena anterior ya no estan)
        if (mapas == null || mapas.Count == 0 || mapas[0] == null) BuscarMapas();

        int rotas = 0;
        foreach (var tm in mapas) if (tm != null) rotas += RomperBloques(tm, min, max, toca);

        // cosas rompibles sueltas (las mismas que rompe la sierra)
        var filtro = new ContactFilter2D(); filtro.NoFilter();
        int n = Physics2D.OverlapArea(min, max, filtro, s_romper);
        for (int i = 0; i < n; i++)
        {
            var d = s_romper[i] != null ? s_romper[i].GetComponentInParent<Destructible>() : null;
            if (d == null || !d.isActiveAndEnabled) continue;
            if (toca != null && !toca(s_romper[i].bounds)) continue;
            d.Break(); rotas++;
        }
        return rotas;
    }

    // Ruido de roca rota, temblor (solo si se ve: uno lejos no sacude la pantalla) y polvo del techo.
    internal static void EfectoRomper(Vector2 donde, Rigidbody2D quien, float volumen = 1f)
    {
        Sonidos.PlayEn(null, "roca_rompe", donde, Sonidos.EnPantalla, volumen);
        var cam = CameraFollow2D.Principal;
        if (cam != null && EnPantalla(donde)) cam.Shake(0.15f, 0.12f);
        PolvoDelTecho.Sacudir(donde, 2f, 4, quien);
    }

    // Mientras baja, la cueva tiembla un poco: cae polvo del techo cerca.
    float proximoPolvo;
    void PolvoAlBajar()
    {
        if (!bajando || Time.time < proximoPolvo) return;
        proximoPolvo = Time.time + 0.3f;
        PolvoDelTecho.Sacudir(col.bounds.center, 1.5f, 2, rb);
    }

    // Los bloques del tilemap que caen dentro de la caja se deshacen en pixeles.
    static int RomperBloques(Tilemap tm, Vector2 min, Vector2 max, System.Func<Bounds, bool> toca)
    {
        Vector3Int a = tm.WorldToCell(min), z = tm.WorldToCell(max);
        var tr = tm.GetComponent<TilemapRenderer>();
        int rotas = 0;
        for (int y = a.y; y <= z.y; y++)
            for (int x = a.x; x <= z.x; x++)
            {
                var celda = new Vector3Int(x, y, 0);
                if (!tm.HasTile(celda)) continue;
                if (toca != null)
                {
                    // el bloque, un poquito achicado: rozarlo con la puntita no lo rompe
                    Vector3 tam = Vector3.Scale(tm.cellSize, tm.transform.lossyScale);
                    if (!toca(new Bounds(tm.GetCellCenterWorld(celda), tam * 0.8f))) continue;
                }

                Sprite s = tm.GetSprite(celda);
                Color color = tm.GetColor(celda);
                rotos.Add(new BloqueRoto {
                    tm = tm, celda = celda, tile = tm.GetTile(celda), color = color,
                    giro = tm.GetTransformMatrix(celda), flags = tm.GetTileFlags(celda) });
                tm.SetTile(celda, null);
                rotas++;
                if (s == null) continue;

                var go = new GameObject("Bloque roto");
                go.transform.position = tm.GetCellCenterWorld(celda);
                go.transform.localScale = tm.transform.lossyScale;
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = s;
                r.color = color * tm.color;
                if (tr != null) { r.sortingLayerID = tr.sortingLayerID; r.sortingOrder = tr.sortingOrder + 1; r.sharedMaterial = tr.sharedMaterial; }
                if (!EnemigoFX.Pixelar(r, null, 1f)) EnemigoFX.Polvo(r.bounds, r, 2);
                Destroy(go);
            }
        return rotas;
    }
}
