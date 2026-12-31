using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ALGAS QUE CIERRAN EL PASO (niveles de agua). Van por delante de todo.
/// - Obby no las puede pasar, ni con el dash: queda adentro, enganchado y de frente a la camara. Forcejea para zafarse,
///   pierde una vida y sale para el lado por donde entro.
/// - Mientras lo tienen (LoTienen) los enemigos no lo ven y nadie mas le pega.
/// - Los enemigos no las atraviesan, y frenan la red y las balas.
/// - Solo se rompen si Obby les tira un enemigo atrapado en la red (ver EnemigoDeAgua.EnLaRed).
/// Al volver a un ancla con las vidas llenas, crecen de nuevo.
///
/// Uso: arrastra Algas_Pared (tapa de arriba a abajo) o Algas_Cortas (la mitad) al nivel. Se pueden duplicar y agrandar.
/// Antes de cada una tiene que haber un enemigo, si no no hay con que romperla.
/// El collider va en la capa Grounded: su tamano es hasta donde agarra.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
[DefaultExecutionOrder(50)]   // despues del control de Obby: si no, se le escapa
public class Algas : MonoBehaviour
{
    [Tooltip("Segundos que lo tienen agarrado.")]
    public float loAgarran = 1.7f;
    [Tooltip("A los cuantos segundos de agarrarlo lo aprietan y le sacan la vida. Antes de eso forcejea.")]
    public float lastimaA = 1.25f;
    [Tooltip("A cuantas unidades de las algas lo dejan al escupirlo, para que no se vuelva a enganchar sin querer.")]
    public float loAlejan = 2.5f;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip atrapa;
    public AudioClip seRompen;

    const float Hundido = 0.12f;     // cuanto se tiene que meter el centro de Obby para que lo agarren
    const int OrdenAtrapado = 8;     // Obby queda entre las de atras (6 y 7) y las de adelante (9)

    static readonly List<Algas> todas = new();
    static Sprite[] s_obby, s_algas;   // el mismo cuadro en dos dibujos: Obby, y las ramitas donde esta enganchado
    static Algas quien;                // las que lo tienen ahora

    BoxCollider2D caja;
    SpriteRenderer[] dibujos;
    Vector3[] lugares;
    PlayerController2D obby;
    PlayerAnimator anim;
    PlayerRespawn vidas;
    Rigidbody2D rbObby;
    Collider2D cuerpoObby;
    Collider2D[] partesObby;
    Vector2 afuera;                  // el ultimo lugar donde estuvo sin tocarlas
    bool estuvoAfuera, rotas;
    bool agarrado, saliendo;
    Vector2 donde, salida;
    float empujon;                   // 1 = recien lo escupen, 0 = ya se freno
    int ordenObby;
    float sacude;
    SpriteRenderer ramas;            // donde esta enganchado: van aparte para que no titilen con el
    readonly List<SpriteRenderer> corridas = new();   // las que le tapaban la cara: mientras lo tienen van atras
    float soltoEn, giro;

    /// <summary>Unas algas tienen agarrado a Obby (o lo estan escupiendo): los enemigos lo dejan en paz.</summary>
    public static bool LoTienen => quien != null;

    void Awake()
    {
        caja = GetComponent<BoxCollider2D>();
        dibujos = GetComponentsInChildren<SpriteRenderer>();
        lugares = new Vector3[dibujos.Length];
        for (int i = 0; i < dibujos.Length; i++) lugares[i] = dibujos[i].transform.localPosition;
        todas.Add(this);

        obby = PlayerController2D.Actual;
        if (obby == null) return;
        anim = obby.GetComponent<PlayerAnimator>();
        vidas = obby.GetComponent<PlayerRespawn>();
        rbObby = obby.GetComponent<Rigidbody2D>();
        partesObby = obby.GetComponentsInChildren<Collider2D>(true);
        foreach (var c in partesObby) if (!c.isTrigger) { cuerpoObby = c; break; }
        if (cuerpoObby == null && partesObby.Length > 0) cuerpoObby = partesObby[0];
    }

    void Start() { DejarEntrarAObby(); CargarDibujos(); }
    void OnDisable() { Soltar(); SacarRamas(); }
    void OnDestroy()
    {
        todas.Remove(this);
        if (ramas != null) Destroy(ramas.gameObject);
    }

    // Para los enemigos son una pared; Obby se tiene que poder meter para que lo agarren.
    void DejarEntrarAObby()
    {
        if (partesObby == null) return;
        foreach (var c in partesObby) if (c != null) Physics2D.IgnoreCollision(caja, c);
    }

    void FixedUpdate()
    {
        if (rotas || obby == null || cuerpoObby == null) return;
        if (agarrado) { rbObby.position = donde; rbObby.linearVelocity = Vector2.zero; return; }
        if (saliendo) { rbObby.linearVelocity = salida * (2f * loAlejan / Escupida * empujon); return; }

        if (!LasToca()) { afuera = rbObby.position; estuvoAfuera = true; return; }
        if (!EstaAdentro() || !obby.enabled || obby.ControlBloqueado) return;
        StartCoroutine(Agarrar());
    }

    bool LasToca()
    {
        Bounds a = caja.bounds, o = cuerpoObby.bounds;
        return o.max.x > a.min.x && o.min.x < a.max.x && o.max.y > a.min.y && o.min.y < a.max.y;
    }

    // Se fija en el centro de Obby y no en cuanto se tapan: es angosto (0.34) y podia no llegar nunca.
    bool EstaAdentro()
    {
        Bounds a = caja.bounds;
        Vector2 c = cuerpoObby.bounds.center;
        return c.x > a.min.x + Hundido && c.x < a.max.x - Hundido && c.y > a.min.y + Hundido && c.y < a.max.y - Hundido;
    }

    IEnumerator Agarrar()
    {
        agarrado = true;
        quien = this;
        donde = rbObby.position;
        if (!estuvoAfuera) afuera = donde + new Vector2(donde.x < caja.bounds.center.x ? -4f : 4f, 0f);
        Vector2 borde = donde, adentro = MasAdentro(donde);
        giro = 0f;
        obby.BloquearControl(this, true);
        var red = obby.GetComponent<RedDePesca>();
        if (red != null) red.SoltarAlQueLleva();
        ordenObby = anim.Dibujo.sortingOrder;
        anim.Dibujo.sortingOrder = OrdenAtrapado;
        donde = adentro;
        PonerRamas();
        donde = borde;
        Sonidos.Play(atrapa, "red_atrapa");
        Sonidos.Play(null, "obby_fuerza", 0.7f);

        bool pego = false;
        for (float t = 0f; t < loAgarran && obby.enabled; t += Time.deltaTime)
        {
            donde = Vector2.Lerp(borde, adentro, t / 0.25f);
            Mostrar(Cuadro(t));
            sacude = 1f;
            if (!pego && t >= lastimaA)
            {
                pego = true;
                vidas.HurtPincho(transform.position, Muerte.Algas);
                if (vidas.EstaMuerto) break;
            }
            yield return null;
        }
        agarrado = false;
        soltoEn = Time.time;   // desde aca las ramas se achican solas
        if (vidas.EstaMuerto) SacarRamas();   // las de esa muerte ya estan en el dibujo

        // sale para el lado de donde vino
        if (obby.enabled && !vidas.EstaMuerto)
        {
            salida = afuera - rbObby.position;
            salida = salida.sqrMagnitude > 0.01f ? salida.normalized : Vector2.left;
            saliendo = true;
            float yaSalio = 0f;   // segundos desde que quedo afuera: recien ahi se empieza a frenar
            for (float t = 0f; t < 1.2f && yaSalio < Escupida && obby.enabled; t += Time.fixedDeltaTime)
            {
                if (yaSalio > 0f || !LasToca()) yaSalio += Time.fixedDeltaTime;
                empujon = 1f - Mathf.Clamp01(yaSalio / Escupida);
                Mostrar(Mathf.Min(LoSueltan + (int)(t / PasoVuela), Ultimo));
                yield return new WaitForFixedUpdate();
            }
            if (LasToca() && obby.enabled) obby.transform.position = afuera;   // por si algo lo trababa
        }
        Soltar();
    }

    // Lo agarran apenas entra: se mete un poco mas, para el mismo lado, asi queda entre las algas.
    Vector2 MasAdentro(Vector2 p)
    {
        const float Cuanto = 0.75f;
        Bounds a = caja.bounds;
        if (afuera.x < a.min.x || afuera.x > a.max.x) p.x = Mathf.MoveTowards(p.x, a.center.x, Cuanto);
        else p.y = Mathf.MoveTowards(p.y, a.center.y, Cuanto);
        return p;
    }

    void Soltar()
    {
        bool loTenia = quien == this && anim != null && anim.Dibujo != null;
        if (quien == this) quien = null;
        if (obby == null) return;
        if (loTenia)
        {
            if (anim.Dibujo.sortingOrder == OrdenAtrapado) anim.Dibujo.sortingOrder = ordenObby;   // muerto tiene el suyo
            anim.Pose = null;
            anim.Giro = 0f;
        }
        if (loTenia || obby.ControlBloqueado) obby.BloquearControl(this, false);
        if (agarrado) soltoEn = Time.time;
        agarrado = saliendo = false;
        foreach (var d in corridas) if (d != null) d.sortingOrder += 2;
        corridas.Clear();
    }

    // ---- los dibujos ----
    // 0 a 3 se engancha, 4 a 15 forcejea (se repite), 16 a 19 lo aprietan, 20 a 23 se zafa.

    const int Forcejea = 4, Aprietan = 16, LoSueltan = 20, Ultimo = 23;
    const float PasoAgarran = 0.06f, PasoForcejea = 0.075f, PasoSuelta = 0.08f, PasoVuela = 0.13f, Escupida = 0.5f;

    // Cuanto se inclina en cada cuadro: tira para un lado, despues para el otro.
    static readonly float[] Inclina = { 0f, 2f, -2f, 0f, 3f, 7f, 9f, 8f, -3f, -7f, -9f, -8f, 4f, -4f, 3f, -3f, 0f, 3f, -3f, 0f, 10f, 6f, 3f, 0f };

    static void CargarDibujos()
    {
        if (s_obby != null && s_obby[0] != null) return;
        s_obby = new Sprite[Ultimo + 1];
        s_algas = new Sprite[Ultimo + 1];
        for (int i = 0; i <= Ultimo; i++)
        {
            s_obby[i] = Resources.Load<Sprite>("Dibujos/obby_en_algas_" + i.ToString("00"));
            s_algas[i] = Resources.Load<Sprite>("Dibujos/algas_agarran_" + i.ToString("00"));
        }
    }

    int Cuadro(float t)
    {
        float aprieta = lastimaA - 0.07f;   // un cuadro antes se aflojan para tomar envion
        if (t >= aprieta)
        {
            t -= aprieta;
            return t < 0.07f ? Aprietan : t < 0.16f ? Aprietan + 1 : t < 0.25f ? Aprietan + 2 : t < 0.33f ? Aprietan + 1 : Aprietan + 3;
        }
        float agarran = PasoAgarran * Forcejea;
        if (t < agarran) return (int)(t / PasoAgarran);
        return Forcejea + (int)((t - agarran) / PasoForcejea) % (Aprietan - Forcejea);
    }

    void Mostrar(int cuadro)
    {
        anim.Pose = s_obby[cuadro];
        if (agarrado) ramas.sprite = s_algas[cuadro];
        giro = Mathf.Lerp(giro, Inclina[cuadro], 1f - Mathf.Exp(-22f * Time.deltaTime));
        anim.Giro = giro * Mathf.Sign(anim.transform.lossyScale.x);
    }

    void PonerRamas()
    {
        if (ramas == null)
        {
            ramas = new GameObject("Ramas donde se engancho").AddComponent<SpriteRenderer>();
            if (dibujos.Length > 0) ramas.sharedMaterial = dibujos[0].sharedMaterial;
            ramas.sortingOrder = OrdenAtrapado;
        }
        ramas.enabled = true;
        // las de adelante que le caen justo encima pasan atras: si no, no se le ve la cara
        foreach (var d in dibujos)
        {
            if (d.sortingOrder <= OrdenAtrapado) continue;
            Bounds b = d.bounds;
            if (Mathf.Abs(b.center.x - donde.x) > b.extents.x * 0.5f || Mathf.Abs(b.center.y - donde.y) > b.extents.y + 0.6f) continue;
            d.sortingOrder -= 2;
            corridas.Add(d);
        }
    }

    void SacarRamas() { if (ramas != null) ramas.enabled = false; }

    void LateUpdate()
    {
        if (ramas == null || !ramas.enabled) return;
        if (agarrado)   // pegadas a Obby, un pelito mas cerca de la camara
        {
            var v = anim.Dibujo.transform;
            ramas.transform.SetPositionAndRotation(v.position + Vector3.back * 0.01f, v.rotation);
            ramas.transform.localScale = v.lossyScale;
            ramas.flipX = anim.Dibujo.flipX;
            anim.SetVisible(true);   // apretado no titila (no se veria): titila cuando sale
            return;
        }
        // se zafo: quedan donde estaban y se achican
        int i = LoSueltan + (int)((Time.time - soltoEn) / PasoSuelta);
        if (i > Ultimo) SacarRamas();
        else ramas.sprite = s_algas[i];
    }

    // Con Obby adentro se sacuden.
    void Update()
    {
        if (sacude <= 0f) return;
        sacude = Mathf.Max(0f, sacude - Time.deltaTime * 3f);
        for (int i = 0; i < dibujos.Length; i++)
            dibujos[i].transform.localPosition = lugares[i] + new Vector3(Mathf.Sin(Time.time * 34f + i * 1.7f) * 0.07f * sacude, 0f, 0f);
    }

    /// <summary>Les tiraron un enemigo: se deshacen en pixeles y dejan pasar.</summary>
    public void Romper()
    {
        if (rotas) return;
        rotas = true;
        StopAllCoroutines();
        Soltar();
        SacarRamas();
        Sonidos.PlayEn(seRompen, "red_rompe", transform.position, Sonidos.EnPantalla);
        foreach (var d in dibujos) { EnemigoFX.Pixelar(d, null, 1f); d.enabled = false; }
        caja.enabled = false;
    }

    /// <summary>Todas crecen de nuevo (Obby volvio a un ancla con las vidas llenas).</summary>
    public static void ResetAll()
    {
        foreach (var a in todas)
        {
            if (a == null) continue;
            a.StopAllCoroutines();
            a.Soltar();
            a.SacarRamas();
            a.rotas = a.estuvoAfuera = false;
            foreach (var d in a.dibujos) d.enabled = true;
            a.caja.enabled = true;
            a.DejarEntrarAObby();
        }
    }
}
