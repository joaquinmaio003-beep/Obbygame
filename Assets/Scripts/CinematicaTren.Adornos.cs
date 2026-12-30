using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Parte de CinematicaTren: LAS PLANTAS DE LA CORNISA. Los arboles, arbustos y yuyos son dibujos sueltos apoyados en el
// piso: cuando se rompe, los que se quedan sin nada abajo se deshacen en pixeles con el. Los encuentra solo.
public partial class CinematicaTren
{
    readonly List<SpriteRenderer> plantasRotas = new();

    // Los dibujos plantados en el piso cerca de Obby, esten adelante o atras. No cuentan: Obby, el soldado, los rayos de
    // sol, el paisaje de lejos ni la cueva (que es mucho mas ancha).
    List<SpriteRenderer> PlantasCerca(float suelo)
    {
        var l = new List<SpriteRenderer>();
        float x = obby.transform.position.x;
        foreach (var r in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.sprite == null) continue;
            Bounds b = r.bounds;
            if (Mathf.Abs(b.center.x - x) > 14f || b.size.x > 10f || b.size.x < 0.25f) continue;
            if (b.min.y < suelo - 4f || b.min.y > suelo + 0.5f || b.max.y < suelo + 0.1f) continue;   // no sale del piso
            if (r.transform.IsChildOf(obby.transform) || (actor != null && r.transform.IsChildOf(actor.transform))) continue;
            if (r.GetComponentInParent<LightShaft>() != null || r.GetComponentInParent<PaisajeEnMovimiento>() != null
                || r.GetComponentInParent<ParallaxBackground>() != null || r.GetComponentInParent<Cielo>() != null) continue;
            l.Add(r);
        }
        return l;
    }

    // Rompe las que se quedaron sin piso abajo. Mira el medio y un poco para cada lado: si a una le falta un pedazo, tambien.
    void RomperPlantas(List<SpriteRenderer> plantas, Tilemap piso, int fila)
    {
        for (int i = plantas.Count - 1; i >= 0; i--)
        {
            var r = plantas[i];
            Bounds b = r.bounds;
            float lados = Mathf.Min(b.extents.x * 0.7f, 1.1f);   // un arbol: el tronco, no la copa
            if (HayPiso(piso, b.center.x, fila) && HayPiso(piso, b.center.x - lados, fila) && HayPiso(piso, b.center.x + lados, fila)) continue;
            EnemigoFX.Pixelar(r, null, 0.6f);
            r.enabled = false;
            plantasRotas.Add(r);
            plantas.RemoveAt(i);
        }
    }

    static bool HayPiso(Tilemap piso, float x, int fila)
    {
        Vector3 alto = piso.GetCellCenterWorld(new Vector3Int(0, fila, 0));
        return piso.HasTile(new Vector3Int(piso.WorldToCell(new Vector3(x, alto.y, 0f)).x, fila, 0));
    }

    // Si vuelve a empezar, el piso y sus plantas estan enteros otra vez.
    void PonerPlantas()
    {
        foreach (var r in plantasRotas) if (r != null) r.enabled = true;
        plantasRotas.Clear();
    }
}
