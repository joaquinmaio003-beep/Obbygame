using UnityEngine;

/// <summary>
/// Las piedras que salen del piso y corren cuando LEBOSS clava la espada (en rojo). Obby las salta. Siguen el piso, se
/// van achicando y se terminan contra una pared, en un borde o al llegar a su alcance. Las crea el jefe.
/// </summary>
public class OndaDePiedras : MonoBehaviour
{
    SpriteRenderer sr;
    Sprite[] cuadros;
    float lado, velocidad, alcance, escala, andado, proximoPolvo;
    LayerMask piso;
    bool pego;

    public static void Lanzar(Sprite[] cuadros, Vector2 donde, float lado, float velocidad, float alcance, float escala, LayerMask piso, int orden)
    {
        if (cuadros == null || cuadros.Length == 0) return;
        var o = new GameObject("Onda de piedras").AddComponent<OndaDePiedras>();
        o.sr = o.gameObject.AddComponent<SpriteRenderer>();
        o.sr.sortingOrder = orden;
        o.sr.flipX = lado < 0f;
        o.sr.sprite = cuadros[0];
        o.cuadros = cuadros;
        o.lado = lado;
        o.velocidad = velocidad;
        o.alcance = alcance;
        o.escala = escala;
        o.piso = piso;
        o.transform.position = donde;
        o.Crecer();
    }

    // Sale de golpe, y en el ultimo tramo se va hundiendo.
    void Crecer()
    {
        float alto = Mathf.Clamp01(andado / 0.8f + 0.3f) * Mathf.Clamp01((alcance - andado) / 2.5f);
        transform.localScale = new Vector3(escala, escala * alto, 1f);
    }

    void FixedUpdate()
    {
        float paso = velocidad * Time.fixedDeltaTime;
        Vector2 p = transform.position;
        var pared = Physics2D.Raycast(p + Vector2.up * 0.5f, new Vector2(lado, 0f), 0.6f + paso, piso);
        var abajo = Physics2D.Raycast(p + new Vector2(lado * paso, 0.6f), Vector2.down, 1.3f, piso);
        andado += paso;
        if (andado >= alcance || abajo.collider == null || (pared.collider != null && Mathf.Abs(pared.normal.x) > 0.7f)) { Destroy(gameObject); return; }
        transform.position = new Vector3(p.x + lado * paso, abajo.point.y, 0f);
        Crecer();
        sr.sprite = cuadros[(int)(andado * 2.2f) % cuadros.Length];
        if (andado >= proximoPolvo)
        {
            proximoPolvo = andado + 0.9f;
            NubePolvo.Lanzar(null, (Vector2)transform.position + Vector2.up * 0.15f, new Vector2(-lado * 0.8f, 0.7f), 0.25f, 0.7f, 0.45f, 0.6f, 0, sr.sortingOrder - 1);
        }
        Pegar();
    }

    // Lastima solo lo que se ve: un poco mas angosta y mas baja que el dibujo, asi saltarla es justo.
    void Pegar()
    {
        var obby = PlayerController2D.Actual;
        if (pego || obby == null || transform.localScale.y < escala * 0.35f) return;
        if (!obby.TryGetComponent(out Collider2D cuerpo) || !obby.TryGetComponent(out PlayerRespawn vidas)) return;
        Bounds b = sr.bounds, o = cuerpo.bounds;
        if (o.max.x < b.min.x + b.size.x * 0.2f || o.min.x > b.max.x - b.size.x * 0.2f || o.min.y > b.min.y + b.size.y * 0.6f || o.max.y < b.min.y) return;
        pego = true;
        vidas.Hurt(transform.position);
    }
}
