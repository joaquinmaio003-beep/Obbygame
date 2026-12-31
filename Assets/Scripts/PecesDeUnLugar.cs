using UnityEngine;

/// <summary>
/// PECES DE UN LUGAR: un grupito que se queda siempre en el mismo sector, como las luciernagas. Van de aca para alla
/// adentro del recuadro. Si Obby, una roca que cae o un moai que se mueve les pasan cerca, salen disparados para el otro lado y vuelven cuando
/// se les pasa el susto. Es solo decoracion: pasan por detras de las piedras y de Obby.
/// (Los que cruzan toda la pantalla son otros: PecesDelFondo.)
/// Uso: arrastra el prefab Peces_De_Un_Lugar, elegi el Color y estira el Area. En el editor se ven sin darle Play.
/// </summary>
public class PecesDeUnLugar : MonoBehaviour
{
    public enum Colores { Rojos, Verdes, Azules, Mezclados }
    public enum Tamanos { Chiquitos, Medianos, LosDos }

    public Colores color = Colores.Mezclados;
    public Tamanos tamano = Tamanos.LosDos;
    public int cantidad = 7;
    [Tooltip("El sector (ancho x alto), con este objeto en el medio. No se salen de ahi.")]
    public Vector2 area = new Vector2(8f, 3f);
    [Tooltip("Unidades por segundo, al azar entre estos dos.")]
    public Vector2 velocidad = new Vector2(0.5f, 1.2f);
    public float fps = 9f;
    [Header("Miedo")]
    [Tooltip("A que distancia se asustan de Obby, de las rocas que caen y del moai cuando se mueve. 0 = no se asustan.")]
    public float miedo = 2.6f;
    [Tooltip("Que tan rapido escapan.")]
    public float escapan = 5f;
    [Tooltip("Cuanto se pueden salir del recuadro escapando.")]
    public float seSalen = 3.5f;

    [Tooltip("Detras de las piedras (2) y de Obby (0), delante de los corales (-35).")]
    public int orden = -32;

    [Header("Dibujos (nadan mirando a la derecha)")]
    public Sprite[] chiquitoRojo;
    public Sprite[] chiquitoVerde, chiquitoAzul, medianoRojo, medianoVerde, medianoAzul;

    class Pez
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Sprite[] nada;
        public Vector2 lugar, va, meta, medio;
        public float rapido, cuadro, asustadoHasta, otraMeta, valor;   // valor: unos se asustan antes que otros
        public Vector2 huye;
    }
    Pez[] peces;

    // El dibujo que le toca al pez numero i.
    Sprite[] Dibujo(int i)
    {
        int c = color == Colores.Mezclados ? i % 3 : (int)color;
        bool mediano = tamano == Tamanos.Medianos || (tamano == Tamanos.LosDos && i % 4 == 3);   // uno mediano cada cuatro
        if (mediano) return c == 0 ? medianoRojo : c == 1 ? medianoVerde : medianoAzul;
        return c == 0 ? chiquitoRojo : c == 1 ? chiquitoVerde : chiquitoAzul;
    }

    void Start()
    {
        peces = new Pez[Mathf.Max(0, cantidad)];
        for (int i = 0; i < peces.Length; i++)
        {
            var d = Dibujo(i);
            if (d == null || d.Length == 0) { Debug.LogWarning("PecesDeUnLugar: faltan dibujos.", this); peces = null; enabled = false; return; }
            var go = new GameObject("Pez");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = orden;
            sr.sprite = d[0];
            var p = new Pez { tr = go.transform, sr = sr, nada = d, medio = d[0].bounds.extents };
            p.lugar = AlAzar(p);
            p.meta = AlAzar(p);
            p.rapido = Random.Range(velocidad.x, velocidad.y);
            p.va = new Vector2(Mathf.Sign(p.meta.x - p.lugar.x) * p.rapido, 0f);
            p.cuadro = Random.Range(0f, 8f);
            p.valor = Random.Range(0.75f, 1.15f);
            p.tr.localPosition = p.lugar;
            sr.flipX = p.va.x < 0f;
            peces[i] = p;
        }
    }

    // Un punto del sector donde el pez entra entero.
    Vector2 AlAzar(Pez p)
    {
        float x = Mathf.Max(0f, area.x * 0.5f - p.medio.x), y = Mathf.Max(0f, area.y * 0.5f - p.medio.y);
        return new Vector2(Random.Range(-x, x), Random.Range(-y, y));
    }

    // Lo que le da miedo ahora mismo: Obby, una roca que cae o un moai en movimiento.
    bool Peligro(Vector2 p, float radio, out Vector2 donde)
    {
        donde = p;
        if (radio <= 0f) return false;
        var obby = PlayerController2D.Actual;
        if (obby != null && ((Vector2)obby.transform.position - p).sqrMagnitude < radio * radio) { donde = obby.transform.position; return true; }
        return RocasQueCaen.RocaCerca(p, radio * 0.6f, out donde) || PushableBox.MoviendoseCerca(p, radio * 0.6f, out donde);
    }

    void Escapar(Pez p, Vector2 mundo, Vector2 de)
    {
        Vector2 d = mundo - de;
        if (d.sqrMagnitude < 0.01f) d = Random.insideUnitCircle;
        if (Time.time > p.asustadoHasta) p.huye = Random.insideUnitCircle * 0.5f;   // cada uno para donde le salga
        p.huye = (d.normalized + p.huye * 0.5f).normalized;
        p.asustadoHasta = Time.time + Random.Range(0.5f, 0.9f);
    }

    void Update()
    {
        if (peces == null || !Pantalla.Ve(transform.position, area * 0.5f + Vector2.one * seSalen)) return;
        float dt = Time.deltaTime;
        Vector2 aca = transform.position, tope = area * 0.5f + Vector2.one * seSalen;
        foreach (var p in peces)
        {
            Vector2 mundo = aca + p.lugar, quiere;
            if (Peligro(mundo, miedo * p.valor, out Vector2 de)) Escapar(p, mundo, de);

            bool asustado = Time.time < p.asustadoHasta;
            if (asustado)
            {
                quiere = p.huye * escapan;
                // hasta ahi nomas: en el borde sigue de costado (y no se sale del agua)
                if (Mathf.Abs(p.lugar.x) > tope.x && quiere.x * p.lugar.x > 0f) quiere.x = 0f;
                if ((Mathf.Abs(p.lugar.y) > tope.y && quiere.y * p.lugar.y > 0f) || (mundo.y > 5f && quiere.y > 0f) || (mundo.y < -6.8f && quiere.y < 0f)) quiere.y = 0f;
                p.va = Vector2.MoveTowards(p.va, quiere, 26f * dt);   // arranca de golpe
            }
            else
            {
                Vector2 falta = p.meta - p.lugar;
                if (falta.sqrMagnitude < 0.12f || (Time.time > p.otraMeta && Peligro(aca + p.meta, miedo, out _)))   // no vuelve adonde esta el peligro
                {
                    p.meta = AlAzar(p);
                    p.otraMeta = Time.time + 0.4f;
                    p.rapido = Random.Range(velocidad.x, velocidad.y);
                    falta = p.meta - p.lugar;
                }
                quiere = falta.normalized * p.rapido;
                quiere.y *= 0.6f;   // van mas a lo largo que a lo alto
                p.va = Vector2.MoveTowards(p.va, quiere, (p.va.sqrMagnitude > 4f ? 5f : 1.3f) * dt);   // frena y da la vuelta de a poco
            }
            p.lugar += p.va * dt;
            if (Mathf.Abs(p.va.x) > 0.08f) p.sr.flipX = p.va.x < 0f;
            p.tr.localPosition = p.lugar;
            p.cuadro += fps * Mathf.Min(2.6f, 0.5f + 0.5f * Mathf.Abs(p.va.magnitude) / Mathf.Max(0.1f, velocidad.y)) * dt;   // mas rapido, mas coletea
            p.sr.sprite = p.nada[(int)p.cuadro % p.nada.Length];
        }
    }

#if UNITY_EDITOR
    // Sin Play se ven los peces, del color y tamano elegidos, y el recuadro del sector.
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.75f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(transform.position, area);
        if (Application.isPlaying) return;
        for (int i = 0; i < cantidad; i++)
        {
            var d = Dibujo(i);
            if (d == null || d.Length == 0 || d[0] == null) continue;
            Vector2 m = d[0].bounds.extents;
            float x = (Mathf.Repeat(i * 0.618f + 0.1f, 1f) - 0.5f) * Mathf.Max(0f, area.x - m.x * 2f);
            float y = (Mathf.Repeat(i * 0.382f + 0.2f, 1f) - 0.5f) * Mathf.Max(0f, area.y - m.y * 2f);
            Vector2 c = (Vector2)transform.position + new Vector2(x, y);
            float lado = i % 3 == 1 ? -1f : 1f;   // algunos para el otro lado
            Gizmos.DrawGUITexture(new Rect(c.x - m.x * lado, c.y + m.y, m.x * 2f * lado, -m.y * 2f), d[0].texture);
        }
    }
#endif
}
