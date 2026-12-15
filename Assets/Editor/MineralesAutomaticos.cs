#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Menu Obby > Poner minerales en lo seleccionado: elegis el Tilemap del nivel y reparte solo los
/// tiles de minerales (Minerals_Decorations) ADENTRO de la roca, en tiles rodeados de roca por todos
/// lados (asi nunca tapa los bordes por donde se camina), en grupitos de 2 o 3 pegados del mismo
/// color, y cada grupo de un color distinto al anterior, separados entre si.
/// No cambia ni rompe ningun tile del nivel: los minerales van en un tilemap aparte, "Minerales",
/// que se dibuja encima (se crea solo, al lado del tuyo, sin collider). Respeta los minerales que
/// ya pusiste. Cada vez que lo tocas agrega mas; se deshace con Ctrl+Z.
/// </summary>
public static class MineralesAutomaticos
{
    const string Menu = "Obby/Poner minerales en lo seleccionado";
    const string NombreCapa = "Minerales";

    // Mas o menos 1 GRUPO cada tantos lugares posibles (mas alto = menos grupos).
    const int GrupoCada = 30;
    // Cuantos minerales tiene cada grupo (al azar entre estos dos), todos del mismo color y pegados.
    const int GrupoMin = 2, GrupoMax = 3;
    // Distancia minima entre dos grupos, en tiles.
    const int Separacion = 4;
    // Los tiles con esta palabra en el nombre son los minerales.
    const string Palabra = "Minerals_Decorations";
    // Encima de estos tiles NO van minerales: la tierra con pasto (piso del bosque) y su pendiente.
    static readonly string[] SinMinerales = { "new_floor_obby", "caida" };

    [MenuItem(Menu)]
    static void Poner()
    {
        var minerales = BuscarMinerales();
        if (minerales.Count == 0)
        {
            Debug.LogWarning("No encontre tiles de minerales (" + Palabra + ") en el proyecto.");
            return;
        }

        Undo.SetCurrentGroupName("Poner minerales");
        int grupo = Undo.GetCurrentGroup();
        string informe = "";
        foreach (var elegido in Selection.gameObjects)
            foreach (var tm in elegido.GetComponentsInChildren<Tilemap>(true))
            {
                if (tm.name == NombreCapa) continue;   // la de los minerales no es roca
                informe += "\n" + tm.name + ": " + Repartir(tm, minerales) + " minerales nuevos (en el tilemap " + NombreCapa + ").";
            }
        Undo.CollapseUndoOperations(grupo);

        Debug.Log("Minerales:" + (informe == "" ? " elegi el Tilemap del nivel en la Hierarchy." : informe));
    }

    static List<TileBase> BuscarMinerales()
    {
        var lista = new List<TileBase>();
        foreach (var guid in AssetDatabase.FindAssets(Palabra + " t:TileBase"))
        {
            var tile = AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(guid));
            if (tile != null && tile.name.Contains(Palabra)) lista.Add(tile);
        }
        return lista;
    }

    static int Repartir(Tilemap roca, List<TileBase> minerales)
    {
        var capa = CapaDeMinerales(roca);
        roca.CompressBounds();
        var limites = roca.cellBounds;

        // los que ya estan (los tuyos en el tilemap del nivel y los de la capa), para dejarlos separados
        var hay = new List<Vector3Int>();
        foreach (var pos in limites.allPositionsWithin)
        {
            var t = roca.GetTile(pos);
            if ((t != null && t.name.Contains(Palabra)) || capa.GetTile(pos) != null) hay.Add(pos);
        }

        // lugares posibles: roca con roca alrededor (las 8 de al lado), sin mineral encima
        var lugares = new List<Vector3Int>();
        foreach (var pos in limites.allPositionsWithin)
            if (capa.GetTile(pos) == null && Rodeado(roca, pos) && !EsTierra(roca, pos)) lugares.Add(pos);

        // mezclados, y se arma mas o menos 1 grupo cada 'GrupoCada', respetando la separacion
        Mezclar(lugares);
        int quiero = Mathf.Max(1, lugares.Count / Mathf.Max(1, GrupoCada));

        // los colores en orden mezclado y se van turnando: dos grupos seguidos nunca son del mismo color
        var colores = PorColor(minerales);
        Mezclar(colores);
        int turno = 0;

        Undo.RegisterCompleteObjectUndo(capa, "Poner minerales");
        int grupos = 0, puestos = 0;
        var grupo = new List<Vector3Int>();
        foreach (var semilla in lugares)
        {
            if (grupos >= quiero) break;
            if (capa.GetTile(semilla) != null || Cerca(semilla, hay)) continue;

            // el grupo crece desde la semilla a lugares pegados (tambien en diagonal)
            grupo.Clear();
            grupo.Add(semilla);
            int tam = Random.Range(GrupoMin, GrupoMax + 1);
            for (int intento = 0; intento < 20 && grupo.Count < tam; intento++)
            {
                var desde = grupo[Random.Range(0, grupo.Count)];
                var al = desde + new Vector3Int(Random.Range(-1, 2), Random.Range(-1, 2), 0);
                if (grupo.Contains(al) || capa.GetTile(al) != null || !Rodeado(roca, al) || EsTierra(roca, al) || Cerca(al, hay)) continue;
                grupo.Add(al);
            }
            if (grupo.Count < GrupoMin) continue;   // no entro: se prueba en otro lado

            var color = colores[turno++ % colores.Count];
            foreach (var pos in grupo) capa.SetTile(pos, color[Random.Range(0, color.Count)]);
            hay.AddRange(grupo);
            grupos++;
            puestos += grupo.Count;
        }
        return puestos;
    }

    // Los minerales del mismo color estan en la misma fila del dibujo: se juntan por fila.
    static List<List<TileBase>> PorColor(List<TileBase> minerales)
    {
        var filas = new SortedDictionary<float, List<TileBase>>();
        foreach (var m in minerales)
        {
            var s = (m as Tile) != null ? ((Tile)m).sprite : null;
            float fila = s != null ? s.rect.y : 0f;
            if (!filas.TryGetValue(fila, out var lista)) filas[fila] = lista = new List<TileBase>();
            lista.Add(m);
        }
        return new List<List<TileBase>>(filas.Values);
    }

    static void Mezclar<T>(List<T> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (lista[i], lista[j]) = (lista[j], lista[i]);
        }
    }

    // El tilemap "Minerales" al lado del de la roca (mismo lugar y grilla), dibujado justo encima.
    static Tilemap CapaDeMinerales(Tilemap roca)
    {
        var padre = roca.transform.parent;
        if (padre != null)
        {
            var existe = padre.Find(NombreCapa);
            if (existe != null && existe.TryGetComponent<Tilemap>(out var ya)) return ya;
        }

        var go = new GameObject(NombreCapa);
        Undo.RegisterCreatedObjectUndo(go, "Crear tilemap de minerales");
        go.transform.SetParent(padre, false);
        go.transform.localPosition = roca.transform.localPosition;
        go.transform.localRotation = roca.transform.localRotation;
        go.transform.localScale = roca.transform.localScale;

        var tm = go.AddComponent<Tilemap>();
        tm.tileAnchor = roca.tileAnchor;
        var dibujo = go.AddComponent<TilemapRenderer>();
        var dibujoRoca = roca.GetComponent<TilemapRenderer>();
        if (dibujoRoca != null)
        {
            dibujo.sharedMaterial = dibujoRoca.sharedMaterial;   // la misma luz que la roca
            dibujo.sortingLayerID = dibujoRoca.sortingLayerID;
            dibujo.sortingOrder = dibujoRoca.sortingOrder + 1;   // encima de la roca
        }
        return tm;
    }

    // Es roca y las 8 de alrededor tambien: esta adentro, lejos de los bordes por donde se camina.
    static bool Rodeado(Tilemap tm, Vector3Int pos)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (!EsRoca(tm, pos + new Vector3Int(dx, dy, 0))) return false;
        return true;
    }

    static bool EsTierra(Tilemap tm, Vector3Int pos)
    {
        var t = tm.GetTile(pos);
        if (t == null) return false;
        foreach (var palabra in SinMinerales)
            if (t.name.Contains(palabra)) return true;
        return false;
    }

    static bool EsRoca(Tilemap tm, Vector3Int pos)
    {
        var t = tm.GetTile(pos);
        return t != null && !t.name.Contains(Palabra);
    }

    static bool Cerca(Vector3Int pos, List<Vector3Int> hay)
    {
        foreach (var h in hay)
            if (Mathf.Abs(h.x - pos.x) < Separacion && Mathf.Abs(h.y - pos.y) < Separacion) return true;
        return false;
    }

    // El boton solo se puede tocar con algo elegido en la Hierarchy.
    [MenuItem(Menu, true)]
    static bool HayAlgoElegido() => Selection.gameObjects.Length > 0;
}
#endif
