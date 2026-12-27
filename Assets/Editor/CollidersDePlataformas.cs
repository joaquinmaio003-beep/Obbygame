#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Menu Obby > Poner colliders a lo seleccionado.
/// - TILEMAP elegido: a los tiles que todavia no estan cubiertos por ningun collider del tilemap
///   (los que hiciste a mano se respetan) les arma UN Polygon Collider 2D nuevo pegado al dibujo,
///   pixel por pixel (lo transparente no cuenta), todos juntos sin costuras (asi Obby no se traba
///   en las uniones). El PASTO no va pixel por pixel: lleva el borde recto y mas hundido, para que
///   Obby pise entre los pastitos y no en la punta (ver 'Hundido'). Las decoraciones
///   (ver 'Decoraciones') no llevan collider. Si lo tocas dos veces, la segunda no agrega nada.
/// - Objeto con dibujo (SpriteRenderer) elegido: le pone un Polygon Collider 2D con la forma del
///   dibujo. Los que ya tienen collider no se tocan.
/// Todo queda en la capa Grounded (la del piso). Se deshace con Ctrl+Z.
/// </summary>
public static class CollidersDePlataformas
{
    const string Menu = "Obby/Poner colliders a lo seleccionado";

    // Tiles que NO llevan collider: si el nombre del tile tiene alguna de estas palabras.
    static readonly string[] Decoraciones = { "Mineral" };

    // Suavizado del borde, en pixeles del dibujo: los escalones chiquitos se vuelven una linea recta
    // o diagonal que nunca se aleja del dibujo mas que esto. 0 = pixel por pixel, sin suavizar.
    const float Suavizado = 1f;

    // PASTO: los tiles de este dibujo llevan el borde recto, metido para adentro estos pixeles.
    const string DibujoPasto = "new_floor_obby";
    const int Hundido = 5;          // de arriba (5 de 16 = 0.31, como los puestos a mano)
    const int MetidoCostado = 2;    // de los costados
    const int MetidoAbajo = 1;
    const int HundidoPiedra = 3;    // lo que ya viene hundido el dibujo del piso de piedra

    [MenuItem(Menu)]
    static void Poner()
    {
        int capa = LayerMask.NameToLayer("Grounded");
        if (capa < 0)
        {
            Debug.LogWarning("No existe la capa Grounded: no se puso ningun collider.");
            return;
        }

        Undo.SetCurrentGroupName("Poner colliders a las plataformas");
        int grupo = Undo.GetCurrentGroup();
        Physics2D.SyncTransforms();

        string informe = "";
        foreach (var elegido in Selection.gameObjects)
        {
            foreach (var tm in elegido.GetComponentsInChildren<Tilemap>(true))
                informe += "\n" + EnTilemap(tm, capa);

            int nuevos = 0, yaTenian = 0;
            foreach (var sr in elegido.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var go = sr.gameObject;
                if (go.GetComponent<Collider2D>() != null) { yaTenian++; continue; }
                Undo.AddComponent<PolygonCollider2D>(go);   // toma la forma del dibujo solo
                PonerCapa(go, capa);
                nuevos++;
            }
            if (nuevos + yaTenian > 0)
                informe += "\n" + elegido.name + ": " + nuevos + " dibujo(s) con collider nuevo, " + yaTenian + " ya tenian.";
        }

        Undo.CollapseUndoOperations(grupo);
        Debug.Log("Colliders:" + (informe == "" ? " no habia tilemaps ni dibujos en lo elegido." : informe));
    }

    // ---- tilemap ----

    static string EnTilemap(Tilemap tm, int capa)
    {
        var go = tm.gameObject;
        var hechos = new List<Collider2D>();
        foreach (var c in go.GetComponents<Collider2D>())
            if (c.enabled && !c.isTrigger && !(c is TilemapCollider2D)) hechos.Add(c);

        // si el tilemap ya arma sus colliders solo (Tilemap Collider 2D), no hace falta nada
        var propio = go.GetComponent<TilemapCollider2D>();
        if (propio != null && propio.enabled)
            return tm.name + ": ya tiene un Tilemap Collider 2D, no se agrego nada.";

        // 1) los PIXELES de los tiles que faltan (los que se ven: no los transparentes)
        Vector3 celda = Vector3.Scale(tm.layoutGrid.cellSize, tm.transform.lossyScale);
        int faltan = 0, cubiertos = 0, decoracion = 0;
        float res = 0f;   // pixeles por unidad de los tiles
        var pixeles = new HashSet<Vector2Int>();
        var texturas = new Dictionary<Texture2D, Color32[]>();
        foreach (var pos in tm.cellBounds.allPositionsWithin)
        {
            var tile = tm.GetTile(pos);
            if (tile == null) continue;
            if (EsDecoracion(tile.name)) { decoracion++; continue; }
            if (Cubierto(tm.GetCellCenterWorld(pos), celda, hechos)) { cubiertos++; continue; }
            var sprite = tm.GetSprite(pos);
            if (sprite == null) continue;
            if (res <= 0f) res = sprite.pixelsPerUnit;
            if (EsPasto(tm, pos)) MarcarPasto(tm, pos, res, pixeles);
            else MarcarPixeles(tm, pos, sprite, res, pixeles, texturas);
            faltan++;
        }

        if (faltan == 0)
            return tm.name + ": todos los tiles ya tenian collider (" + cubiertos + " cubiertos, " + decoracion + " decoraciones sin collider).";

        // 2) los pixeles juntados en rectangulos, y Unity los une en un solo contorno pegado al dibujo
        var copiaGo = new GameObject("_colliders_temporal") { hideFlags = HideFlags.HideAndDontSave };
        copiaGo.transform.SetParent(tm.transform.parent, false);
        copiaGo.transform.localPosition = tm.transform.localPosition;
        copiaGo.transform.localRotation = tm.transform.localRotation;
        copiaGo.transform.localScale = tm.transform.localScale;
        try
        {
            var rb = copiaGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var compuesto = copiaGo.AddComponent<CompositeCollider2D>();
            compuesto.geometryType = CompositeCollider2D.GeometryType.Polygons;
            compuesto.generationType = CompositeCollider2D.GenerationType.Manual;
            foreach (var r in Rectangulos(pixeles))
            {
                var caja = copiaGo.AddComponent<BoxCollider2D>();
                caja.offset = new Vector2((r.xMin + r.xMax) * 0.5f, (r.yMin + r.yMax) * 0.5f) / res;
                caja.size = new Vector2(r.width, r.height) / res;
                caja.compositeOperation = Collider2D.CompositeOperation.Merge;
            }
            compuesto.GenerateGeometry();

            if (compuesto.pathCount == 0)
                return tm.name + ": no se pudo armar la forma de los " + faltan + " tiles que faltan (no se agrego nada).";

            // el contorno pasa a un Polygon Collider 2D del tilemap de verdad (misma posicion: mismos puntos)
            var nuevo = Undo.AddComponent<PolygonCollider2D>(go);
            nuevo.pathCount = compuesto.pathCount;
            var puntos = new List<Vector2>();
            for (int i = 0; i < compuesto.pathCount; i++)
            {
                puntos.Clear();
                compuesto.GetPath(i, puntos);
                nuevo.SetPath(i, Suavizar(puntos, Suavizado / res));
            }
            PonerCapa(go, capa);

            return tm.name + ": collider nuevo para " + faltan + " tiles (" + nuevo.pathCount + " pedazos). " +
                   cubiertos + " ya estaban cubiertos por tus colliders y " + decoracion + " son decoraciones sin collider.";
        }
        finally
        {
            Object.DestroyImmediate(copiaGo);
        }
    }

    // El pasto: la celda entera, metida para adentro en los lados que dan al aire. Si al lado sigue el
    // piso de piedra (que va menos hundido), baja de a poco: un escalon ahi lo trabaria a Obby.
    static void MarcarPasto(Tilemap tm, Vector3Int pos, float res, HashSet<Vector2Int> pixeles)
    {
        Vector3 esquina = tm.CellToLocal(pos) * res;
        int x0 = Mathf.RoundToInt(esquina.x), y0 = Mathf.RoundToInt(esquina.y);
        int ancho = Mathf.RoundToInt(tm.layoutGrid.cellSize.x * res), alto = Mathf.RoundToInt(tm.layoutGrid.cellSize.y * res);

        bool arriba = !HayPiso(tm, pos + Vector3Int.up);
        int desdeX = HayPiso(tm, pos + Vector3Int.left) ? 0 : MetidoCostado;
        int hastaX = HayPiso(tm, pos + Vector3Int.right) ? ancho : ancho - MetidoCostado;
        int desdeY = HayPiso(tm, pos + Vector3Int.down) ? 0 : MetidoAbajo;
        bool piedraIzq = arriba && PiedraAlRas(tm, pos + Vector3Int.left);
        bool piedraDer = arriba && PiedraAlRas(tm, pos + Vector3Int.right);

        for (int x = desdeX; x < hastaX; x++)
        {
            int hundido = arriba ? Hundido : 0;
            if (piedraIzq) hundido = Mathf.Min(hundido, HundidoPiedra + x / 5);
            if (piedraDer) hundido = Mathf.Min(hundido, HundidoPiedra + (ancho - 1 - x) / 5);
            for (int y = desdeY; y < alto - hundido; y++) pixeles.Add(new Vector2Int(x0 + x, y0 + y));
        }
    }

    static bool EsPasto(Tilemap tm, Vector3Int pos)
    {
        var s = tm.GetSprite(pos);
        return s != null && s.texture != null && s.texture.name == DibujoPasto;
    }

    // Hay un tile que no es decoracion?
    static bool HayPiso(Tilemap tm, Vector3Int pos)
    {
        var t = tm.GetTile(pos);
        return t != null && !EsDecoracion(t.name);
    }

    // Ahi sigue el piso, a la misma altura, pero de piedra?
    static bool PiedraAlRas(Tilemap tm, Vector3Int pos)
    {
        return HayPiso(tm, pos) && !EsPasto(tm, pos) && !HayPiso(tm, pos + Vector3Int.up);
    }

    // Marca cada pixel visible del tile (alfa de la mitad para arriba), en la grilla de pixeles del
    // tilemap. Respeta los tiles girados o dados vuelta.
    static void MarcarPixeles(Tilemap tm, Vector3Int pos, Sprite sprite, float res,
                              HashSet<Vector2Int> pixeles, Dictionary<Texture2D, Color32[]> texturas)
    {
        var tex = sprite.texture;
        if (!texturas.TryGetValue(tex, out var px)) { px = Leer(tex); texturas[tex] = px; }

        Rect r = sprite.rect;
        Vector3 ancla = tm.CellToLocalInterpolated(pos + tm.tileAnchor);
        Matrix4x4 giro = tm.GetTransformMatrix(pos);
        float ppu = sprite.pixelsPerUnit;
        int x0 = (int)r.x, y0 = (int)r.y, w = (int)r.width, h = (int)r.height;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (px[(y0 + y) * tex.width + x0 + x].a < 128) continue;
                var off = new Vector2(x + 0.5f - sprite.pivot.x, y + 0.5f - sprite.pivot.y) / ppu;
                Vector3 local = ancla + giro.MultiplyPoint3x4(off);
                pixeles.Add(new Vector2Int(Mathf.FloorToInt(local.x * res), Mathf.FloorToInt(local.y * res)));
            }
    }

    // Los colores de una textura aunque no este marcada como legible (la copia por la placa de video).
    static Color32[] Leer(Texture2D tex)
    {
        if (tex.isReadable) return tex.GetPixels32();
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var antes = RenderTexture.active;
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var copia = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
        copia.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        copia.Apply();
        RenderTexture.active = antes;
        RenderTexture.ReleaseTemporary(rt);
        var px = copia.GetPixels32();
        Object.DestroyImmediate(copia);
        return px;
    }

    // Junta los pixeles en rectangulos: tramos seguidos de cada fila, y si la fila de arriba tiene
    // el mismo tramo, lo estira (asi un bloque lleno es un solo rectangulo y no 256 pixeles).
    static List<RectInt> Rectangulos(HashSet<Vector2Int> pixeles)
    {
        var filas = new SortedDictionary<int, List<int>>();
        foreach (var p in pixeles)
        {
            if (!filas.TryGetValue(p.y, out var xs)) filas[p.y] = xs = new List<int>();
            xs.Add(p.x);
        }

        var hechos = new List<RectInt>();
        var abiertos = new Dictionary<(int, int), RectInt>();   // tramo (desde, hasta) -> rectangulo que crece
        int filaAnterior = int.MinValue;
        foreach (var fila in filas)
        {
            // si se salteo una fila, lo abierto ya no sigue
            if (fila.Key != filaAnterior + 1) { hechos.AddRange(abiertos.Values); abiertos.Clear(); }
            filaAnterior = fila.Key;

            var xs = fila.Value;
            xs.Sort();
            var siguen = new Dictionary<(int, int), RectInt>();
            for (int i = 0; i < xs.Count;)
            {
                int desde = xs[i], hasta = desde + 1;
                i++;
                while (i < xs.Count && xs[i] == hasta) { hasta++; i++; }
                var clave = (desde, hasta);
                if (abiertos.TryGetValue(clave, out var r)) { r.height++; abiertos.Remove(clave); }
                else r = new RectInt(desde, fila.Key, hasta - desde, 1);
                siguen[clave] = r;
            }
            hechos.AddRange(abiertos.Values);   // los que no siguieron en esta fila se cierran
            abiertos = siguen;
        }
        hechos.AddRange(abiertos.Values);
        return hechos;
    }

    // Saca los puntos de un contorno cerrado que se apartan menos que 'tolerancia' de la linea entre
    // sus vecinos (Douglas-Peucker): los escalones de un pixel quedan como una diagonal lisa.
    static List<Vector2> Suavizar(List<Vector2> contorno, float tolerancia)
    {
        int n = contorno.Count;
        if (tolerancia <= 0f || n < 4) return new List<Vector2>(contorno);

        // se corta el contorno en el punto mas lejano al primero: quedan dos tramos abiertos
        int lejos = 0;
        float max = -1f;
        for (int i = 1; i < n; i++)
        {
            float d = (contorno[i] - contorno[0]).sqrMagnitude;
            if (d > max) { max = d; lejos = i; }
        }
        var queda = new bool[n];
        queda[0] = queda[lejos] = true;
        Tramo(contorno, 0, lejos, tolerancia, queda);
        Tramo(contorno, lejos, n, tolerancia, queda);   // n = vuelve al primero

        var salida = new List<Vector2>();
        for (int i = 0; i < n; i++) if (queda[i]) salida.Add(contorno[i]);
        return salida.Count >= 3 ? salida : new List<Vector2>(contorno);
    }

    // Un tramo de 'desde' a 'hasta' (hasta == Count = el primer punto): deja el punto mas apartado
    // de la recta si se aparta mas que la tolerancia, y sigue con las dos mitades.
    static void Tramo(List<Vector2> c, int desde, int hasta, float tolerancia, bool[] queda)
    {
        if (hasta - desde < 2) return;
        Vector2 a = c[desde], b = c[hasta % c.Count];
        Vector2 ab = b - a;
        float largo = ab.magnitude;
        int peor = -1;
        float peorD = tolerancia;
        for (int i = desde + 1; i < hasta; i++)
        {
            Vector2 ap = c[i] - a;
            float d = largo > 1e-6f ? Mathf.Abs(ab.x * ap.y - ab.y * ap.x) / largo : ap.magnitude;
            if (d > peorD) { peorD = d; peor = i; }
        }
        if (peor < 0) return;
        queda[peor] = true;
        Tramo(c, desde, peor, tolerancia, queda);
        Tramo(c, peor, hasta, tolerancia, queda);
    }

    static bool EsDecoracion(string nombre)
    {
        foreach (var palabra in Decoraciones)
            if (nombre.Contains(palabra)) return true;
        return false;
    }

    // Ya lo cubre un collider hecho a mano: el centro o algun punto adentro de la celda cae en uno.
    static bool Cubierto(Vector3 centro, Vector3 celda, List<Collider2D> hechos)
    {
        float dx = celda.x * 0.3f, dy = celda.y * 0.3f;
        foreach (var c in hechos)
        {
            if (c.OverlapPoint(centro)) return true;
            if (c.OverlapPoint(centro + new Vector3(-dx, -dy))) return true;
            if (c.OverlapPoint(centro + new Vector3(dx, -dy))) return true;
            if (c.OverlapPoint(centro + new Vector3(-dx, dy))) return true;
            if (c.OverlapPoint(centro + new Vector3(dx, dy))) return true;
        }
        return false;
    }

    static void PonerCapa(GameObject go, int capa)
    {
        if (go.layer == capa) return;
        Undo.RecordObject(go, "Capa Grounded");
        go.layer = capa;
    }

    // El boton solo se puede tocar con algo elegido en la Hierarchy.
    [MenuItem(Menu, true)]
    static bool HayAlgoElegido() => Selection.gameObjects.Length > 0;
}
#endif
