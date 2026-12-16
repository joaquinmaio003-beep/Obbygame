using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

// Parte de AmbienteCueva: gotas que caen del techo y brillos en los minerales.
public partial class AmbienteCueva
{
    [Header("Gotas del techo")]
    public bool gotas = true;
    [Tooltip("Cuantas gotas caen por segundo, mas o menos, en lo que se ve.")]
    public float gotasPorSegundo = 1.2f;
    public Color colorGota = new Color(0.6f, 0.8f, 1f, 0.9f);
    [Tooltip("Gravedad de la gota.")]
    public float gravedadGota = 20f;
    [Tooltip("Sonido al caer al piso (opcional: vacio = sin sonido).")]
    public AudioClip sonidoGota;
    [Range(0f, 1f)] public float volumenGota = 0.35f;

    [Header("Brillos en los minerales")]
    public bool brillos = true;
    [Tooltip("Cuantos destellos por segundo, mas o menos, entre los minerales que se ven.")]
    public float brillosPorSegundo = 0.8f;
    public Color colorBrillo = new Color(0.85f, 0.95f, 1f, 1f);
    [Tooltip("Que tan fuerte ilumina el destello alrededor.")]
    public float luzBrillo = 1.2f;

    // ---- gotas ----

    enum Fase { Libre, Colgando, Cayendo, Salpicando }
    class Gota
    {
        public SpriteRenderer r; public Fase fase; public float t, dura, vel, pisoY;
        public SpriteRenderer[] salpicon; public Vector2[] velSalpicon;
    }
    readonly List<Gota> listaGotas = new();
    float proximaGota;

    void ActualizarGotas(Rect vista)
    {
        float dt = Time.deltaTime;
        if (Time.time >= proximaGota)
        {
            proximaGota = Time.time + Random.Range(0.5f, 1.5f) / Mathf.Max(0.05f, gotasPorSegundo);
            IntentarGota(vista);
        }
        foreach (var g in listaGotas) if (g.fase != Fase.Libre) MoverGota(g, dt);
    }

    // Busca un pedazo de techo a la vista con piso abajo y arma ahi una gota colgando.
    void IntentarGota(Rect vista)
    {
        for (int intento = 0; intento < 6; intento++)
        {
            var p = new Vector2(Random.Range(vista.xMin, vista.xMax), Random.Range(vista.yMin, vista.yMax));
            if (AdentroDeLaRoca(p)) continue;
            var techo = Physics2D.Raycast(p, Vector2.up, 15f, piso);
            if (techo.collider == null || techo.normal.y > -0.5f) continue;   // arriba no hay techo
            var suelo = Physics2D.Raycast(techo.point + Vector2.down * 0.05f, Vector2.down, 40f, piso);
            if (suelo.collider == null) continue;                              // cae a un pozo: no

            var g = GotaLibre();
            g.fase = Fase.Colgando; g.t = 0f; g.dura = Random.Range(0.4f, 0.9f); g.vel = 0f;
            g.pisoY = suelo.point.y;
            g.r.enabled = true;
            g.r.color = colorGota;
            g.r.transform.position = new Vector3(techo.point.x, techo.point.y - pixel, 0f);
            return;
        }
    }

    Gota GotaLibre()
    {
        foreach (var g in listaGotas) if (g.fase == Fase.Libre) return g;
        var n = new Gota { r = NuevoPixel("Gota", -1), salpicon = new SpriteRenderer[4], velSalpicon = new Vector2[4] };
        for (int i = 0; i < n.salpicon.Length; i++)
        {
            n.salpicon[i] = NuevoPixel("Salpicon", -1);
            n.salpicon[i].transform.localScale = new Vector3(pixel, pixel, 1f);
            n.salpicon[i].enabled = false;
        }
        listaGotas.Add(n);
        return n;
    }

    void MoverGota(Gota g, float dt)
    {
        g.t += dt;
        var tr = g.r.transform;
        switch (g.fase)
        {
            case Fase.Colgando:   // se va formando pegada al techo
                float k = Mathf.Clamp01(g.t / g.dura);
                tr.localScale = new Vector3(pixel, pixel * Mathf.Lerp(0.5f, 1.5f, k), 1f);
                if (k >= 1f) { g.fase = Fase.Cayendo; tr.localScale = new Vector3(pixel, pixel * 2f, 1f); }
                break;

            case Fase.Cayendo:
                g.vel += gravedadGota * dt;
                var p = tr.position;
                p.y -= g.vel * dt;
                if (p.y - pixel > g.pisoY) { tr.position = p; break; }
                // toco el piso: se deshace en pixelitos que saltan para los costados
                g.r.enabled = false;
                g.fase = Fase.Salpicando; g.t = 0f;
                for (int i = 0; i < g.salpicon.Length; i++)
                {
                    g.salpicon[i].enabled = true;
                    g.salpicon[i].color = colorGota;
                    g.salpicon[i].transform.position = new Vector3(p.x, g.pisoY + pixel * 0.5f, 0f);
                    g.velSalpicon[i] = new Vector2((i % 2 == 0 ? -1f : 1f) * Random.Range(0.4f, 1.2f), Random.Range(1.2f, 2.2f));
                }
                if (sonidoGota != null) Sonidos.PlayEn(sonidoGota, p, Sonidos.EnPantalla * 0.5f);
                break;

            case Fase.Salpicando:
                const float vida = 0.35f;
                for (int i = 0; i < g.salpicon.Length; i++)
                {
                    g.velSalpicon[i].y -= gravedadGota * 0.5f * dt;
                    g.salpicon[i].transform.position += (Vector3)(g.velSalpicon[i] * dt);
                    var c = colorGota; c.a *= 1f - g.t / vida;
                    g.salpicon[i].color = c;
                }
                if (g.t >= vida)
                {
                    foreach (var s in g.salpicon) s.enabled = false;
                    g.fase = Fase.Libre;
                }
                break;
        }
    }

    // ---- brillos en los minerales ----

    struct Mineral { public Vector2 centro, medio; public Tilemap tm; public Vector3Int celda; }   // medio = la mitad del tamano del dibujo
    readonly List<Mineral> minerales = new();
    readonly List<int> aLaVista = new();

    class Brillo { public SpriteRenderer h, v; public Light2D luz; public float t; public bool activo; }
    readonly List<Brillo> listaBrillos = new();
    float proximoBrillo;

    // Los minerales son tiles pintados (Minerals_Decorations): se anota donde esta cada uno.
    void BuscarMinerales()
    {
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            var cajas = tm.cellBounds;
            foreach (var celda in cajas.allPositionsWithin)
            {
                var tile = tm.GetTile(celda);
                if (tile == null || !tile.name.Contains("Mineral")) continue;
                var s = tm.GetSprite(celda);
                Vector2 medio = s != null ? (Vector2)Vector3.Scale(s.bounds.extents, tm.transform.lossyScale) : Vector2.one * 0.3f;
                minerales.Add(new Mineral { centro = tm.GetCellCenterWorld(celda), medio = medio, tm = tm, celda = celda });
            }
        }
    }

    void ActualizarBrillos(Rect vista)
    {
        float dt = Time.deltaTime;
        if (minerales.Count > 0 && Time.time >= proximoBrillo)
        {
            proximoBrillo = Time.time + Random.Range(0.5f, 1.5f) / Mathf.Max(0.05f, brillosPorSegundo);
            aLaVista.Clear();
            for (int i = 0; i < minerales.Count; i++) if (vista.Contains(minerales[i].centro) && SigueAhi(minerales[i])) aLaVista.Add(i);
            if (aLaVista.Count > 0)
            {
                var m = minerales[aLaVista[Random.Range(0, aLaVista.Count)]];
                // un punto adentro del dibujo, no en el borde
                var punto = m.centro + new Vector2(Random.Range(-0.5f, 0.5f) * m.medio.x, Random.Range(-0.5f, 0.5f) * m.medio.y);
                var b = BrilloLibre();
                b.activo = true; b.t = 0f;
                b.h.transform.position = b.v.transform.position = b.luz.transform.position = new Vector3(punto.x, punto.y, 0f);
                b.h.enabled = b.v.enabled = b.luz.enabled = true;
            }
        }

        // cada destello: una crucecita que crece y se achica, con una luz chiquita que se prende y apaga
        const float dura = 0.5f;
        foreach (var b in listaBrillos)
        {
            if (!b.activo) continue;
            b.t += dt;
            float k = Mathf.Sin(Mathf.Clamp01(b.t / dura) * Mathf.PI);
            float largo = pixel * (1f + 2f * k);
            b.h.transform.localScale = new Vector3(largo, pixel, 1f);
            b.v.transform.localScale = new Vector3(pixel, largo, 1f);
            var c = colorBrillo; c.a = k;
            b.h.color = b.v.color = c;
            b.luz.intensity = luzBrillo * k;
            if (b.t >= dura) { b.activo = false; b.h.enabled = b.v.enabled = b.luz.enabled = false; }
        }
    }

    // el taladro lo pudo haber roto (vuelve al volver al checkpoint)
    static bool SigueAhi(Mineral m) => m.tm != null && m.tm.HasTile(m.celda);

    Brillo BrilloLibre()
    {
        foreach (var b in listaBrillos) if (!b.activo) return b;
        var n = new Brillo { h = NuevoPixel("Brillo", 1), v = NuevoPixel("Brillo", 1) };   // delante del mineral
        n.luz = Luces.Punto(transform, Vector3.zero, colorBrillo, 0f, 0.7f, "Luz del brillo");
        listaBrillos.Add(n);
        return n;
    }
}
