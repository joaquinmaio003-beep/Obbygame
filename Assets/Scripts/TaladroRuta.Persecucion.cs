using System.Collections;
using UnityEngine;

// Parte de TaladroRuta: las reglas de la PERSECUCION (con Ida Y Vuelta apagado). La maquina no se
// puede esquivar: si Obby le salta por encima y queda detras, muere; y si se queda mucho rato
// parado arriba, le explota debajo, sin avisar.
public partial class TaladroRuta
{
    [Header("Persecucion")]
    [Tooltip("Con Ida Y Vuelta apagado (persecucion): si Obby queda ATRAS de la maquina (salto por encima y se quedo detras), muere directamente y el nivel arranca de nuevo. Asi no se la puede esquivar.")]
    public bool matarSiQuedaAtras = true;
    [Tooltip("Con Ida Y Vuelta apagado (persecucion): si Obby se queda parado arriba de la maquina mas que 'Tiempo Arriba', le explota debajo y muere.")]
    public bool explotarSiSeQuedaArriba = true;
    [Tooltip("Segundos que puede estar parado arriba, sin ningun aviso. 0 = explota apenas se sube.")]
    public float tiempoArriba = 2.5f;
    [Tooltip("La explosion (dinamita_02 a 07).")]
    public Sprite[] explosion;
    public float explosionFps = 12f;
    [Tooltip("Sonido de la explosion. Vacio = el de fabrica (la de la dinamita).")]
    public AudioClip explosionSound;

    float arribaDesde = -1f;   // desde cuando esta Obby parado arriba (-1 = no esta)
    bool exploto;

    bool EsPersecucion => !idaYVuelta;

    // Si Obby se le pasa por encima y queda detras, muere (no se la puede esquivar).
    void ControlarQueNoQuedeAtras()
    {
        if (!matarSiQuedaAtras || !EsPersecucion || obby == null || obby.EstaMuerto) return;
        Bounds b = col.bounds;
        float atras = mira > 0 ? b.min.x : b.max.x;   // el borde de atras del cuerpo
        if ((obby.transform.position.x - atras) * mira < -0.2f) obby.Morir(Muerte.Taladro);
    }

    // Parado arriba (la maquina lo lleva: es su hijo) cuenta el tiempo; al bajarse se reinicia.
    void ControlarArriba()
    {
        if (!explotarSiSeQuedaArriba || !EsPersecucion || !motorPrendido || exploto || obby == null || obby.EstaMuerto) return;

        bool arriba = obbyPc != null && obbyPc.transform.parent == transform;
        if (!arriba)
        {
            arribaDesde = -1f;
            return;
        }
        if (arribaDesde < 0f) arribaDesde = Time.time;
        if (Time.time - arribaDesde >= tiempoArriba) StartCoroutine(Explotar());   // sin aviso: hacia algo que no se puede
    }

    IEnumerator Explotar()
    {
        exploto = true;
        Vector3 donde = obby.transform.position;
        var cuerpo = obby.GetComponent<Collider2D>();
        if (cuerpo != null) donde = cuerpo.bounds.center;

        obby.transform.SetParent(null, true);   // que no siga viajando arriba de la maquina
        obby.Morir(Muerte.Dinamita);

        Sonidos.PlayEn(explosionSound, "dinamita_explota", donde, Sonidos.EnPantalla);
        var camara = CameraFollow2D.Principal;
        if (camara != null) camara.Shake(0.35f, 0.25f);
        PolvoDelTecho.Sacudir(donde, 3f, 8, rb);

        // la explosion con el dibujo de la dinamita, por delante de todo, con su fogonazo de luz
        var go = new GameObject("Explosion");
        go.transform.position = new Vector3(donde.x, donde.y, 0f);
        go.transform.localScale = Vector3.one * 2f;   // del tamano de la de la dinamita
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = sr.sharedMaterial;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = 50;
        var luz = Luces.Punto(go.transform, go.transform.position, new Color(1f, 0.55f, 0.15f, 1f), 3f, 4.5f, "Fogonazo");

        int n = explosion != null ? explosion.Length : 0;
        float dura = Mathf.Max(0.3f, n / Mathf.Max(1f, explosionFps));
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            if (n > 0) r.sprite = explosion[Mathf.Min(n - 1, (int)(t * explosionFps))];
            luz.intensity = 3f * (1f - t / dura);
            yield return null;
        }
        Destroy(go);
    }

    void ReiniciarPersecucion()
    {
        arribaDesde = -1f;
        exploto = false;
    }
}
