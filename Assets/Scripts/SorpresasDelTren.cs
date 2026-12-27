using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// SORPRESAS ADENTRO DEL TREN: mientras Obby esta en los vagones, cada tanto pasa algo AL AZAR, en el vagon
/// en el que este:
/// - se queda a oscuras unos segundos (el tren pasa por un tunel): las luces titilan, se apaga todo y las
///   ventanas quedan negras; solo alumbra el farol de Obby,
/// - el tren se sacude y se caen valijas del portaequipajes: si le caen a Obby le sacan una vida, y si le
///   caen a un enemigo lo dejan stuneado. Antes de caer tiemblan, para poder correrse.
///
/// Pone sola unas valijas en los portaequipajes de cada vagon (son las que se caen).
/// </summary>
public class SorpresasDelTren : MonoBehaviour
{
    [Tooltip("Los dibujos de los vagones por dentro.")]
    public SpriteRenderer[] vagones;
    [Tooltip("Valijas para el portaequipajes (las bajitas).")]
    public Sprite[] valijas;

    [Header("Cada cuanto")]
    [Tooltip("Segundos hasta la proxima sorpresa (al azar entre los dos numeros).")]
    public Vector2 cada = new Vector2(9f, 17f);
    [Tooltip("Probabilidad de que sea oscuridad. El resto de las veces se caen valijas.")]
    [Range(0f, 1f)] public float probabilidadOscuridad = 0.5f;

    [Header("Oscuridad")]
    [Tooltip("Segundos a oscuras (al azar entre los dos numeros).")]
    public Vector2 dura = new Vector2(2.5f, 4.5f);
    [Tooltip("Cuanta luz queda. 0 = negro total.")]
    [Range(0f, 0.5f)] public float luzQueQueda = 0.03f;
    public Color colorFarol = new Color(1f, 0.72f, 0.38f);
    public float intensidadFarol = 1.2f;
    public float radioFarol = 3.2f;
    public AudioClip oscuridadSound;

    [Header("Valijas que se caen")]
    [Tooltip("Cuantas se caen por vez (al azar entre los dos numeros).")]
    public Vector2Int cuantas = new Vector2Int(2, 3);
    [Tooltip("Cuantas pone en cada vagon.")]
    public int porVagon = 7;
    [Tooltip("Altura del portaequipajes, desde el borde de abajo del vagon.")]
    public float alturaEstante = 2.5f;
    [Tooltip("Segundos que tiemblan antes de caer.")]
    public float avisoCaida = 0.8f;
    public float gravedad = 22f;

    readonly List<SpriteRenderer> enEstante = new();
    PlayerController2D obby;
    PlayerRespawn vidas;
    Collider2D cuerpo;
    Light2D general, farol;
    SpriteRenderer ventanas;   // tapa el paisaje mientras esta oscuro
    float luzNormal, proxima;
    bool pasandoAlgo;
    LayerMask piso;
    static readonly Collider2D[] s_toca = new Collider2D[12];

    void Start()
    {
        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby == null || vagones == null || vagones.Length == 0) { enabled = false; return; }
        vidas = obby.GetComponent<PlayerRespawn>();
        cuerpo = obby.GetComponent<Collider2D>();
        piso = LayerMask.GetMask("Grounded");
        foreach (var l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            if (l.lightType == Light2D.LightType.Global) { general = l; break; }
        LlenarEstantes();
        proxima = Random.Range(cada.x, cada.y) * 0.7f;
    }

    void LlenarEstantes()
    {
        if (valijas == null || valijas.Length == 0) return;
        foreach (var v in vagones)
        {
            if (v == null) continue;
            Bounds b = v.bounds;
            for (int i = 0; i < porVagon; i++)
            {
                // repartidas en los dos tramos del estante (en el medio esta la puerta)
                float k = (i + Random.Range(0.2f, 0.8f)) / porVagon;
                float x = Mathf.Lerp(b.min.x + 0.7f, b.max.x - 0.7f, k);
                if (Mathf.Abs(x - b.center.x) < 1.6f) x = b.center.x + (x < b.center.x ? -1.9f : 1.9f);
                var go = new GameObject("Valija del estante");
                go.transform.SetParent(transform, true);
                var r = go.AddComponent<SpriteRenderer>();
                r.sharedMaterial = v.sharedMaterial;
                r.sprite = valijas[Random.Range(0, valijas.Length)];
                r.sortingOrder = v.sortingOrder + 1;
                go.transform.position = new Vector3(x, b.min.y + alturaEstante + r.sprite.bounds.extents.y, 0f);
                enEstante.Add(r);
            }
        }
    }

    // El vagon donde esta Obby (null = no esta adentro del tren)
    SpriteRenderer Actual()
    {
        Vector3 p = obby.transform.position;
        foreach (var v in vagones)
        {
            if (v == null) continue;
            Bounds b = v.bounds;
            if (p.x >= b.min.x - 0.5f && p.x <= b.max.x + 0.5f && p.y > b.min.y - 1f && p.y < b.max.y + 1f) return v;
        }
        return null;
    }

    void Update()
    {
        if (pasandoAlgo || obby.ControlBloqueado || !obby.enabled) return;
        var v = Actual();
        if (v == null) return;
        proxima -= Time.deltaTime;
        if (proxima > 0f) return;
        proxima = Random.Range(cada.x, cada.y);
        if (general != null && Random.value < probabilidadOscuridad) StartCoroutine(Oscuridad());
        else if (!TirarValijas(v) && general != null) StartCoroutine(Oscuridad());   // ya no quedan arriba
    }

    // ---- a oscuras ----

    IEnumerator Oscuridad()
    {
        pasandoAlgo = true;
        luzNormal = general.intensity;
        if (ventanas == null)
        {
            ventanas = new GameObject("Tunel (ventanas negras)").AddComponent<SpriteRenderer>();
            ventanas.transform.SetParent(transform, false);
            ventanas.sprite = CinematicaTren.PixelBlanco;
            ventanas.sortingOrder = vagones[0].sortingOrder - 2;   // delante del paisaje, detras del vagon
        }
        if (farol == null)
            farol = Luces.Punto(obby.transform, obby.transform.position + new Vector3(-0.4f, 0.3f, 0f), colorFarol, 0f, radioFarol, "Farol de Obby");

        // titila y se apaga
        Sonidos.Play(oscuridadSound, "luz_corte");
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            Poner(Mathf.Repeat(t * 9f, 1f) < 0.45f ? 0.8f : 0f);
            yield return null;
        }
        Poner(1f);
        float hasta = Time.time + Random.Range(dura.x, dura.y);
        while (Time.time < hasta) { Poner(1f); yield return null; }

        // vuelve, titilando
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            Poner(Mathf.Repeat(t * 9f, 1f) < 0.5f ? 0.2f : 0.9f);
            yield return null;
        }
        Normal();
        pasandoAlgo = false;
    }

    // k: 0 = luz normal, 1 = a oscuras
    void Poner(float k)
    {
        general.intensity = Mathf.Lerp(luzNormal, luzQueQueda, k);
        farol.intensity = intensidadFarol * k * (0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 5f, 0f));
        ventanas.color = new Color(0f, 0f, 0f, k);
        ventanas.enabled = true;
        var cam = Camera.main;
        if (cam == null) return;
        ventanas.transform.position = new Vector3(cam.transform.position.x, vagones[0].bounds.center.y, 0f);
        ventanas.transform.localScale = new Vector3(cam.orthographicSize * cam.aspect * 2f + 4f, vagones[0].bounds.size.y, 1f);
    }

    void Normal()
    {
        if (general != null && ventanas != null) general.intensity = luzNormal;
        if (farol != null) farol.intensity = 0f;
        if (ventanas != null) ventanas.enabled = false;
    }

    void OnDisable() { if (pasandoAlgo) Normal(); }

    // ---- se caen valijas ----

    bool TirarValijas(SpriteRenderer v)
    {
        // las del vagon, empezando por las mas cercanas a Obby
        Bounds b = v.bounds;
        float x = obby.transform.position.x;
        var hay = enEstante.FindAll(r => r != null && r.transform.position.x > b.min.x && r.transform.position.x < b.max.x);
        if (hay.Count == 0) return false;
        hay.Sort((p, q) => Mathf.Abs(p.transform.position.x - x).CompareTo(Mathf.Abs(q.transform.position.x - x)));

        var cam = CameraFollow2D.Principal;
        if (cam != null) cam.Shake(avisoCaida, 0.07f);
        Sonidos.Play(null, "plataforma_cruje");
        int n = Mathf.Min(hay.Count, Random.Range(cuantas.x, cuantas.y + 1));
        pasandoAlgo = true;
        for (int i = 0; i < n; i++)
        {
            enEstante.Remove(hay[i]);
            StartCoroutine(Caer(hay[i], avisoCaida + i * 0.25f, i == n - 1));
        }
        return true;
    }

    IEnumerator Caer(SpriteRenderer r, float espera, bool ultima)
    {
        Transform t = r.transform;
        Vector3 p0 = t.position;
        for (float k = 0f; k < espera; k += Time.deltaTime)
        {
            t.position = p0 + new Vector3(Random.Range(-1f, 1f) * 0.05f, Random.value * 0.04f, 0f);
            t.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * 40f) * 7f);
            yield return null;
        }
        r.sortingOrder = 4;   // cae por delante
        t.position = p0;

        float vel = 0f, giro = Random.Range(-260f, 260f);
        Vector2 medio = r.sprite.bounds.extents;
        bool rota = false;
        while (!rota)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            vel += gravedad * dt;
            float baja = vel * dt;
            Vector2 p = t.position;
            // le cae a Obby o a un enemigo
            if (cuerpo != null && Mathf.Abs(cuerpo.bounds.center.x - p.x) < cuerpo.bounds.extents.x + medio.x * 0.7f
                && Mathf.Abs(cuerpo.bounds.center.y - p.y) < cuerpo.bounds.extents.y + medio.y)
            {
                if (vidas != null) vidas.Hurt(p);
                rota = true;
            }
            else if (LeCaeAUnEnemigo(p, medio.y)) rota = true;
            else
            {
                var h = Physics2D.Raycast(p, Vector2.down, baja + medio.y, piso);
                if (h.collider != null && !h.collider.isTrigger && h.distance > 0f) { t.position = new Vector3(p.x, h.point.y + medio.y, 0f); rota = true; }
                else t.position = new Vector3(p.x, p.y - baja, 0f);
            }
            t.Rotate(0f, 0f, giro * dt);
            if (!rota) yield return null;
            if (p.y < p0.y - 12f) rota = true;
        }
        Sonidos.PlayEn(null, "plataforma_rompe", t.position, Sonidos.EnPantalla);
        EnemigoFX.Pixelar(r, null, 0.7f);
        Destroy(r.gameObject);
        if (ultima) pasandoAlgo = false;
    }

    static bool LeCaeAUnEnemigo(Vector2 p, float radio)
    {
        var filtro = new ContactFilter2D();
        filtro.NoFilter();
        int n = Physics2D.OverlapCircle(p, radio, filtro, s_toca);
        for (int i = 0; i < n; i++)
        {
            var e = s_toca[i].GetComponentInParent<IStunnable>();
            if (e == null) continue;
            e.HitByRock(p);
            return true;
        }
        return false;
    }
}
