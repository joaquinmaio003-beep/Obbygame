using UnityEngine;

// Parte de RedDePesca: AGARRAR AL QUE ESTA EN LA RED. Cerca de el aparece la tecla E: Obby lo agarra del nudo y lo lleva
// como una bolsa pesada, que lo sigue de atras y se balancea. Mientras lo lleva no se escapa.
// Con la E otra vez (o el boton de atacar) lo revolea para donde esta nadando, o para donde mira: al enemigo que choca
// lo deja aturdido.
public partial class RedDePesca
{
    [Header("Agarrar al que esta en la red (E)")]
    [Tooltip("Hasta que distancia de la red lo puede agarrar, en unidades.")]
    public float alcanceAgarre = 1.1f;
    [Tooltip("Con que velocidad lo tira.")]
    public float velocidadTiro = 15f;

    const float Soga = 0.36f;    // del medio de la red al nudo, segun su alto

    EnemigoDeAgua lleva;         // != null: lo tiene agarrado
    Vector2 bolsa;               // donde va el medio de la red
    float desdeQue;              // cuando lo agarro
    bool tirando;
    float saleEn, anguloInicial;
    Vector2 tiroHacia;
    SpriteRenderer tecla;

    /// <summary>Lleva a un enemigo agarrado.</summary>
    public bool Lleva => lleva != null;

    // true = tiene a alguien agarrado (o lo acaba de agarrar): no tira otra red
    bool AgarreUpdate()
    {
        if (lleva != null && !lleva.Llevado) Largar();                 // se murio o volvio a su lugar
        if (lleva != null && !controller.enabled) { lleva.Soltar(); Largar(); }   // se murio Obby
        bool puede = controller.enabled && !controller.ControlBloqueado;

        if (lleva == null)
        {
            var cerca = puede && LaTiene ? ElMasCercano() : null;
            MostrarTecla(cerca);
            if (cerca == null || !RocaGrande.ApretoE()) return false;
            Agarrar(cerca);
            return true;
        }

        if (tirando || !puede) return true;
        if (RocaGrande.ApretoE() || (atacar != null && atacar.WasPressedThisFrame())) Revolear();
        return true;
    }

    EnemigoDeAgua ElMasCercano()
    {
        EnemigoDeAgua mejor = null;
        float menos = alcanceAgarre;
        foreach (var e in EnemigoDeAgua.Atrapados)
        {
            if (e == null || !e.SePuedeAgarrar) continue;
            float d = Vector2.Distance(e.Medio, transform.position) - e.AltoDeLaRed * 0.4f;
            if (d >= menos) continue;
            menos = d;
            mejor = e;
        }
        return mejor;
    }

    void Agarrar(EnemigoDeAgua quien)
    {
        lleva = quien;
        lleva.Agarrar();
        bolsa = lleva.Medio;
        desdeQue = Time.time;
        tirando = false;
        animator.LlevaRed = true;
        MostrarTecla(null);
        Sonidos.Play(agarra, "red_atrapa");
        Sonidos.Play(null, "obby_fuerza", 0.7f);
    }

    void Revolear()
    {
        Vector2 hacia = controller.DireccionNado;
        tiroHacia = hacia.sqrMagnitude > 0.05f ? hacia.normalized : new Vector2(controller.Facing, 0f);
        Vector2 a = bolsa - (Vector2)animator.ManoDeLaRed;
        anguloInicial = Mathf.Atan2(a.y, a.x) * Mathf.Rad2Deg;
        tirando = true;
        saleEn = Time.time + PlayerAnimator.DemoraLanzar;
        animator.PlayLanzarRed();
    }

    /// <summary>Se le escapa de la mano (lo agarraron las algas).</summary>
    public void SoltarAlQueLleva()
    {
        if (lleva == null) return;
        lleva.Soltar();
        Largar();
    }

    void Largar()
    {
        lleva = null;
        tirando = false;
        animator.LlevaRed = false;
    }

    void LateUpdate()
    {
        MoverTecla();
        if (lleva == null || !lleva.Llevado) return;
        Vector2 mano = animator.ManoDeLaRed;
        float soga = lleva.AltoDeLaRed * Soga;

        if (tirando)   // la revolea por abajo hasta el lado para donde la tira
        {
            float k = Mathf.Clamp01(1f - (saleEn - Time.time) / PlayerAnimator.DemoraLanzar);
            float hasta = Mathf.Atan2(tiroHacia.y, tiroHacia.x) * Mathf.Rad2Deg;
            float g = Mathf.LerpAngle(anguloInicial, hasta, k * k) * Mathf.Deg2Rad;
            bolsa = mano + new Vector2(Mathf.Cos(g), Mathf.Sin(g)) * soga;
        }
        else   // la sigue como atada a una soga, y si se queda quieto cuelga
        {
            Vector2 va = bolsa + Vector2.down * (2.6f * Time.deltaTime) - mano;
            Vector2 quiere = mano + (va.sqrMagnitude > 0.0001f ? va.normalized : Vector2.down) * soga;
            float rapido = Mathf.Lerp(9f, 32f, (Time.time - desdeQue) / 0.3f);   // recien agarrada se acomoda de a poco
            bolsa = Vector2.Lerp(bolsa, quiere, 1f - Mathf.Exp(-rapido * Time.deltaTime));
        }

        Vector2 alNudo = mano - bolsa;
        lleva.Llevar(bolsa, Mathf.Atan2(alNudo.y, alNudo.x) * Mathf.Rad2Deg - 90f, animator.Dibujo.sortingOrder - 1);
        if (tirando && Time.time >= saleEn) Sale();
    }

    void Sale()
    {
        // que no arranque del otro lado de una pared
        Vector2 yo = transform.position, a = bolsa - yo;
        float radio = lleva.AltoDeLaRed * 0.4f;
        var pared = Physics2D.CircleCast(yo, Mathf.Min(radio, 0.35f), a.normalized, a.magnitude + radio - 0.35f, controller.groundLayer);
        if (pared.collider != null)
        {
            bolsa = yo + a.normalized * Mathf.Max(0f, pared.distance - radio + 0.35f);
            lleva.Llevar(bolsa, 0f, animator.Dibujo.sortingOrder - 1);
        }
        lleva.Lanzar(tiroHacia * velocidadTiro);
        Sonidos.Play(lanza, "red_tira");
        Largar();
    }

    void OnDisable()
    {
        if (lleva != null) { lleva.Soltar(); Largar(); }
        MostrarTecla(null);
    }

    // ---- la tecla E (los mismos dibujos que la roca grande) ----

    EnemigoDeAgua teclaDe;

    void MostrarTecla(EnemigoDeAgua de)
    {
        teclaDe = de;
        if (de == null) { if (tecla != null) tecla.enabled = false; return; }
        if (tecla == null)
        {
            if (!RocaGrande.CargarTeclas()) return;
            tecla = new GameObject("Tecla E").AddComponent<SpriteRenderer>();
            tecla.sprite = RocaGrande.Teclas[0];
            tecla.sortingOrder = animator.Dibujo.sortingOrder + 10;
        }
        tecla.enabled = true;
    }

    void MoverTecla()
    {
        if (tecla == null || !tecla.enabled || teclaDe == null) return;
        Vector2 m = teclaDe.Medio;
        tecla.transform.position = new Vector3(m.x, m.y + teclaDe.AltoDeLaRed * 0.5f + 0.4f + Mathf.Sin(Time.time * 6f) * 0.06f, 0f);
        var t = RocaGrande.Teclas;
        if (t.Length > 1) tecla.sprite = t[(int)(Time.time * 10f) % t.Length];
    }
}
