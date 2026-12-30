using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// CINEMATICA DEL NIVEL 8: Obby sale caminando solo de la cueva y se le acerca al soldado de la baliza, que esta en la
/// punta de la cornisa (ver CinematicaTren.Soldado). El piso cruje, se rompe en pixeles y caen los dos a lo negro. La
/// pantalla se pone negra y, al volver el color, vienen cayendo del cielo al carbon del tren en marcha (que esta en otra
/// parte del nivel, lejos a la derecha): primero el soldado, que se mete corriendo en el vagon, y despues Obby, que rueda
/// para atras y tambien se mete. Otra vez negro, y aparece rodando ADENTRO del vagon: el soldado se le escapa corriendo
/// para el fondo y se le devuelve el control.
///
/// Los puntos son hijos y se pueden mover: "Donde arranca", "Donde se para", "Donde cae (carbon)",
/// "Entrada del vagon" y "Adentro del vagon" (donde queda parado).
/// Se rompe el piso desde un poquito atras de donde se para hasta el borde, asi que conviene que
/// se pare en la punta de la cornisa.
/// </summary>
public partial class CinematicaTren : MonoBehaviour
{
    [Header("Puntos (hijos, se mueven en la escena)")]
    public Transform dondeArranca;
    public Transform dondeSePara;
    [Tooltip("El carbon del tren: cae derecho sobre este punto.")]
    public Transform dondeCae;
    [Tooltip("Lo negro de abajo de la cornisa. Cuando Obby queda tapado, se funde la pantalla.")]
    public PozoNegro negro;
    [Tooltip("Rueda hasta aca (tapado por el dibujo del vagon).")]
    public Transform entrada;
    [Tooltip("Donde queda parado adentro del vagon.")]
    public Transform adentro;
    [Tooltip("El dibujo del vagon por dentro (la camara no muestra mas que eso).")]
    public SpriteRenderer vagonAdentro;
    [Tooltip("El ultimo vagon de la fila (la camara llega hasta ahi). Vacio = hay uno solo.")]
    public SpriteRenderer vagonUltimo;
    [Tooltip("Tamano de la camara adentro del vagon (afuera es 6). Mas chico = mas cerca.")]
    public float zoomAdentro = 3f;

    [Header("Luz")]
    [Tooltip("La luz general del nivel (Global Light 2D). En la cueva es tenue; en el tren pasa a ser de dia.")]
    public Light2D luzGeneral;
    public float luzEnElTren = 1f;

    [Header("Tiempos")]
    [Tooltip("Segundos quieto antes de empezar a caminar.")]
    public float esperaAntes = 0.6f;
    [Tooltip("Velocidad con la que camina (corriendo va a 9).")]
    public float velocidad = 4f;
    [Tooltip("Segundos que se queda afuera, parado, mirando.")]
    public float mirando = 1f;
    [Tooltip("Segundos que cruje el piso antes de romperse.")]
    public float cruje = 0.5f;
    [Tooltip("Segundos que tarda en ponerse negra la pantalla, y despues en volver.")]
    public float fundido = 0.35f;
    [Tooltip("Segundos con la pantalla negra.")]
    public float enNegro = 0.6f;
    [Tooltip("Desde cuantas unidades arriba del carbon viene cayendo.")]
    public float alturaCaida = 14f;

    [Header("Piso que se rompe")]
    [Tooltip("Cuanto se rompe para atras de donde esta parado, en unidades.")]
    public float rompeAtras = 1.2f;
    [Tooltip("Cuantos bloques para abajo se rompen como mucho.")]
    public int profundidad = 12;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip crujeSound;
    public AudioClip rompeSound;
    public AudioClip carbonSound;

    static bool s_entroAlTren;   // en esta partida del nivel ya llego a los vagones: si muere, vuelve ahi

    static readonly List<CinematicaTren> todas = new();
    readonly List<Collider2D> apagados = new();   // el piso, mientras Obby lo atraviesa

    PlayerController2D obby;
    Rigidbody2D rbObby;
    Collider2D colObby;
    CameraFollow2D cam;
    PlayerRespawn vidas;
    bool enElTren;   // ya entro al vagon: si reaparece es ahi, no en la cueva
    PlayerAnimator anim;
    float pieAbajo;  // de su centro a los pies

    void OnEnable() { todas.Add(this); }
    void OnDisable() { todas.Remove(this); Soltar(); if (congelados) Congelar(false); }

    void Start()
    {
        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby == null || dondeSePara == null)
        {
            Debug.LogWarning("CinematicaTren: falta Obby o el punto 'Donde se para'.", this);
            enabled = false;
            return;
        }
        rbObby = obby.GetComponent<Rigidbody2D>();
        colObby = obby.GetComponent<Collider2D>();
        cam = CameraFollow2D.Principal;
        anim = obby.GetComponent<PlayerAnimator>();

        // si se cae antes de llegar al tren, vuelve a empezar desde aca
        vidas = obby.GetComponent<PlayerRespawn>();
        if (vidas != null && dondeArranca != null) vidas.SetCheckpoint(dondeArranca.position, int.MinValue + 1);

        // perdio las 3 vidas adentro del tren: no se repite la cueva ni la caida, arranca en el primer vagon
        bool directo = s_entroAlTren && vidas != null && vidas.VieneDeMorir && adentro != null && vagonAdentro != null;
        if (directo) EmpezarAdentro();
        else { s_entroAlTren = false; Empezar(); }
    }

    void EmpezarAdentro()
    {
        enElTren = true;
        DejarLaCueva();
        Vector3 p = adentro.position;
        p.z = obby.transform.position.z;
        obby.transform.position = p;
        rbObby.position = p;
        rbObby.linearVelocity = Vector2.zero;
        obby.ApoyarEnElPiso();
        obby.MirarHacia(-1);
        if (vidas != null) vidas.SetCheckpoint(obby.transform.position, 0);
        CamaraAdentro();
    }

    void CamaraAdentro()
    {
        if (cam == null) return;
        Bounds sala = vagonAdentro.bounds;
        if (vagonUltimo != null) sala.Encapsulate(vagonUltimo.bounds);
        cam.EntrarASala(sala, zoomAdentro);
        if (Camera.main != null) Camera.main.backgroundColor = Color.black;   // si algo tiembla, atras no se ve el cielo
    }

    /// <summary>La rearma (lo llama PlayerRespawn al volver al checkpoint).</summary>
    public static void ResetAll()
    {
        for (int i = todas.Count - 1; i >= 0; i--)
            if (todas[i] != null && todas[i].obby != null) todas[i].Empezar();
    }

    void Empezar()
    {
        StopAllCoroutines();
        PrenderPiso();
        PonerPlantas();
        rbObby.simulated = true;
        if (cam != null) cam.SoltarFoco();
        if (anim != null) anim.Giro = 0f;
        if (congelados) Congelar(false);
        SacarSoldado();
        if (enElTren) { Soltar(); return; }
        obby.BloquearControl(this, true);
        obby.MoverSolo = 0f;
        if (dondeArranca != null)
        {
            Vector3 p = dondeArranca.position;
            p.z = obby.transform.position.z;
            obby.transform.position = p;
            rbObby.position = p;
            rbObby.linearVelocity = Vector2.zero;
            if (cam != null) cam.SnapToTarget();
        }
        obby.ApoyarEnElPiso();
        PonerSoldado();
        StartCoroutine(Cinematica());
    }

    IEnumerator Cinematica()
    {
        int lado = dondeSePara.position.x >= obby.transform.position.x ? 1 : -1;
        float hasta = ParaObby(lado);
        obby.MirarHacia(lado);
        if (actor != null) StartCoroutine(SoldadoLoVe(lado));
        yield return new WaitForSeconds(esperaAntes);

        // 1) sale caminando
        obby.MoverSolo = lado * Mathf.Clamp01(velocidad / Mathf.Max(0.1f, obby.moveSpeed));
        float ultimaX = obby.transform.position.x, trabado = 0f;
        while ((hasta - obby.transform.position.x) * lado > 0.05f)
        {
            yield return null;
            float x = obby.transform.position.x;
            trabado = Mathf.Abs(x - ultimaX) > 0.001f ? 0f : trabado + Time.deltaTime;
            ultimaX = x;
            if (trabado > 1.5f)
            {
                Debug.LogWarning("CinematicaTren: Obby se trabo caminando, hay algo en el medio. Se corta la cinematica.", this);
                Soltar();
                yield break;
            }
        }
        obby.MoverSolo = 0f;

        // 2) afuera, parado, mirando (y el soldado, que lo vio, agarra la baliza)
        yield return new WaitForSeconds(mirando);
        for (float t = 0f; actor != null && !actorListo && t < 4f; t += Time.deltaTime) yield return null;

        // 3) el piso cruje: tiembla cada vez mas y salta polvo de los pies
        Sonidos.Play(crujeSound, "plataforma_cruje");
        var dibujo = obby.GetComponentInChildren<SpriteRenderer>();
        float proximo = 0f;
        for (float t = 0f; t < cruje; t += Time.deltaTime)
        {
            if (t >= proximo)
            {
                proximo = t + 0.12f;
                if (cam != null) cam.Shake(0.15f, 0.03f + 0.09f * t / cruje);
                EnemigoFX.Polvo(colObby.bounds, dibujo, 2);
            }
            yield return null;
        }

        // 4) se rompe y caen
        SoldadoCae();
        yield return RomperPiso(lado);

        // 5) cae hasta perderse en lo negro, y la pantalla se funde
        float tapado = negro != null ? negro.Limites.max.y - negro.difuminado : dondeSePara.position.y - 8f;
        while (colObby.bounds.max.y > tapado) yield return null;
        if (dondeCae == null)
        {
            Debug.LogWarning("CinematicaTren: falta el punto 'Donde cae'.", this);
            Soltar();
            yield break;
        }
        var pantalla = ScreenFader.Instance;
        yield return pantalla.FadeOut(fundido);

        // 6) en negro: Obby pasa arriba del tren y la camara ya queda mirando el carbon
        rbObby.linearVelocity = Vector2.zero;
        rbObby.simulated = false;
        PrenderPiso();
        DejarLaCueva();
        Vector3 carbon = dondeCae.position;
        carbon.z = obby.transform.position.z;
        obby.transform.position = carbon + Vector3.up * alturaCaida;
        rbObby.position = obby.transform.position;
        obby.MirarHacia(1);
        if (cam != null) { cam.Enfocar(dondeCae); cam.SnapToTarget(); }
        yield return new WaitForSeconds(enNegro);

        // 7) vuelve el color y vienen cayendo del cielo: primero el soldado, despues Obby
        pantalla.StartCoroutine(pantalla.FadeIn(fundido));
        yield return SoldadoAlTren();
        rbObby.simulated = true;
        yield return new WaitForSeconds(0.2f);
        while (!obby.IsGrounded) yield return null;

        // 8) cae en el carbon: saltan pedacitos
        pieAbajo = obby.transform.position.y - colObby.bounds.min.y;
        Sonidos.Play(carbonSound, "roca_impacto", 0.7f);
        if (cam != null) { cam.Shake(0.25f, 0.15f); cam.SoltarFoco(); }
        SaltarCarbon(22);
        if (entrada == null || adentro == null || vagonAdentro == null)
        {
            yield return new WaitForSeconds(0.5f);
            Soltar();
            yield break;
        }

        // 9) sigue rodando por el carbon hasta meterse en el vagon
        yield return RodarAlVagon();
        yield return pantalla.FadeOut(fundido);
        yield return new WaitForSeconds(enNegro * 0.5f);

        // 10) adentro: entra rodando y queda parado
        enElTren = true;
        s_entroAlTren = true;
        Vector3 fin = adentro.position;
        fin.z = obby.transform.position.z;
        var suelo = Physics2D.Raycast(fin, Vector2.down, 6f, obby.groundLayer);
        if (suelo.collider != null) fin.y = suelo.point.y + pieAbajo + 0.01f;
        if (vidas != null) vidas.SetCheckpoint(fin, 0);
        const float Rueda = 3.2f;   // lo que viene rodando
        obby.transform.position = fin + Vector3.right * Rueda;
        if (actor != null) { Congelar(true); SoldadoAdentro(fin); }
        CamaraAdentro();
        pantalla.StartCoroutine(pantalla.FadeIn(fundido));
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            float falta = (1f - t) * (1f - t) * Rueda;   // llega frenando
            obby.transform.position = fin + Vector3.right * falta;
            Girar(-falta);
            yield return null;
        }
        obby.transform.position = fin;
        Girar(0f);
        rbObby.position = fin;
        rbObby.linearVelocity = Vector2.zero;
        rbObby.simulated = true;
        yield return new WaitForSeconds(actor != null ? 0.1f : 0.35f);
        yield return SoldadoSeEscapa();
        if (congelados) Congelar(false);
        Soltar();
    }

    // Ya no se ve mas la cueva: luz de dia y se apagan sus gotas y brillos.
    void DejarLaCueva()
    {
        if (luzGeneral != null) { luzGeneral.intensity = luzEnElTren; luzGeneral.color = Color.white; }
        var ambiente = FindFirstObjectByType<AmbienteCueva>();
        if (ambiente != null) ambiente.gameObject.SetActive(false);
    }

    const float RadioObby = 0.36f;

    // Lo gira como una pelota que avanzo 'recorrido' unidades para la izquierda.
    void Girar(float recorrido)
    {
        if (anim != null) anim.Giro = recorrido / RadioObby * Mathf.Rad2Deg;
    }

    // Baja rodando por la loma de carbon, con saltitos, hasta quedar tapado por el vagon.
    IEnumerator RodarAlVagon()
    {
        obby.MirarHacia(-1);
        rbObby.linearVelocity = Vector2.zero;
        rbObby.simulated = false;   // lo mueve la cinematica: no lo frena el borde del vagon
        Vector3 p = obby.transform.position;
        float techo = p.y + 2f, pies = p.y - pieAbajo, suelo = pies;
        float v = 2f, vy = 4f, recorrido = 0f, proximo = 0f;   // arranca con un rebote
        while (p.x > entrada.position.x)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            v = Mathf.Min(v + 9f * dt, 8f);
            vy -= 30f * dt;
            p.x -= v * dt;
            recorrido += v * dt;
            pies += vy * dt;
            var h = Physics2D.Raycast(new Vector2(p.x, techo), Vector2.down, 8f, obby.groundLayer);
            if (h.collider != null && h.point.y < suelo + 0.15f) suelo = h.point.y;   // solo baja: el techo del vagon no cuenta
            if (pies <= suelo)
            {
                pies = suelo;
                if (vy < -3f) { vy = -vy * 0.35f; Sonidos.Play(null, "piedrita_rebota", 0.6f); }
                else vy = 0f;
                if (Time.time >= proximo && p.x > entrada.position.x + 3f) { proximo = Time.time + 0.09f; SaltarCarbon(3); }
            }
            p.y = pies + pieAbajo;
            obby.transform.position = p;
            Girar(recorrido);
            yield return null;
        }
    }

    // Pedacitos de carbon: pixeles de un color, los dos negros del dibujo.
    void SaltarCarbon(int cuantos) { SaltarCarbon(cuantos, obby.transform.position + Vector3.down * pieAbajo); }

    void SaltarCarbon(int cuantos, Vector3 o)
    {
        for (int i = 0; i < cuantos; i++)
        {
            var donde = new Vector3(o.x + Random.Range(-0.6f, 0.6f), o.y, 0f);
            var vel = new Vector2((donde.x - o.x) * 5f + Random.Range(-1f, 1f), Random.Range(2.5f, 6f));
            Color c = i % 3 == 0 ? new Color32(0x4A, 0x47, 0x47, 255) : new Color32(0, 0, 0, 255);
            float lado = (i % 2 + 1) / 16f;   // de uno o dos pixeles
            PixelVolador.Lanzar(PixelBlanco, null, c, 0, 4, donde, Vector3.one * lado, vel, Random.Range(0.5f, 0.9f));
        }
    }

    static Sprite s_pixel;
    /// <summary>Un cuadradito blanco de 1x1 unidad, hecho por codigo.</summary>
    public static Sprite PixelBlanco
    {
        get
        {
            if (s_pixel == null)
                s_pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            return s_pixel;
        }
    }

    // Deshace en pixeles la punta de la cornisa: de un poquito atras de Obby hasta el borde.
    IEnumerator RomperPiso(int lado)
    {
        Bounds b = colObby.bounds;
        Tilemap piso = PisoBajo(b, out Vector3Int pies);
        ApagarPiso();
        Sonidos.Play(rompeSound, "roca_rompe");
        if (cam != null) cam.Shake(0.4f, 0.25f);
        if (piso == null) yield break;

        // columna por columna, del borde para adentro (una por cuadro, para que no se frene el juego)
        int atras = piso.WorldToCell(new Vector3(b.center.x - lado * rompeAtras, b.min.y, 0f)).x;
        int borde = pies.x;
        while (piso.HasTile(new Vector3Int(borde + lado, pies.y, 0))) borde += lado;
        var plantas = PlantasCerca(piso.GetCellCenterWorld(pies).y + piso.cellSize.y * 0.5f);
        for (int x = borde; (x - atras) * lado >= 0; x -= lado)
        {
            for (int k = 0; k < profundidad; k++)
            {
                var celda = new Vector3Int(x, pies.y - k, 0);
                if (!piso.HasTile(celda)) break;
                Vector2 c = piso.GetCellCenterWorld(celda);
                Taladro.RomperArea(c - Vector2.one * 0.1f, c + Vector2.one * 0.1f);
            }
            RomperPlantas(plantas, piso, pies.y);
            yield return null;
        }
    }

    // El tilemap del piso que Obby esta pisando, y la celda que tiene bajo los pies.
    static Tilemap PisoBajo(Bounds b, out Vector3Int celda)
    {
        int capa = LayerMask.NameToLayer("Grounded");
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tm.gameObject.layer != capa) continue;
            celda = tm.WorldToCell(new Vector3(b.center.x, b.min.y - 0.1f, 0f));
            if (tm.HasTile(celda)) return tm;
        }
        celda = default;
        return null;
    }

    // Los colliders del piso son una sola forma puesta a mano: no se achican al romper bloques.
    // Mientras cae se apagan enteros (el tren es otro objeto: ese si lo frena).
    void ApagarPiso()
    {
        int capa = LayerMask.NameToLayer("Grounded");
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tm.gameObject.layer != capa) continue;
            foreach (var c in tm.GetComponents<Collider2D>())
                if (c.enabled) { c.enabled = false; apagados.Add(c); }
        }
    }

    void PrenderPiso()
    {
        foreach (var c in apagados) if (c != null) c.enabled = true;
        apagados.Clear();
        Physics2D.SyncTransforms();
    }

    void Soltar()
    {
        if (obby == null) return;
        if (rbObby != null) rbObby.simulated = true;
        if (anim != null) anim.Giro = 0f;
        obby.MoverSolo = 0f;
        obby.BloquearControl(this, false);
    }

    void OnDrawGizmos()
    {
        if (dondeSePara == null) return;
        Gizmos.color = new Color(0.3f, 0.8f, 1f);
        Gizmos.DrawWireSphere(dondeSePara.position, 0.3f);
        if (dondeCae != null) Gizmos.DrawWireSphere(dondeCae.position, 0.3f);
        if (dondeArranca == null) return;
        Gizmos.DrawWireSphere(dondeArranca.position, 0.3f);
        Gizmos.DrawLine(dondeArranca.position, dondeSePara.position);
    }
}
