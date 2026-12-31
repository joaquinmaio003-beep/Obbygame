using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// SALTAR CINEMATICAS. La primera vez cada cinematica se ve entera. Desde la segunda, abajo a la derecha aparece
/// "ESPACIO: SALTAR CINEMATICA" y con espacio (o el boton de saltar del joystick) se saltea.
/// Sirve para todas sin tocarlas: pone la pantalla en negro y la hace correr rapidisimo hasta que Obby vuelve a tener el
/// control, asi todo queda igual que si se hubiera visto. No va en ningun objeto: se crea solo.
/// (La entrada del jefe tiene la suya, en JefeCaballero.Cinematica, pero comparte el "ya la vi").
/// </summary>
public class SaltoDeCinematicas : MonoBehaviour
{
    const float PasoRapido = 0.04f;   // segundos de juego por cuadro mientras corre: mas largo, Obby se pasa de los lugares

    /// <summary>Ya se vio esta cinematica alguna vez? Queda guardado aunque se cierre el juego.</summary>
    public static bool YaVista(string cual) => PlayerPrefs.GetInt("obby.vista." + cual, 0) == 1;
    public static void AnotarVista(string cual)
    {
        if (YaVista(cual)) return;
        PlayerPrefs.SetInt("obby.vista." + cual, 1);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        var go = new GameObject("Saltar cinematicas (auto)");
        DontDestroyOnLoad(go);
        go.AddComponent<SaltoDeCinematicas>();
    }

    string actual;        // la que se esta viendo (null = ninguna)
    float desde;
    bool saltando;
    Image negro;
    TextMeshProUGUI cartel;
    Camera cam;
    int capas, vsync, fpsTope;

    void OnEnable() { SceneManager.sceneLoaded += OtraEscena; }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OtraEscena;
        Soltar();
    }

    // Una cinematica que termina cambiando de nivel (el final del tren).
    void OtraEscena(Scene s, LoadSceneMode m)
    {
        if (actual != null && Time.unscaledTime - desde > 1f) AnotarVista(actual);
        actual = null;
        Soltar();
    }

    void Update()
    {
        var obby = PlayerController2D.Actual;
        string cual = obby != null ? obby.Cinematica : null;

        if (cual == null)
        {
            if (actual != null)   // termino
            {
                AnotarVista(actual);
                actual = null;
                if (saltando) { Soltar(); if (CameraFollow2D.Principal != null) CameraFollow2D.Principal.SnapToTarget(); }
                if (cartel != null) cartel.enabled = false;
            }
            return;
        }

        cual = SceneManager.GetActiveScene().name + "." + cual;
        if (cual != actual) { actual = cual; desde = Time.unscaledTime; return; }   // recien empieza

        if (saltando)
        {
            // tan rapido como de la maquina, pero siempre de a pasitos cortos
            if (Time.timeScale > 0f) Time.timeScale = Mathf.Clamp(PasoRapido / Mathf.Max(0.0005f, Time.unscaledDeltaTime), 1f, 60f);
            return;
        }

        if (!YaVista(actual) || Time.unscaledTime - desde < 0.35f) return;
        Armar();
        cartel.enabled = true;
        var c = cartel.color;
        c.a = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);
        cartel.color = c;
        if (Time.timeScale > 0f && Apreto()) Saltar();
    }

    static bool Apreto()
    {
        return (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
    }

    void Saltar()
    {
        saltando = true;
        cartel.enabled = false;
        StopAllCoroutines();
        negro.color = Color.black;
        negro.enabled = true;
        AudioListener.volume = 0f;
        // sin dibujar nada ni esperar a la pantalla, va mucho mas rapido
        cam = Pantalla.Camara;
        if (cam != null) { capas = cam.cullingMask; cam.cullingMask = 0; }
        vsync = QualitySettings.vSyncCount;
        fpsTope = Application.targetFrameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
    }

    // Todo vuelve a la normalidad y el negro se va.
    void Soltar()
    {
        if (cartel != null) cartel.enabled = false;
        if (!saltando) return;
        saltando = false;
        if (Time.timeScale > 0f) Time.timeScale = 1f;
        AudioListener.volume = 1f;
        QualitySettings.vSyncCount = vsync;
        Application.targetFrameRate = fpsTope;
        if (cam != null) cam.cullingMask = capas;
        if (isActiveAndEnabled) StartCoroutine(Aclarar());
        else if (negro != null) negro.enabled = false;
    }

    IEnumerator Aclarar()
    {
        for (float a = 1f; a > 0f; a -= Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.35f)
        {
            negro.color = new Color(0f, 0f, 0f, a);
            yield return null;
        }
        negro.enabled = false;
    }

    void Armar()
    {
        if (cartel != null) return;
        TMP_FontAsset fuente = null;   // la misma de las vidas
        foreach (var otro in FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None)) if (otro.font != null && otro.isActiveAndEnabled) { fuente = otro.font; break; }

        var go = new GameObject("Cartel");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9990;   // debajo del fundido entre niveles
        var escala = go.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 0.5f;

        negro = new GameObject("Negro").AddComponent<Image>();
        negro.transform.SetParent(go.transform, false);
        negro.raycastTarget = false;
        negro.enabled = false;
        var rn = negro.rectTransform;
        rn.anchorMin = Vector2.zero;
        rn.anchorMax = Vector2.one;
        rn.offsetMin = rn.offsetMax = Vector2.zero;

        cartel = new GameObject("Texto").AddComponent<TextMeshProUGUI>();
        cartel.transform.SetParent(go.transform, false);
        if (fuente != null) cartel.font = fuente;
        cartel.text = "ESPACIO: SALTAR CINEMATICA";
        cartel.fontSize = 30;
        cartel.color = Color.white;
        cartel.alignment = TextAlignmentOptions.BottomRight;
        cartel.raycastTarget = false;
        var rt = cartel.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-40f, 36f);
        rt.sizeDelta = new Vector2(1100f, 80f);
    }
}
