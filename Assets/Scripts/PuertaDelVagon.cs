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
    [Tooltip("Los dibujos de antes. Ahora usa Resources/Dibujos/obby_palanca_00 al 09; si esos faltan, usa estos.")]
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

    // La animacion: se afirma, tira y no se mueve, hace fuerza, cede de golpe y se va para atras. Cuanto dura cada cuadro.
    static readonly float[] Tiempos = { 0.09f, 0.1f, 0.13f, 0.09f, 0.16f, 0.05f, 0.05f, 0.17f, 0.1f, 0.06f };
    const int CuadroFuerza = 2, CuadroTope = 7;   // cuando hace fuerza y cuando la palanca llega al tope
    static Sprite[] s_tira;

    static bool HayDibujos()
    {
        if (s_tira == null || s_tira[0] == null)
        {
            s_tira = new Sprite[Tiempos.Length];
            for (int i = 0; i < s_tira.Length; i++) s_tira[i] = Resources.Load<Sprite>("Dibujos/obby_palanca_" + i.ToString("00"));
        }
        return System.Array.TrueForAll(s_tira, d => d != null);
    }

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

        bool nuevos = HayDibujos();
        Sprite[] cuadros = nuevos ? s_tira : obbyTira;
        if (cuadros != null && cuadros.Length > 0 && anim != null)
        {
            yield return Arrimarse();
            // desde aca la palanca la trae el dibujo de Obby
            sr.enabled = false;
            for (int i = 0; i < cuadros.Length && !Murio; i++)
            {
                anim.Pose = cuadros[i];
                if (nuevos && i == CuadroFuerza) Sonidos.Play(null, "obby_fuerza");
                if (i == (nuevos ? CuadroTope : cuadros.Length - 1))
                {
                    Sonidos.Play(palancaSound, "palanca");
                    if (nuevos && CameraFollow2D.Principal != null) CameraFollow2D.Principal.Shake(0.12f, 0.05f);
                }
                yield return new WaitForSeconds(nuevos ? Tiempos[i] : 1f / Mathf.Max(1f, cuadrosPorSegundo));
            }
            if (!Murio)
            {
                if (!nuevos) yield return new WaitForSeconds(0.2f);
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

    /// <summary>Se levanta para que pase alguien de una cinematica (el soldado de la baliza) y se cierra atras de el.
    /// Obby la tiene que abrir igual con la palanca.</summary>
    public void DejarPasar(Transform quien) { if (!abierta && puerta != null) StartCoroutine(Pasada(quien)); }

    IEnumerator Pasada(Transform quien)
    {
        Transform t = puerta.transform;
        Vector3 p0 = t.position;
        float alto = puerta.bounds.size.y * 0.8f, lado = Mathf.Sign(p0.x - quien.position.x);
        while (quien != null && (p0.x - quien.position.x) * lado > 4.5f) yield return null;
        Sonidos.PlayEn(puertaSound, "puerta_abre", p0, Sonidos.EnPantalla);
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.22f) { t.position = p0 + Vector3.up * (alto * k); yield return null; }
        while (quien != null && (quien.position.x - p0.x) * lado < 1.4f) yield return null;
        for (float k = 1f; k > 0f; k -= Time.deltaTime / 0.18f) { t.position = p0 + Vector3.up * (alto * k * k); yield return null; }
        t.position = p0;
        Sonidos.PlayEn(null, "roca_impacto", p0, Sonidos.EnPantalla);
        var cam = CameraFollow2D.Principal;
        if (cam != null) cam.Shake(0.15f, 0.05f);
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
