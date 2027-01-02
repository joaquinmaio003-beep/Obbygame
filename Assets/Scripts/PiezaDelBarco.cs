using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Una pieza de la trampa del barco: la soga, la manivela, el carrete (van a la caja) y la red, que va colgada del techo. Tiene un contorno blanco para que se vea que se agarra.
/// Se agarra con solo tocarla, de a una: pesa, asi que Obby la lleva colgando de la mano y nada lento y hundiendose (eso lo
/// maneja BarcoHundido). Cuando llega a la caja se va sola a su lugar.
/// </summary>
[RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
public class PiezaDelBarco : MonoBehaviour
{
    [Tooltip("El brillito que titila al lado (se apaga al juntarla).")]
    public GameObject brillo;
    [Tooltip("La lucecita de la pieza.")]
    public Color color = new Color(1f, 0.9f, 0.6f, 1f);
    public float fuerza = 0.6f;
    public float radio = 1.5f;
    [Tooltip("Es la red: no va a la caja, se cuelga del techo de la bodega.")]
    public bool esLaRed = false;
    [Tooltip("El dibujo mientras Obby la lleva colgando de la mano. Vacio = el mismo.")]
    public Sprite enLaMano;

    public System.Action<PiezaDelBarco> AlJuntar;
    public Sprite Dibujo => sr != null ? sr.sprite : GetComponent<SpriteRenderer>().sprite;

    SpriteRenderer sr;
    Light2D luz;
    PlayerAnimator aQuien;
    [Tooltip("El borde blanco que late: dice que se puede agarrar.")]
    public ContornoBlanco contorno;
    Vector3 quieta;        // en el barco: cuando el barco se sacude, va con el
    float hamaca, velHamaca, xAntes;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        GetComponent<Collider2D>().isTrigger = true;
        quieta = transform.localPosition;
        luz = Luces.Punto(transform, transform.position, color, fuerza, radio, "Luz de la pieza");
    }

    void OnTriggerStay2D(Collider2D otro)   // Stay: si Obby ya estaba encima cuando arranca el tiempo, tambien la junta
    {
        if (aQuien == null && otro.GetComponentInParent<PlayerController2D>() != null) AlJuntar?.Invoke(this);
    }

    /// <summary>La agarra: queda colgando de su mano.</summary>
    public void Colgar(PlayerAnimator quien)
    {
        aQuien = quien;
        xAntes = quien.transform.position.x;
        if (contorno != null) contorno.Prender(false);
        GetComponent<Collider2D>().enabled = false;
        if (brillo != null) brillo.SetActive(false);
        sr.sortingOrder = 1;
        if (enLaMano != null) sr.sprite = enLaMano;
    }

    /// <summary>Se le suelta de la mano y cae (lo agarro el pez).</summary>
    public void Soltar() { aQuien = null; encajando = true; StartCoroutine(Caer()); }

    IEnumerator Caer()
    {
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            transform.position += Vector3.down * (2.5f * Time.deltaTime);
            transform.Rotate(0f, 0f, 60f * Time.deltaTime);
            yield return null;
        }
    }

    // Su lucecita se apaga a medida que Obby se acerca: sumada al farol, la dejaba encandilada.
    void Update()
    {
        if (luz == null || encajando || PlayerController2D.Actual == null) return;
        float lejos = aQuien != null ? 0f : Vector2.Distance(transform.position, PlayerController2D.Actual.transform.position);
        luz.intensity = fuerza * Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(1.5f, 5.5f, lejos));
    }

    /// <summary>Se va a su lugar en la caja ("donde" = en el barco, asi queda en su lugar aunque justo se este sacudiendo).</summary>
    public void IrA(Vector3 donde, int orden, float dura) { StopAllCoroutines(); StartCoroutine(Ir(donde, orden, dura)); }

    bool encajando;

    IEnumerator Ir(Vector3 donde, int orden, float dura)
    {
        encajando = true;
        sr.sortingOrder = 6;
        Vector3 de = transform.position;
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            float k = t / dura;
            transform.position = Vector3.Lerp(de, transform.parent.TransformPoint(donde), k * k * (3f - 2f * k)) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.4f);
            yield return null;
        }
        transform.localPosition = donde;
        transform.localRotation = Quaternion.identity;
        sr.sortingOrder = orden;
        if (luz != null) luz.intensity = esLaRed ? 0f : fuerza * 0.6f;
        if (esLaRed) sr.enabled = false;   // desde aca la muestra la red colgada
    }

    void LateUpdate()
    {
        if (encajando) return;
        if (aQuien == null) { transform.localPosition = quieta + Vector3.up * (esLaRed ? 0f : Mathf.Sin(Time.time * 2.2f + quieta.x) * 0.06f); return; }
        // cuelga como un pendulo: cuando Obby arranca o frena, se hamaca
        float dt = Mathf.Max(0.0001f, Time.deltaTime), x = aQuien.transform.position.x, vel = (x - xAntes) / dt;
        xAntes = x;
        velHamaca += (-vel * 9f - hamaca) * 18f * dt;
        velHamaca *= Mathf.Exp(-3.5f * dt);
        hamaca = Mathf.Clamp(hamaca + velHamaca * dt, -55f, 55f);
        var giro = Quaternion.Euler(0f, 0f, hamaca);
        float largo = (sr.sprite.bounds.extents.y + 0.03f) * transform.lossyScale.y;
        transform.SetPositionAndRotation(aQuien.ManoDeLaRed + giro * Vector3.down * largo, giro);
    }
}
