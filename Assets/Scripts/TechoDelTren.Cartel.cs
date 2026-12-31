using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Parte de TechoDelTren: el cartel que pasa, empuja a todos y Obby esquiva. Las variables y las rondas estan en TechoDelTren.cs
public partial class TechoDelTren
{
    // ---- el cartel ----

    IEnumerator Cartel()
    {
        bool saltando = Random.value < 0.5f;   // el hueco: saltando el de abajo, o quedandose en el piso

        Sprite bajo = saltando ? Uno(cartelesBajos, ref ultimoBajo) : null, alto1 = Uno(cartelesAltos, ref ultimoAlto);

        // aviso: titila en el borde justo lo que va a tapar el cartel (el hueco queda libre)
        float alto = Arriba - Techo;
        int cuantas = 0;
        if (saltando) Senal(cuantas++, Techo, bajo != null ? bajo.bounds.size.y : AltoBajo);
        float hueco = saltando ? HuecoSaltando : HuecoAbajo;
        Senal(cuantas++, Techo + hueco, alto - hueco);
        Sonidos.Play(null, "jefe_aviso", 0.8f);
        float borde = Borde;
        for (float k = 0f; k < aviso; k += Time.deltaTime)
        {
            // el aviso va pegado al borde aunque la camara avance
            for (int i = 0; i < cuantas; i++) senales[i].transform.position += Vector3.right * (Borde - borde);
            borde = Borde;
            bool ver = Mathf.Repeat(k * 8f, 1f) < 0.6f;
            for (int i = 0; i < cuantas; i++) senales[i].enabled = ver;
            yield return null;
        }
        foreach (var s in senales) s.enabled = false;

        // viene
        Armar(saltando, hueco, bajo, alto1);
        Sonidos.Play(null, "roca_grande_tira");
        float x = Borde + 2f;
        float vel = Mathf.Lerp(velocidad.x, velocidad.y, Avance);
        bool pego = false;
        while (x > 2f * cam.transform.position.x - Borde - 2f)   // hasta pasar el borde izquierdo (la camara se puede mover)
        {
            x -= vel * Time.deltaTime;
            foreach (var p in partes)
            {
                if (!p.enabled) continue;
                Vector3 q = p.transform.position;
                q.x = x;
                p.transform.position = q;
                if (!pego && Toca(p.bounds)) pego = vidas != null && vidas.Hurt(q, Muerte.Cartel);
                if (pego && estampado == null && vidas.EstaMuerto) Estampar(p);
            }
            if (estampado != null) vel = Mathf.MoveTowards(vel, 5f, 60f * Time.deltaTime);   // pasa despacio, para que se vea
            LlevarAObby();
            if (pata != null && pata.enabled) pata.transform.position = new Vector3(x, pata.transform.position.y, 0f);
            Llevarse(x);
            yield return null;
        }
        SacarCartel();
    }

    // ---- Obby estampado (la ultima vida) ----
    SpriteRenderer estampado;   // el pedazo de cartel donde quedo pegado
    Vector2 lugarEstampado;

    // Queda pegado y se va con el cartel; la camara se queda mirando donde estaba.
    void Estampar(SpriteRenderer parte)
    {
        estampado = parte;
        lugarEstampado = vidas.transform.position - parte.transform.position;
        var cuerpoObby = vidas.GetComponent<Rigidbody2D>();
        if (cuerpoObby != null) cuerpoObby.simulated = false;
        var camara = CameraFollow2D.Principal;
        if (camara == null) return;
        var quieta = new GameObject("Donde quedo la camara").transform;
        quieta.SetParent(transform, false);
        quieta.position = vidas.transform.position;
        camara.Enfocar(quieta);
    }

    void LlevarAObby()
    {
        if (estampado == null || vidas == null) return;
        Bounds b = estampado.bounds;
        lugarEstampado.x = Mathf.MoveTowards(lugarEstampado.x, 0f, 14f * Time.deltaTime);   // del borde al medio del cartel
        Vector3 p = estampado.transform.position + (Vector3)lugarEstampado;
        p.y = b.size.y > 1.2f ? Mathf.Clamp(p.y, b.min.y + 0.5f, b.max.y - 0.5f) : b.center.y;
        p.z = vidas.transform.position.z;
        vidas.transform.position = p;
    }

    // Saca el cartel y a los que se llevo.
    void SacarCartel()
    {
        estampado = null;
        foreach (var e in empujados) if (e.quien != null) Destroy(e.quien);
        empujados.Clear();
        foreach (var p in partes) p.enabled = false;
        if (pata != null) pata.enabled = false;
    }

    // Saca el cartel y a todos los enemigos.
    void Limpiar()
    {
        SacarCartel();
        foreach (var n in naves) if (n != null) { n.Empujada(); Destroy(n.gameObject); }
        naves.Clear();
        foreach (var s in soldados) if (s != null) Destroy(s.gameObject);
    }

    // Un poquito mas chico que el dibujo, para que no parezca injusto.
    bool Toca(Bounds p)
    {
        if (cuerpo == null || !cuerpo.enabled) return false;
        Bounds b = cuerpo.bounds;
        return Mathf.Abs(b.center.x - p.center.x) < b.extents.x + p.extents.x * 0.8f
            && Mathf.Abs(b.center.y - p.center.y) < b.extents.y + p.extents.y - 0.08f;
    }

    // El cartel empuja a todo lo que alcanza: quedan aplastados contra el y se van juntos para afuera.
    // Mira el DIBUJO a la altura de cada uno: a una navecita la agarra la torre y a un soldado el cartel de abajo.
    void Llevarse(float x)
    {
        bool alguno = false;
        for (int i = naves.Count - 1; i >= 0; i--)
        {
            var n = naves[i];
            if (n == null) { naves.RemoveAt(i); continue; }
            Vector3 p = n.transform.position;
            if (p.x + n.HastaDerecha < x - Adelante(p.y - 0.3f, p.y + 0.9f)) continue;
            var pasajero = n.Empujada();
            if (pasajero != null) Empujar(pasajero.transform, pasajero.gameObject, x, 20f);
            Empujar(n.transform, n.gameObject, x, 12f);
            naves.RemoveAt(i);
            alguno = true;
        }
        foreach (var s in soldados)
        {
            if (s == null || s.Muerto || !s.gameObject.activeSelf) continue;
            Bounds b = s.Cuerpo.bounds;
            // el que ya va aplastado contra el cartel empuja al que sigue
            if (b.max.x + 0.05f < x - Adelante(b.min.y, b.max.y) - apilados * 0.8f) continue;
            s.LlevarPuesto();
            Empujar(s.transform, s.gameObject, x, 20f);
            apilados++;
            alguno = true;
        }
        foreach (var e in empujados)
        {
            if (e.t == null) continue;
            e.fase += Time.deltaTime;
            float k = Mathf.Clamp01(e.fase / 0.15f);
            // sacudidos y torcidos contra el cartel, con saltitos
            e.t.position = new Vector3(x - e.atras, e.base0.y + Mathf.Abs(Mathf.Sin(e.fase * 14f)) * 0.22f, e.base0.z);
            e.t.rotation = Quaternion.Euler(0f, 0f, e.giro * k + Mathf.Sin(e.fase * 40f) * 4f);
        }
        if (!alguno) return;
        Sonidos.Play(null, "pina_impacto", 0.8f);
        if (CameraFollow2D.Principal != null) CameraFollow2D.Principal.Shake(0.15f, 0.12f);
    }
    int apilados;

    // Queda pegado a la distancia a la que lo toco: ni un pixel de aire en el medio.
    void Empujar(Transform t, GameObject quien, float xCartel, float giro)
    {
        empujados.Add(new Empujado { t = t, quien = quien, base0 = t.position, giro = giro, atras = xCartel - t.position.x });
    }

    // Cuanto sobresale el cartel para adelante (desde su medio) entre estas dos alturas del mundo.
    float Adelante(float desde, float hasta)
    {
        float mejor = 0f;
        foreach (var p in partes)
        {
            if (!p.enabled) continue;
            Vector3 e = p.transform.localScale, o = p.transform.position;
            Bounds b = p.sprite.bounds;
            float[] filas = Silueta(p.sprite);
            float alto = b.size.y / filas.Length;
            int a = Mathf.Max(0, Mathf.FloorToInt(((desde - o.y) / e.y - b.min.y) / alto));
            int z = Mathf.Min(filas.Length - 1, Mathf.FloorToInt(((hasta - o.y) / e.y - b.min.y) / alto));
            for (int i = a; i <= z; i++) mejor = Mathf.Max(mejor, filas[i] * e.x);
        }
        return mejor;
    }

    static readonly Dictionary<Sprite, float[]> s_siluetas = new();

    // El borde izquierdo de un dibujo, por filas de un octavo de unidad (sale del contorno que arma Unity al importarlo).
    static float[] Silueta(Sprite s)
    {
        if (s_siluetas.TryGetValue(s, out var filas)) return filas;
        Bounds b = s.bounds;
        filas = new float[Mathf.Max(1, Mathf.CeilToInt(b.size.y * 8f))];
        float alto = b.size.y / filas.Length;
        var puntos = new List<Vector2>();
        int formas = s.GetPhysicsShapeCount();
        for (int f = 0; f < formas; f++)
        {
            int n = s.GetPhysicsShape(f, puntos);
            for (int i = 0; i < n; i++)
            {
                Vector2 p = puntos[i], q = puntos[(i + 1) % n];
                if (p.y > q.y) (p, q) = (q, p);
                int a = Mathf.Clamp(Mathf.FloorToInt((p.y - b.min.y) / alto), 0, filas.Length - 1);
                int z = Mathf.Clamp(Mathf.FloorToInt((q.y - b.min.y) / alto), 0, filas.Length - 1);
                for (int j = a; j <= z; j++)
                {
                    // la parte de este lado que cae adentro de la fila
                    float y0 = Mathf.Max(p.y, b.min.y + j * alto), y1 = Mathf.Min(q.y, b.min.y + (j + 1) * alto), largo = q.y - p.y;
                    float x0 = largo > 0.0001f ? Mathf.Lerp(p.x, q.x, (y0 - p.y) / largo) : p.x;
                    float x1 = largo > 0.0001f ? Mathf.Lerp(p.x, q.x, (y1 - p.y) / largo) : q.x;
                    filas[j] = Mathf.Max(filas[j], -Mathf.Min(x0, x1));
                }
            }
        }
        if (formas == 0) for (int j = 0; j < filas.Length; j++) filas[j] = b.extents.x;
        s_siluetas[s] = filas;
        return filas;
    }

    // ---- las patas ----
    SpriteRenderer pata;
    static readonly Dictionary<Sprite, Sprite> s_patas = new();

    // Las patas del cartel de abajo siguen hasta el suelo por atras del tren: asi, cuando termina de pasar el tren,
    // se ve que estaba clavado al costado de la via. Es una fila de su propio dibujo estirada para abajo.
    void PonerPatas(Sprite bajo)
    {
        if (pata != null) pata.enabled = false;
        if (bajo == null || bajo.packed) return;
        if (!s_patas.TryGetValue(bajo, out var fila) || fila == null)
        {
            Rect r = bajo.textureRect;
            fila = Sprite.Create(bajo.texture, new Rect(r.x, r.y + 2f, r.width, 1f), new Vector2(0.5f, 1f), bajo.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            s_patas[bajo] = fila;
        }
        if (pata == null) pata = Nuevo("Patas del cartel");
        pata.sprite = fila;
        pata.sortingOrder = -1;   // atras del tren
        float largo = Techo + 0.1f - (cam.transform.position.y - cam.orthographicSize - 0.5f);
        pata.transform.localScale = new Vector3(1f, largo * bajo.pixelsPerUnit, 1f);
        pata.transform.position = new Vector3(Borde + 2f, Techo + 0.1f, 0f);
        pata.enabled = true;
    }

    // Arma el cartel con sus dibujos (o con rectangulos de color) fuera de la pantalla.
    void Armar(bool saltando, float hueco, Sprite bajo, Sprite alto)
    {
        foreach (var p in partes) p.enabled = false;
        int n = 0;
        apilados = 0;
        PonerPatas(saltando ? bajo : null);
        if (saltando) Parte(n++, bajo, Techo, AltoBajo, false, new Color(0.85f, 0.25f, 0.2f));
        var arriba = Parte(n++, alto, Techo + hueco, Arriba + 1f - Techo - hueco, true, new Color(0.95f, 0.75f, 0.2f));
        // el dibujo de arriba cuelga de un palo que sigue hasta afuera de la pantalla
        float tope = arriba.bounds.max.y;
        if (tope < Arriba + 0.5f)
        {
            var palo = Pedazo(n);
            palo.sprite = CinematicaTren.PixelBlanco;
            palo.color = new Color(0.25f, 0.22f, 0.24f);
            palo.sortingOrder = 5;
            palo.transform.localScale = new Vector3(0.25f, Arriba + 1f - tope, 1f);
            palo.transform.position = new Vector3(Borde + 2f, (Arriba + 1f + tope) * 0.5f, 0f);
        }
    }

    // Un pedazo del cartel con el borde de abajo en 'pie'.
    SpriteRenderer Parte(int i, Sprite dibujo, float pie, float alto, bool deArriba, Color prueba)
    {
        var p = Pedazo(i);
        p.sortingOrder = 6;
        if (dibujo != null)
        {
            p.sprite = dibujo;
            p.color = Color.white;
            p.transform.localScale = Vector3.one;
        }
        else
        {
            p.sprite = CinematicaTren.PixelBlanco;
            p.color = prueba;
            p.transform.localScale = new Vector3(deArriba ? 1f : 0.7f, alto, 1f);
        }
        p.transform.position = new Vector3(Borde + 2f, pie - p.sprite.bounds.min.y * p.transform.localScale.y, 0f);
        return p;
    }

    // Uno al azar, sin repetir el de la ronda anterior. null = no hay dibujos (rectangulo de prueba).
    static Sprite Uno(Sprite[] lista, ref int ultimo)
    {
        if (lista == null || lista.Length == 0) return null;
        int i = Random.Range(0, lista.Length);
        if (i == ultimo) i = (i + 1) % lista.Length;
        ultimo = i;
        return lista[i];
    }
    int ultimoBajo = -1, ultimoAlto = -1;

    SpriteRenderer Pedazo(int i)
    {
        while (partes.Count <= i) partes.Add(Nuevo("Cartel"));
        partes[i].enabled = true;
        return partes[i];
    }

    void Senal(int i, float pie, float alto)
    {
        while (senales.Count <= i) senales.Add(Nuevo("Aviso del cartel"));
        var s = senales[i];
        s.sprite = CinematicaTren.PixelBlanco;
        s.color = new Color(1f, 0.25f, 0.2f);
        s.sortingOrder = 20;
        s.transform.localScale = new Vector3(0.35f, alto, 1f);
        s.transform.position = new Vector3(Borde - 0.3f, pie + alto * 0.5f, 0f);
    }

    SpriteRenderer Nuevo(string nombre)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        return go.AddComponent<SpriteRenderer>();
    }
}
