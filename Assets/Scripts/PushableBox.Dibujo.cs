using UnityEngine;

// Parte de PushableBox: COMO SE VE. La fisica sigue siendo la de siempre (se empuja, no gira); lo que rueda es el dibujo,
// que va en un hijo. Gira segun lo que avanza, tiembla al arrancar, levanta polvo y cascotes, y al caer se aplasta un
// poquito y hace saltar la tierra.
public partial class PushableBox
{
    [Header("Dibujo")]
    [Tooltip("La roca girando para la derecha, en orden, una vuelta entera. Vacio = no gira: se ve el dibujo quieto.")]
    public Sprite[] rueda;
    [Tooltip("De cada uno de esos cuadros: cuantos pixeles hay del centro al punto mas bajo (para que siempre apoye).")]
    public float[] apoyo;
    [Tooltip("Centro de la roca en su dibujo quieto, desde el centro del objeto.")]
    public Vector2 centro = new Vector2(0.78f, 0.125f);
    [Tooltip("Polvo y cascotes al rodar y al caer.")]
    public bool polvo = true;

    static readonly Color Tierra = new Color(0.42f, 0.31f, 0.21f), Pasto = new Color(0.25f, 0.6f, 0.18f), Piedra = new Color(0.55f, 0.58f, 0.69f);

    SpriteRenderer quieta, dibujo;
    Vector2[] forma;        // el contorno del collider, para saber donde apoya
    float giro, cara;       // grados, para la derecha; y la cara plana en la que se esta asentando
    Vector3 antes;
    float quietoVisto, tiembla, golpe = -1f, proximoPolvoRueda;
    bool empujabaAntes;

    void CrearDibujo()
    {
        quieta = GetComponent<SpriteRenderer>();
        if (rueda == null || rueda.Length == 0 || apoyo == null || apoyo.Length != rueda.Length || quieta == null) return;
        if (!(col is PolygonCollider2D p)) return;
        forma = p.GetPath(0);
        for (int i = 0; i < forma.Length; i++) forma[i] += p.offset;

        dibujo = new GameObject("Dibujo").AddComponent<SpriteRenderer>();
        dibujo.transform.SetParent(transform, false);
        dibujo.sharedMaterial = quieta.sharedMaterial;
        dibujo.sortingLayerID = quieta.sortingLayerID;
        dibujo.sortingOrder = quieta.sortingOrder - 1;   // atras de Obby: que se le vean las manos al empujar
        dibujo.color = quieta.color;
        quieta.enabled = false;   // queda para cuando se rompe en pixeles
        DibujoDerecho();
    }

    // Como la pusiste en la escena, sin girar.
    void DibujoDerecho()
    {
        if (dibujo == null) return;
        giro = -rotInicial;
        antes = transform.position;
        golpe = -1f;
        tiembla = 0f;
        Acomodar();
    }

    void LateUpdate()
    {
        if (dibujo == null) return;
        Vector3 paso = transform.position - antes;
        antes = transform.position;
        if (paso.sqrMagnitude > 4f) { DibujoDerecho(); return; }   // la repusieron en su lugar

        Vector2 piso = Piso(out _);
        float avance = Vector2.Dot(paso, new Vector2(piso.y, -piso.x));   // a lo largo del piso, + = derecha
        bool quietoAhora = Mathf.Abs(avance) < 0.0005f, veniaQuieta = quietoVisto > 0.2f;
        // quieta y ya acomodada: no hay nada que mover
        if (quietoAhora && quietoVisto > 1.5f && golpe < 0f && tiembla <= 0f && !EmpujadaPorObby && (!encajada || Mathf.Abs(Mathf.DeltaAngle(giro, -rotInicial)) < 0.1f)) return;
        quietoVisto = quietoAhora ? quietoVisto + Time.deltaTime : 0f;

        bool empuja = EmpujadaPorObby;
        if (empuja && !empujabaAntes && veniaQuieta) tiembla = 0.22f;   // cuesta arrancarla
        empujabaAntes = empuja;
        tiembla = Mathf.Max(0f, tiembla - Time.deltaTime);

        if (!quietoAhora) giro += avance / Radio * Mathf.Rad2Deg;
        else if (encajada) giro = Mathf.MoveTowardsAngle(giro, -rotInicial, 260f * Time.deltaTime);      // hecha plataforma: queda derecha
        else if (quietoVisto > 0.12f)   // se asienta en una cara plana
        {
            if (quietoVisto - Time.deltaTime <= 0.12f) cara = CaraMasCerca();
            giro = Mathf.MoveTowardsAngle(giro, cara, 45f * Time.deltaTime);
        }
        if (golpe >= 0f && Time.time - golpe > 0.4f) golpe = -1f;

        if (polvo && enElPiso && !encajada && Time.deltaTime > 0f && Mathf.Abs(avance) / Time.deltaTime > 1f) PolvoAlRodar(piso, Mathf.Sign(avance));
        Acomodar();
    }

    // Para arriba del piso (inclinado en las colinas).
    Vector2 Piso(out float pendiente)
    {
        pendiente = Mathf.DeltaAngle(rotInicial, transform.eulerAngles.z);
        float a = pendiente * Mathf.Deg2Rad;
        return new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
    }

    float Escala => Mathf.Abs(transform.lossyScale.y);
    float Radio => 17.5f / rueda[0].pixelsPerUnit * Escala;
    int Cuadro(float grados) { int n = rueda.Length; return ((Mathf.RoundToInt(grados * n / 360f) % n) + n) % n; }

    // La cara plana mas cerca de como quedo: ahi el centro esta mas bajo que en los cuadros de al lado.
    float CaraMasCerca()
    {
        int n = rueda.Length, k = Cuadro(giro);
        float media = 0f;
        for (int i = 0; i < n; i++) media += apoyo[i] / n;
        for (int d = 0; d <= n; d++)
        {
            int c = ((k + (d % 2 == 0 ? d / 2 : -(d + 1) / 2)) % n + n) % n;   // primero este, despues los de al lado
            if (apoyo[c] < media && apoyo[c] <= apoyo[(c + 1) % n] && apoyo[c] <= apoyo[(c + n - 1) % n]) return c * 360f / n;
        }
        return giro;
    }

    // Elige el cuadro y lo apoya en el piso.
    void Acomodar()
    {
        Vector2 arriba = Piso(out float pendiente);
        Vector2 medio = transform.TransformPoint(centro);
        float abajo = 0f;
        foreach (var p in forma) abajo = Mathf.Min(abajo, Vector2.Dot((Vector2)transform.TransformPoint(p) - medio, arriba));

        float alto = 1f;
        if (golpe >= 0f)
        {
            float t = Time.time - golpe;
            alto = t < 0.09f ? 0.88f : t < 0.18f ? 1.05f : t < 0.27f ? 0.97f : 1f;
        }
        int cuadro = Cuadro(giro);
        float hastaElPiso = apoyo[Cuadro(giro + pendiente)] / rueda[cuadro].pixelsPerUnit * Escala * alto;
        Vector2 lugar = medio + arriba * (abajo + hastaElPiso);
        if (tiembla > 0f) lugar.x += Mathf.Sin(Time.time * 70f) * 0.04f;

        dibujo.sprite = rueda[cuadro];
        var t2 = dibujo.transform;
        t2.SetPositionAndRotation(new Vector3(lugar.x, lugar.y, transform.position.z), Quaternion.identity);
        t2.localScale = new Vector3(1f / alto, alto, 1f);
    }

    Vector2 PuntoDeApoyo(Vector2 arriba) => (Vector2)transform.TransformPoint(centro) - arriba * Radio * 0.97f;

    void PolvoAlRodar(Vector2 arriba, float lado)
    {
        if (Time.time < proximoPolvoRueda) return;
        proximoPolvoRueda = Time.time + 0.11f;
        Vector2 derecha = new Vector2(arriba.y, -arriba.x);
        Vector2 atras = PuntoDeApoyo(arriba) - derecha * (lado * Radio * 0.45f);
        NubePolvo.Lanzar(wallDustSprite, atras, (-derecha * lado + arriba * 0.5f) * Random.Range(0.5f, 1f), 0.25f, 0.6f, 0.5f, 0.55f, dibujo.sortingLayerID, dibujo.sortingOrder + 2);
        if (Random.value < 0.6f) Cascote(atras, (-derecha * lado) * Random.Range(1f, 2.5f) + arriba * Random.Range(1.5f, 3f));
    }

    // Cayo al piso: se aplasta, salta la tierra para los dos lados y tiembla la pantalla. 'fuerza' = velocidad con la que venia.
    void GolpeContraElPiso(float fuerza)
    {
        if (dibujo == null) { if (polvo && quieta != null) PolvoAlCaer(fuerza); return; }   // no rueda (el moai)
        golpe = Time.time;
        if (!polvo) return;
        Vector2 arriba = Piso(out _), derecha = new Vector2(arriba.y, -arriba.x), abajo = PuntoDeApoyo(arriba);
        float k = Mathf.InverseLerp(4f, 14f, fuerza);
        int nubes = Mathf.RoundToInt(Mathf.Lerp(5f, 10f, k)), cascotes = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, k));
        for (int i = 0; i < nubes; i++)
        {
            float lado = i % 2 == 0 ? 1f : -1f, lejos = Random.Range(0.4f, 1.1f);
            NubePolvo.Lanzar(wallDustSprite, abajo + derecha * (lado * lejos * Radio), derecha * (lado * Random.Range(1f, 2.4f)) + arriba * Random.Range(0.2f, 0.9f),
                             0.35f, Random.Range(0.9f, 1.3f), 0.6f, 0.8f, dibujo.sortingLayerID, dibujo.sortingOrder + 2);
        }
        for (int i = 0; i < cascotes; i++) Cascote(abajo + derecha * Random.Range(-1f, 1f) * Radio * 0.7f, derecha * Random.Range(-4f, 4f) + arriba * Random.Range(3f, 7f));
        if (cam != null && Taladro.EnPantalla(rb.position)) cam.Shake(Mathf.Lerp(0.12f, 0.25f, k), Mathf.Lerp(0.08f, 0.2f, k));
    }

    // La que no rueda: levanta polvo de los dos lados de la base.
    void PolvoAlCaer(float fuerza)
    {
        Bounds b = col.bounds;
        float k = Mathf.InverseLerp(3f, 9f, fuerza);
        int nubes = Mathf.RoundToInt(Mathf.Lerp(8f, 14f, k));
        for (int i = 0; i < nubes; i++)
        {
            float lado = i % 2 == 0 ? 1f : -1f, lejos = Random.Range(0.3f, 1.05f);
            NubePolvo.Lanzar(wallDustSprite, new Vector2(b.center.x + lado * lejos * b.extents.x, b.min.y + 0.1f),
                             new Vector2(lado * Random.Range(0.6f, 1.6f), Random.Range(0.2f, 0.8f)),
                             0.35f, Random.Range(0.8f, 1.3f), 0.8f, 0.8f, quieta.sortingLayerID, 3);
        }
        if (cam != null && Pantalla.Ve(rb.position, b.extents, 1f)) cam.Shake(Mathf.Lerp(0.15f, 0.3f, k), Mathf.Lerp(0.1f, 0.22f, k));
    }

    void Cascote(Vector2 donde, Vector2 vel)
    {
        float r = Random.value;
        Color c = r < 0.45f ? Tierra : r < 0.75f ? Piedra : Pasto;
        PixelVolador.Lanzar(CinematicaTren.PixelBlanco, quieta.sharedMaterial, c, dibujo.sortingLayerID, dibujo.sortingOrder + 2,
                            donde, Vector3.one * Random.Range(0.09f, 0.19f), vel, Random.Range(0.5f, 0.8f));
    }
}
