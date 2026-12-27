using System.Collections;
using UnityEngine;

/// <summary>
/// PUERTA DE UN VAGON CON PALANCA. Un muro negro tapa el paso: Obby llega hasta la palanca, aprieta E y el muro se levanta.
/// No hace falta stunear a nadie. Va en el objeto de la palanca.
///
/// El que tira es Obby mismo (PlayerAnimator.Pose), no una copia: si justo esta titilando por un golpe,
/// titila el dibujo de tirar y listo.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PuertaDelVagon : MonoBehaviour
{
    [Tooltip("El muro negro que se levanta (con su collider en la capa Grounded).")]
    public SpriteRenderer puerta;
    [Tooltip("Obby tirando de la palanca, en orden (el dibujo trae la palanca incluida).")]
    public Sprite[] obbyTira;
    public float cuadrosPorSegundo = 8f;
    [Tooltip("Que tan cerca tiene que estar Obby para tirarla.")]
    public float alcance = 0.6f;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip palancaSound;
    public AudioClip puertaSound;

    /// <summary>Obby esta al lado de una palanca que se puede tirar (las valijas no usan la E en ese momento).</summary>
    public static bool ObbyAlLado { get; private set; }
    static PuertaDelVagon s_cual;

    const float Retrocede = 0.72f;   // lo que retrocede Obby en el dibujo, de la palanca hasta donde termina

    SpriteRenderer sr, tecla;
    PlayerController2D obby;
    PlayerAnimator anim;
    PlayerRespawn vidas;
    RockThrower manos;
    Rigidbody2D rbObby;
    bool abierta;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby != null)
        {
            manos = obby.GetComponent<RockThrower>();
            rbObby = obby.GetComponent<Rigidbody2D>();
            anim = obby.GetComponent<PlayerAnimator>();
            vidas = obby.GetComponent<PlayerRespawn>();
        }
        if (puerta == null) { Debug.LogWarning("PuertaDelVagon: falta la Puerta.", this); enabled = false; }
    }

    void Update()
    {
        if (abierta || obby == null) return;

        bool aca = obby.enabled && !obby.ControlBloqueado && obby.IsGrounded && !obby.IsDashing
                   && (manos == null || !manos.LlevaRocaGrande)
                   && Mathf.Abs(obby.transform.position.x - transform.position.x) < alcance
                   && Mathf.Abs(obby.transform.position.y - transform.position.y) < 1.5f;
        if (aca) { ObbyAlLado = true; s_cual = this; }
        else if (s_cual == this) { ObbyAlLado = false; s_cual = null; }
        MostrarTecla(aca);
        if (aca && RocaGrande.ApretoE()) StartCoroutine(Tirar());
    }

    bool Murio => vidas != null && vidas.EstaMuerto;

    IEnumerator Tirar()
    {
        abierta = true;
        ObbyAlLado = false;
        s_cual = null;
        MostrarTecla(false);
        obby.BloquearControl(this, true);

        if (obbyTira != null && obbyTira.Length > 0 && anim != null)
        {
            yield return Arrimarse();
            // desde aca la palanca la trae el dibujo de Obby
            sr.enabled = false;
            for (int i = 0; i < obbyTira.Length && !Murio; i++)
            {
                anim.Pose = obbyTira[i];
                if (i == obbyTira.Length - 1) Sonidos.Play(palancaSound, "palanca");
                yield return new WaitForSeconds(1f / Mathf.Max(1f, cuadrosPorSegundo));
            }
            if (!Murio)
            {
                yield return new WaitForSeconds(0.2f);
                PonerEn(transform.position.x - Retrocede);   // Obby queda donde termina el dibujo
            }
            anim.Pose = null;
            sr.flipX = false;   // la palanca queda tirada para este lado
            sr.enabled = true;
        }
        else Sonidos.Play(palancaSound, "palanca");
        obby.BloquearControl(this, false);

        if (!Murio) yield return Abrir();
    }

    // Camina el pasito que le falta hasta la palanca: asi el dibujo de tirar arranca donde esta parado.
    IEnumerator Arrimarse()
    {
        float hasta = Time.time + 0.4f, lado = Mathf.Sign(transform.position.x - obby.transform.position.x);
        obby.MoverSolo = lado * 0.45f;
        while (Time.time < hasta && !Murio && (transform.position.x - obby.transform.position.x) * lado > 0.06f) yield return null;
        obby.MoverSolo = 0f;
        if (Murio) yield break;
        PonerEn(transform.position.x);
        obby.MirarHacia(1);
    }

    void PonerEn(float x)
    {
        Vector3 p = obby.transform.position;
        p.x = x;
        obby.transform.position = p;
        rbObby.position = p;
        rbObby.linearVelocity = Vector2.zero;
    }

    // El muro sube entero hasta perderse en lo negro de arriba del vagon, y deja pasar.
    IEnumerator Abrir()
    {
        Sonidos.PlayEn(puertaSound, "puerta_abre", puerta.transform.position, Sonidos.EnPantalla);
        var cam = CameraFollow2D.Principal;
        if (cam != null) cam.Shake(0.3f, 0.05f);
        Transform t = puerta.transform;
        Vector3 p0 = t.position;
        float alto = puerta.bounds.size.y;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.6f)
        {
            t.position = p0 + Vector3.up * (alto * k * k);   // arranca pesado y acelera
            yield return null;
        }
        puerta.enabled = false;
        foreach (var c in puerta.GetComponents<Collider2D>()) c.enabled = false;
    }

    void MostrarTecla(bool ver)
    {
        if (!ver) { if (tecla != null) tecla.enabled = false; return; }
        if (tecla == null)
        {
            if (!RocaGrande.CargarTeclas()) return;
            tecla = new GameObject("Tecla E").AddComponent<SpriteRenderer>();
            tecla.transform.SetParent(transform, false);
            tecla.sortingOrder = 10;
        }
        tecla.enabled = true;
        var dibujos = RocaGrande.Teclas;
        tecla.sprite = dibujos[(int)(Time.time * 10f) % dibujos.Length];
        tecla.transform.localPosition = new Vector3(0f, 1.6f + Mathf.Sin(Time.time * 6f) * 0.06f, 0f);
    }

    void OnDisable()
    {
        if (s_cual == this) { ObbyAlLado = false; s_cual = null; }
        if (anim != null) anim.Pose = null;
        if (obby != null) { obby.MoverSolo = 0f; obby.BloquearControl(this, false); }
    }
}
