using UnityEngine;

/// <summary>
/// LA RED QUE TIRA OBBY abajo del agua. Sale chica, se abre en el camino y encierra al primer enemigo que toca. Si
/// no toca a nadie pierde fuerza, se hunde y se deshace. No va en ninguna escena: la crea RedDePesca.
/// </summary>
public class RedVoladora : MonoBehaviour
{
    const float SeAbreEn = 0.22f;
    const float SeHunde = 0.7f;      // segundos que cae, sin fuerza, antes de deshacerse

    RedDePesca arma;
    SpriteRenderer dibujo;
    Rigidbody2D rb;
    Vector2 desde, hacia;
    float t, sinFuerza;
    bool usada;

    public static void Tirar(RedDePesca arma, Vector2 desde, Vector2 hacia, SpriteRenderer obby)
    {
        var go = new GameObject("Red (tiro)");
        go.transform.position = desde;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(hacia.y, hacia.x) * Mathf.Rad2Deg);

        var r = go.AddComponent<RedVoladora>();
        r.arma = arma;
        r.desde = desde;
        r.hacia = hacia;
        r.dibujo = go.AddComponent<SpriteRenderer>();
        r.dibujo.sprite = arma.abierta;
        r.dibujo.sharedMaterial = obby.sharedMaterial;
        r.dibujo.sortingLayerID = obby.sortingLayerID;
        r.dibujo.sortingOrder = obby.sortingOrder + 1;

        // dinamico sin gravedad: vuela derecho y detecta a los enemigos, que son triggers
        r.rb = go.AddComponent<Rigidbody2D>();
        r.rb.gravityScale = 0f;
        r.rb.freezeRotation = true;
        r.rb.linearVelocity = hacia * arma.velocidad;
        var c = go.AddComponent<CircleCollider2D>();
        c.isTrigger = true;
        c.radius = 0.55f;
        r.Agrandar();
    }

    void Update()
    {
        t += Time.deltaTime;
        Agrandar();
        if (sinFuerza <= 0f && (rb.position - desde).sqrMagnitude < arma.alcance * arma.alcance) return;

        // llego hasta donde podia: se frena y se hunde
        sinFuerza += Time.deltaTime;
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.down * 1.2f, 40f * Time.deltaTime);
        if (sinFuerza > SeHunde) Deshacer();
    }

    void Agrandar()
    {
        float e = arma.tamano * Mathf.Lerp(0.35f, 1f, t / SeAbreEn);
        transform.localScale = new Vector3(e, e, 1f);
    }

    void OnTriggerEnter2D(Collider2D otro)
    {
        if (usada || otro.GetComponentInParent<PlayerController2D>() != null) return;

        var enemigo = otro.GetComponentInParent<EnemigoDeAgua>();
        if (enemigo != null)
        {
            if (!enemigo.Atrapar(arma)) return;   // ya estaba en una red: sigue de largo
            usada = true;
            Destroy(gameObject);
            return;
        }
        if (!otro.isTrigger) Deshacer();   // pared, piso
    }

    void Deshacer()
    {
        if (usada) return;
        usada = true;
        EnemigoFX.Pixelar(dibujo, null, 0.5f);
        Destroy(gameObject);
    }
}
