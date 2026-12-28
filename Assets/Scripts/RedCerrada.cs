using UnityEngine;

/// <summary>
/// LA RED CERRADA alrededor de un enemigo atrapado (Obby enredado tiene sus dibujos: ObbyEnredado). Lo tapa entero, lo
/// sigue y se mueve cuando forcejea. No va en ninguna escena: la crea quien la necesita con Envolver.
/// </summary>
public class RedCerrada : MonoBehaviour
{
    const float Cierra = 0.18f;      // segundos que tarda en cerrarse

    SpriteRenderer dibujo, quien;
    float escala, t;

    /// <summary>Cuanto se sacude lo que hay adentro: 0 = quieto, 1 = a punto de romperla.</summary>
    public float Forcejeo { get; set; }

    /// <summary>Envuelve a 'quien' con una red de este alto (en unidades). material = con que se dibuja.</summary>
    public static RedCerrada Envolver(SpriteRenderer quien, Sprite red, float alto, Material material)
    {
        if (quien == null || red == null) return null;
        var go = new GameObject("Red");
        go.transform.SetParent(quien.transform, false);
        go.transform.localPosition = quien.transform.InverseTransformPoint(quien.bounds.center);

        var r = go.AddComponent<RedCerrada>();
        r.quien = quien;
        r.dibujo = go.AddComponent<SpriteRenderer>();
        r.dibujo.sprite = red;
        r.dibujo.sharedMaterial = material != null ? material : quien.sharedMaterial;
        r.escala = alto / Mathf.Max(0.01f, red.bounds.size.y * Mathf.Abs(quien.transform.lossyScale.y));
        r.LateUpdate();
        return r;
    }

    void LateUpdate()
    {
        if (quien == null) { Destroy(gameObject); return; }
        t += Time.deltaTime;
        float e = escala * Mathf.Lerp(1.7f, 1f, Mathf.SmoothStep(0f, 1f, t / Cierra));   // llega abierta y se cierra
        float tira = Mathf.Sin(t * (9f + 15f * Forcejeo)) * (0.02f + 0.07f * Forcejeo);
        transform.localScale = new Vector3(e * (1f + tira), e * (1f - tira), 1f);
        transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 13f) * 6f * Forcejeo);
        dibujo.sortingLayerID = quien.sortingLayerID;
        dibujo.sortingOrder = quien.sortingOrder + 1;
        quien.enabled = t < Cierra;   // ya cerrada, el de adentro queda escondido entero: no le sobresale nada
    }

    /// <summary>Se rompe en pixeles y lo suelta.</summary>
    public void Romper(AudioClip sonido = null)
    {
        EnemigoFX.Pixelar(dibujo, null, 0.7f);
        Sonidos.PlayEn(sonido, "red_rompe", transform.position, Sonidos.EnPantalla);
        Quitar();
    }

    /// <summary>Desaparece sin romperse (el nivel se reinicio, o el de adentro se murio).</summary>
    public void Quitar()
    {
        if (quien != null) quien.enabled = true;   // se lo vuelve a ver
        dibujo.enabled = false;
        enabled = false;
        Destroy(gameObject);
    }
}
