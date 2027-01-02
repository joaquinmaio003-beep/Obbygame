using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// El reloj del barco hundido: los segundos que faltan, arriba en el medio, y abajo las piezas y la red (apagadas hasta que se
/// juntan, con su color cuando ya estan puestas). Sin palabras: a donde va cada cosa lo dicen los contornos blancos. Se crea solo: no va en ningun objeto.
/// </summary>
public class RelojDelBarco : MonoBehaviour
{
    TextMeshProUGUI numero;
    Image[] iconos;
    int ultimo = -1;
    float latido;

    static readonly Color Apagada = new Color(0.12f, 0.14f, 0.18f, 0.85f), EnLaMano = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color Tranquilo = Color.white, Apurado = new Color(1f, 0.63f, 0.2f), Ultimos = new Color(1f, 0.25f, 0.2f);

    public static RelojDelBarco Crear(PiezaDelBarco[] piezas)
    {
        var go = new GameObject("Reloj del barco");
        var r = go.AddComponent<RelojDelBarco>();
        r.Armar(piezas);
        return r;
    }

    void Armar(PiezaDelBarco[] piezas)
    {
        TMP_FontAsset fuente = null;   // la misma de las vidas
        var hud = FindAnyObjectByType<HUD>();
        if (hud != null && hud.livesText != null) fuente = hud.livesText.font;

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var escala = gameObject.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 0.5f;

        numero = Texto("Segundos", fuente, 110f, new Vector2(0f, -34f), new Vector2(500f, 130f));

        iconos = new Image[piezas.Length];
        for (int i = 0; i < piezas.Length; i++)
        {
            var im = new GameObject("Pieza " + (i + 1)).AddComponent<Image>();
            im.transform.SetParent(transform, false);
            im.sprite = piezas[i] != null ? piezas[i].Dibujo : null;
            im.preserveAspect = true;
            im.raycastTarget = false;
            im.color = Apagada;
            Ubicar(im.rectTransform, new Vector2((i - (piezas.Length - 1) * 0.5f) * 104f, -170f), new Vector2(76f, 76f));
            iconos[i] = im;
        }
    }

    TextMeshProUGUI Texto(string nombre, TMP_FontAsset fuente, float tamano, Vector2 donde, Vector2 caja)
    {
        var t = new GameObject(nombre).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(transform, false);
        if (fuente != null) t.font = fuente;
        t.fontSize = tamano;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.color = Color.white;
        Ubicar(t.rectTransform, donde, caja);
        return t;
    }

    static void Ubicar(RectTransform r, Vector2 donde, Vector2 caja)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = donde;
        r.sizeDelta = caja;
    }

    /// <summary>Cuantos segundos faltan. En los ultimos diez late y suena.</summary>
    public void Poner(float segundos)
    {
        int n = Mathf.CeilToInt(segundos);
        if (n != ultimo)
        {
            ultimo = n;
            numero.text = n.ToString();
            numero.color = n <= 10 ? Ultimos : n <= 20 ? Apurado : Tranquilo;
            if (n <= 10 && n > 0) { latido = 1f; Sonidos.Play(null, "piedrita_rebota", 0.8f); }
        }
    }

    public void Juntada(int cual) { if (cual >= 0 && cual < iconos.Length) iconos[cual].color = EnLaMano; }
    public void Puesta(int cual) { if (cual >= 0 && cual < iconos.Length) iconos[cual].color = Color.white; }

    /// <summary>Lo logro: el numero se va.</summary>
    public void Ganar() { numero.color = new Color(0.6f, 0.9f, 0.32f); Destroy(gameObject, 1.2f); }

    public void Perder() { numero.text = "0"; numero.color = Ultimos; Destroy(gameObject, 1.2f); }

    void Update()
    {
        latido = Mathf.MoveTowards(latido, 0f, Time.deltaTime * 3f);
        numero.rectTransform.localScale = Vector3.one * (1f + 0.25f * latido);
    }
}
