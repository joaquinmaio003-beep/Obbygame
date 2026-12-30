using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ALGAS QUE CIERRAN EL PASO (niveles de agua). Van por delante de todo.
/// - Obby no las puede pasar, ni con el dash: se enreda, pierde una vida y sale para el lado por donde entro.
/// - Los enemigos no las atraviesan, y frenan la red y las balas.
/// - Solo se rompen si Obby les tira un enemigo atrapado en la red (ver EnemigoDeAgua.EnLaRed).
/// Al volver a un ancla con las vidas llenas, crecen de nuevo.
///
/// Uso: arrastra Algas_Pared (tapa de arriba a abajo) o Algas_Mata (la mitad) al nivel. Se pueden duplicar y agrandar.
/// Antes de cada una tiene que haber un enemigo, si no no hay con que romperla.
/// El collider va en la capa Grounded: su tamano es hasta donde agarra.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
[DefaultExecutionOrder(50)]   // despues del control de Obby: si no, se le escapa
public class Algas : MonoBehaviour
{
    [Tooltip("Segundos que lo tienen agarrado.")]
    public float loAgarran = 1.1f;
    [Tooltip("A los cuantos segundos de agarrarlo le sacan la vida.")]
    public float lastimaA = 0.6f;
    [Tooltip("Con que velocidad lo devuelven.")]
    public float loDevuelven = 7f;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip atrapa;
    public AudioClip seRompen;

    const float Hundido = 0.12f;     // cuanto se tiene que meter el centro de Obby para que lo agarren
    const int OrdenAtrapado = 8;     // Obby queda entre las de atras (6 y 7) y las de adelante (9)

    static readonly List<Algas> todas = new();
    static Sprite[] s_enredado;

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
    int ordenObby;
    float sacude;

    void Awake()
    {
        caja = GetComponent<BoxCollider2D>();
        dibujos = GetComponentsInChildren<SpriteRenderer>();
        lugares = new Vector3[dibujos.Length];
        for (int i = 0; i < dibujos.Length; i++) lugares[i] = dibujos[i].transform.localPosition;
        todas.Add(this);

        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby == null) return;
        anim = obby.GetComponent<PlayerAnimator>();
        vidas = obby.GetComponent<PlayerRespawn>();
        rbObby = obby.GetComponent<Rigidbody2D>();
        partesObby = obby.GetComponentsInChildren<Collider2D>(true);
        foreach (var c in partesObby) if (!c.isTrigger) { cuerpoObby = c; break; }
        if (cuerpoObby == null && partesObby.Length > 0) cuerpoObby = partesObby[0];
    }

    void Start() { DejarEntrarAObby(); }
    void OnDestroy() { todas.Remove(this); }
    void OnDisable() { Soltar(); }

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
        if (saliendo) { rbObby.linearVelocity = salida * loDevuelven; return; }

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
        donde = rbObby.position;
        if (!estuvoAfuera) afuera = donde + new Vector2(donde.x < caja.bounds.center.x ? -4f : 4f, 0f);
        obby.BloquearControl(this, true);
        var red = obby.GetComponent<RedDePesca>();
        if (red != null) red.SoltarAlQueLleva();
        ordenObby = anim.Dibujo.sortingOrder;
        anim.Dibujo.sortingOrder = OrdenAtrapado;
        Sonidos.Play(atrapa, "red_atrapa");
        Sonidos.Play(null, "obby_fuerza", 0.7f);

        bool pego = false;
        for (float t = 0f; t < loAgarran && obby.enabled; t += Time.deltaTime)
        {
            anim.Pose = Enredado(t);
            sacude = 1f;
            if (!pego && t >= lastimaA)
            {
                pego = true;
                vidas.HurtPincho(transform.position);
                if (vidas.EstaMuerto) break;
            }
            yield return null;
        }
        anim.Pose = null;
        agarrado = false;

        // lo devuelven para el lado de donde vino, hasta que queda afuera
        if (obby.enabled && !vidas.EstaMuerto)
        {
            salida = afuera - rbObby.position;
            salida = salida.sqrMagnitude > 0.01f ? salida.normalized : Vector2.left;
            saliendo = true;
            for (float t = 0f; t < 0.8f && LasToca() && obby.enabled; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();
            if (LasToca() && obby.enabled) obby.transform.position = afuera;   // por si algo lo trababa
        }
        Soltar();
    }

    void Soltar()
    {
        if (obby == null) return;
        if (agarrado || saliendo || obby.ControlBloqueado) obby.BloquearControl(this, false);
        if (agarrado) anim.Pose = null;
        if (anim != null && anim.Dibujo != null && anim.Dibujo.sortingOrder == OrdenAtrapado) anim.Dibujo.sortingOrder = ordenObby;
        agarrado = saliendo = false;
    }

    static Sprite Enredado(float t)
    {
        if (s_enredado == null || s_enredado[0] == null)
        {
            s_enredado = new Sprite[6];
            for (int i = 0; i < s_enredado.Length; i++) s_enredado[i] = Resources.Load<Sprite>("Dibujos/obby_en_algas_0" + i);
        }
        return s_enredado[(int)(t * 13f) % s_enredado.Length];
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
            a.rotas = a.estuvoAfuera = false;
            foreach (var d in a.dibujos) d.enabled = true;
            a.caja.enabled = true;
            a.DejarEntrarAObby();
        }
    }
}
