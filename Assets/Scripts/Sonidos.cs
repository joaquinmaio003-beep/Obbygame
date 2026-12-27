using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sonidos "de fabrica". Si a algo no le asignaste un sonido en el Inspector, usa el suyo de la
/// carpeta Resources/refe_claud, buscandolo por nombre. Asi ningun nivel nuevo queda mudo por
/// olvidarse de arrastrar un clip: lo que pongas en el Inspector siempre manda, y si lo dejas
/// vacio suena el de fabrica. No va en ningun objeto: los scripts lo usan desde su codigo.
/// </summary>
public static class Sonidos
{
    const string Carpeta = "refe_claud/";

    /// <summary>
    /// Alcance para lo que pasa en el nivel (enemigos, rocas, plataformas): entero en toda la
    /// pantalla, se va apagando hasta una pantalla mas alla, y mas lejos no suena.
    /// </summary>
    public const float EnPantalla = 22f;
    static readonly Dictionary<string, AudioClip> cache = new();

    // Los de fabrica se cargan todos juntos al abrir el juego (son 3 MB). Antes cada uno se leia del disco la primera
    // vez que sonaba, en el medio de la accion: un tironcito en el primer salto, el primer golpe, etc.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Precargar()
    {
        foreach (var clip in Resources.LoadAll<AudioClip>(Carpeta.TrimEnd('/')))
        {
            clip.LoadAudioData();
            cache[clip.name] = clip;
        }
    }

    /// <summary>El clip asignado; si esta vacio, el de fabrica con ese nombre (null si no existe).</summary>
    public static AudioClip O(AudioClip asignado, string deFabrica)
    {
        if (asignado != null) return asignado;
        // Se busca una sola vez por nombre: si no existe queda anotado como que no hay (antes lo
        // volvia a buscar en cada reproduccion). Solo se busca de nuevo si el clip que habia se descargo.
        if (!cache.TryGetValue(deFabrica, out AudioClip clip) || (clip == null && !ReferenceEquals(clip, null)))
        {
            clip = Resources.Load<AudioClip>(Carpeta + deFabrica);
            cache[deFabrica] = clip;
        }
        return clip;
    }

    /// <summary>Reproduce el asignado o, si esta vacio, el de fabrica.</summary>
    public static void Play(AudioClip asignado, string deFabrica, float volumen = 1f)
    {
        AudioClip clip = O(asignado, deFabrica);
        if (clip != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(clip, volumen);
    }

    /// <summary>
    /// Igual, pero suena segun lo lejos que este de la camara: entero cerca, se apaga de la mitad
    /// de 'alcance' para afuera y mas lejos no suena. Para cosas que pasan fuera de pantalla.
    /// </summary>
    public static void PlayEn(AudioClip asignado, string deFabrica, Vector2 lugar, float alcance = 16f, float volumen = 1f)
    {
        float v = volumen * Volumen(lugar, alcance) * EnVista(lugar);
        if (v > 0.01f) Play(asignado, deFabrica, v);
    }

    /// <summary>Igual, para un sonido que no tiene uno de fabrica: suena el asignado, segun lo lejos que este.</summary>
    public static void PlayEn(AudioClip clip, Vector2 lugar, float alcance = 16f)
    {
        float v = Volumen(lugar, alcance) * EnVista(lugar);
        if (clip != null && v > 0.01f && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(clip, v);
    }

    /// <summary>
    /// Para lo que ATACA a Obby (taladro, dinamita, tiros): suena segun la distancia aunque venga de
    /// fuera de cuadro (el taladro escondido en el techo, el minero que tira desde arriba), asi avisa.
    /// </summary>
    public static void PlayAtaque(AudioClip asignado, string deFabrica, Vector2 lugar, float alcance = EnPantalla, float volumen = 1f)
    {
        float v = volumen * Volumen(lugar, alcance);
        if (v > 0.01f) Play(asignado, deFabrica, v);
    }

    /// <summary>Igual, para un sonido que no tiene uno de fabrica.</summary>
    public static void PlayAtaque(AudioClip clip, Vector2 lugar, float alcance = EnPantalla)
    {
        float v = Volumen(lugar, alcance);
        if (clip != null && v > 0.01f && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(clip, v);
    }

    /// <summary>Unidades fuera del borde de la pantalla en las que un sonido se termina de apagar.</summary>
    public const float FueraDePantalla = 3f;

    /// <summary>
    /// 1 si se ve en pantalla; afuera se apaga en 'FueraDePantalla' unidades y mas lejos no suena.
    /// Mide hasta el BORDE de lo que se ve (no en circulo): antes lo de arriba o abajo de la
    /// pantalla (otro piso de la cueva) sonaba entero aunque no se viera.
    /// </summary>
    public static float EnVista(Vector2 lugar)
    {
        var cam = Pantalla.Camara;
        if (cam == null || !cam.orthographic) return 1f;
        float alto = cam.orthographicSize, ancho = alto * cam.aspect;
        Vector2 c = cam.transform.position;
        float dx = Mathf.Max(0f, Mathf.Abs(lugar.x - c.x) - ancho);
        float dy = Mathf.Max(0f, Mathf.Abs(lugar.y - c.y) - alto);
        return 1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / FueraDePantalla);
    }

    // Que tan fuerte se escucha algo desde donde esta la camara: 1 cerca, 0 mas alla de 'alcance'.
    public static float Volumen(Vector2 lugar, float alcance)
    {
        var cam = Pantalla.Camara;
        if (alcance <= 0f || cam == null) return 1f;
        float d = Vector2.Distance(cam.transform.position, lugar);
        return 1f - Mathf.InverseLerp(alcance * 0.5f, alcance, d);
    }
}
