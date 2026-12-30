using System.Collections;
using UnityEngine;

/// <summary>
/// EL SOLDADO DE LA BALIZA como ACTOR de cinematicas (el tren: niveles 8 y 9). No pega ni se le puede pegar: hace lo que
/// le pide la cinematica (correr, asustarse, agarrar la baliza, saltar, caer). El del nivel 4 es otro: SoldadoAntena.
/// Es el prefab Prefab/SoldadoBaliza; lo crean CinematicaTren y SubidaAlTecho.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class ActorSoldado : MonoBehaviour
{
    public Sprite[] quieto;
    public Sprite[] mira;
    [Tooltip("Los primeros 5 son el salto, los ultimos 2 el temblor.")]
    public Sprite[] susto;
    public Sprite[] agarra;
    public Sprite[] baliza;
    public Sprite[] corre;
    public Sprite[] tropieza;
    [Tooltip("Cayendo: patalea y la baliza se le va para arriba.")]
    public Sprite[] cae;
    [Tooltip("Agachado temblando, con la baliza en la cabeza.")]
    public Sprite[] agachado;
    public Sprite alerta;
    public LayerMask piso = 1 << 3;

    const int CuadrosDelSalto = 5;
    const float PieAlCentro = 0.5f;     // del centro del dibujo a la suela, con escala 1

    SpriteRenderer dibujo, parada;      // el, y la baliza cuando esta apoyada en el piso
    Sprite[] loop;
    float fps, cuadro;

    /// <summary>Sus pies.</summary>
    public Vector3 Pies
    {
        get => transform.position + Vector3.down * Alto;
        set => transform.position = value + Vector3.up * Alto;
    }
    float Alto => PieAlCentro * Mathf.Abs(transform.localScale.y);

    void Awake() { dibujo = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        if (loop == null || loop.Length == 0) return;
        cuadro = (cuadro + Time.deltaTime * fps) % loop.Length;
        dibujo.sprite = loop[(int)cuadro];
    }

    public void Orden(int orden)
    {
        dibujo.sortingOrder = orden;
        if (parada != null) parada.sortingOrder = orden;
    }

    public void Mirar(int lado)
    {
        var s = transform.localScale;
        s.x = Mathf.Abs(s.x) * (lado < 0 ? -1f : 1f);
        transform.localScale = s;
    }

    /// <summary>Repite esta animacion hasta que se le pida otra.</summary>
    public void Repetir(Sprite[] anim, float cuadrosPorSegundo)
    {
        if (loop != anim) cuadro = 0f;
        loop = anim;
        fps = cuadrosPorSegundo;
        if (anim != null && anim.Length > 0) dibujo.sprite = anim[(int)cuadro % anim.Length];
    }

    /// <summary>Se queda en este cuadro.</summary>
    public void Clavar(Sprite s) { loop = null; dibujo.sprite = s; }

    /// <summary>La pasa una vez y queda en el ultimo cuadro.</summary>
    public IEnumerator UnaVez(Sprite[] anim, int desde, int cuantos, float cuadrosPorSegundo)
    {
        loop = null;
        for (int i = desde; i < Mathf.Min(desde + cuantos, anim.Length); i++)
        {
            dibujo.sprite = anim[i];
            yield return new WaitForSeconds(1f / cuadrosPorSegundo);
        }
    }

    /// <summary>Los pies en el piso que tenga abajo.</summary>
    public void Apoyar()
    {
        var h = Physics2D.Raycast(transform.position + Vector3.up * 0.3f, Vector2.down, 8f, piso);
        if (h.collider != null) Pies = new Vector3(transform.position.x, h.point.y, 0f);
    }

    // ---- la baliza ----

    /// <summary>La deja parada en el piso, de este lado de el (1 = derecha, -1 = izquierda).</summary>
    public void PlantarBaliza(int lado)
    {
        if (parada == null)
        {
            parada = new GameObject("Baliza").AddComponent<SpriteRenderer>();
            parada.sharedMaterial = dibujo.sharedMaterial;
        }
        float e = Mathf.Abs(transform.localScale.x);
        parada.sprite = baliza[0];
        parada.sortingLayerID = dibujo.sortingLayerID;
        parada.sortingOrder = dibujo.sortingOrder;
        parada.transform.localScale = new Vector3(e * lado, e, 1f);   // en el dibujo esta a su derecha
        parada.transform.position = transform.position;
        parada.enabled = true;
    }

    /// <summary>Ve a Obby: "!", salto del susto y se queda temblando un ratito.</summary>
    public IEnumerator Asustarse(float tiembla = 0.35f)
    {
        var signo = Signo();
        Sonidos.Play(null, "enemigo_alerta");
        yield return UnaVez(susto, 0, CuadrosDelSalto, 11f);
        for (float t = 0f; t < tiembla; t += Time.deltaTime)
        {
            dibujo.sprite = susto[CuadrosDelSalto + (int)(t * 18f) % (susto.Length - CuadrosDelSalto)];
            yield return null;
        }
        if (signo != null) Destroy(signo);
    }

    /// <summary>Agarra la baliza que tenia al lado (tiene que estar mirando para ese lado) y se la sube a la cabeza.</summary>
    public IEnumerator Agarrar(float cuadrosPorSegundo = 12f)
    {
        if (parada != null) parada.enabled = false;   // desde aca esta en su dibujo
        yield return UnaVez(agarra, 0, agarra.Length, cuadrosPorSegundo);
    }

    /// <summary>La toco: la baliza parada se bambolea un poquito.</summary>
    public void BambolearBaliza() { StartCoroutine(Bambolear()); }

    IEnumerator Bambolear()
    {
        for (int i = 1; parada != null && i <= baliza.Length; i++)
        {
            parada.sprite = baliza[i % baliza.Length];   // termina derecha
            yield return new WaitForSeconds(0.08f);
        }
    }

    // ---- moverse ----

    /// <summary>Corre con la baliza en la cabeza hasta esa X, siguiendo el piso. soloBaja: no se sube a lo que haya mas alto
    /// (el techo del vagon, cuando baja del carbon).</summary>
    public IEnumerator Correr(float hastaX, float velocidad, bool soloBaja = false)
    {
        int lado = hastaX >= transform.position.x ? 1 : -1;
        Mirar(lado);
        Repetir(corre, 14f);
        Vector3 p = Pies;
        float suelo = p.y;
        int ultimo = -1;
        while ((hastaX - p.x) * lado > 0f)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            p.x += lado * velocidad * dt;
            var h = Physics2D.Raycast(new Vector2(p.x, p.y + 1.6f), Vector2.down, 6f, piso);
            // un hueco cortito (la union de dos vagones): lo pasa de largo si enseguida sigue el piso
            bool hueco = !soloBaja && (h.collider == null || h.point.y < p.y - 0.4f) && Sigue(p, lado);
            if (!hueco && h.collider != null && (!soloBaja || h.point.y < suelo + 0.15f)) suelo = h.point.y;
            p.y = Mathf.MoveTowards(p.y, suelo, 14f * dt);
            Pies = p;
            int va = (int)cuadro;
            if (va != ultimo && (va == 1 || va == 4)) Sonidos.PlayEn(null, "paso", transform.position);
            ultimo = va;
            yield return null;
        }
    }

    bool Sigue(Vector3 p, int lado)
    {
        var h = Physics2D.Raycast(new Vector2(p.x + lado * 1.5f, p.y + 1.6f), Vector2.down, 2.2f, piso);
        return h.collider != null && Mathf.Abs(h.point.y - p.y) < 0.4f;
    }

    /// <summary>Se tira de un salto hasta ahi (los pies), con la baliza volando arriba.</summary>
    public IEnumerator Saltar(Vector3 destino, float alto, float dura)
    {
        Vector3 de = Pies;
        Mirar(destino.x >= de.x ? 1 : -1);
        Repetir(cae, 12f);
        for (float t = 0f; t < dura; t += Time.deltaTime)
        {
            float k = t / dura;
            Pies = Vector3.Lerp(de, destino, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * alto);
            yield return null;
        }
        Pies = destino;
    }

    /// <summary>Cae derecho, pataleando, hasta esta altura de los pies.</summary>
    public IEnumerator Caer(float hastaY, float velocidadInicial = 0f, float gravedad = 30f, float gira = 0f)
    {
        Repetir(cae, 14f);
        float vy = velocidadInicial, giro = 0f;
        Vector3 p = Pies;
        for (float t = 0f; p.y > hastaY && t < 6f; t += Time.deltaTime)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            vy = Mathf.Max(vy - gravedad * dt, -18f);
            p.y = Mathf.Max(hastaY, p.y + vy * dt);
            giro += gira * dt;
            transform.rotation = Quaternion.identity;
            Pies = p;
            transform.rotation = Quaternion.Euler(0f, 0f, giro);
            yield return null;
        }
        transform.rotation = Quaternion.identity;
        Pies = p;
    }

    /// <summary>Se queda agachado, temblando.</summary>
    public void Agacharse() { Repetir(agachado, 9f); }

    /// <summary>El "!" arriba de la cabeza. masArriba: para que no lo tape la baliza.</summary>
    public GameObject Signo(float masArriba = 0f)
    {
        if (alerta == null) return null;
        var go = new GameObject("Alerta");
        go.transform.position = transform.position + Vector3.up * (0.7f * transform.localScale.y + masArriba);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = alerta;
        r.sharedMaterial = dibujo.sharedMaterial;
        r.sortingOrder = 12;
        return go;
    }

    void OnDisable() { if (parada != null) parada.enabled = false; }
    void OnDestroy() { if (parada != null) Destroy(parada.gameObject); }
}
