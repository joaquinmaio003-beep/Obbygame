using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Maneja la musica (aparece y se va de a poco, y puede descansar entre una vuelta y la otra) y los efectos de sonido del juego.
/// Es un singleton que sobrevive entre escenas.
///
/// Setup: creá un GameObject vacio "AudioManager" y ponele este script.
/// Otros scripts llaman AudioManager.Instance.PlaySFX(clip) o PlayMusic(clip).
/// </summary>
public class AudioManager : MonoBehaviour
{
    static AudioManager _instance;
    // Se crea solo si no existe (asi no depende de que lo pongas en la escena).
    public static AudioManager Instance
    {
        get
        {
            if (_instance == null)
                _instance = new GameObject("AudioManager (auto)").AddComponent<AudioManager>();
            return _instance;
        }
    }

    [Range(0f, 1f)] public float musicVolume = 0.6f;
    [Range(0f, 1f)] public float sfxVolume = 0.42f;
    [Range(0f, 0.3f)]
    [Tooltip("Variacion de tono al azar en cada efecto. Hace que dos sonidos iguales " +
             "disparados juntos (ej: dos enemigos aplastados) se escuchen como dos y no como uno.")]
    public float sfxPitchVariation = 0.07f;

    AudioSource musicSource;
    AudioSource[] sfxPool;     // varias voces: los efectos simultaneos no se pisan
    int sfxIndex;

    // La musica: 'pedida' es la que tiene que sonar; la que suena se va apagando y recien ahi arranca la otra.
    AudioClip pedida, sonando;
    float volumenPedido, entrada = 3f, salida = 1.5f, proxima;
    Vector2 silencio;      // segundos callada entre una vuelta y la otra (0 = sin parar)
    float volumenAlIrse;
    bool esperando;
    bool cortar;           // se pidio que parara: si vuelve la misma, arranca de cero
    bool enPausa;          // callada por una cinematica: despues sigue por donde iba

    const int SfxVoices = 8;

    void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureSources();
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    void OnDestroy() { SceneManager.sceneLoaded -= AlCargarEscena; }

    // Nivel nuevo: la del anterior se corta siempre. Si este tiene musica (SceneMusic), la pide despues y arranca de cero.
    void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        StopMusic(0.5f);
    }

    void EnsureSources()
    {
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.reverbZoneMix = 0f;   // la musica no hace eco en la cueva (los efectos si)
        }
        if (sfxPool == null || sfxPool.Length == 0)
        {
            sfxPool = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                sfxPool[i] = src;
            }
        }
    }

    /// <summary>
    /// Pone una musica, de a poco. Si ya suena esa, no la reinicia.
    /// volumen (0..1), ademas del Music Volume general. descanso = segundos callada entre una vuelta y la otra, al azar
    /// entre los dos (cero = se repite sin parar). demora = segundos antes de arrancar.
    /// </summary>
    public void PlayMusic(AudioClip clip, float volumen = 1f, Vector2 descanso = default, float aparece = 3f, float demora = 0f)
    {
        if (clip == null) { StopMusic(); return; }
        EnsureSources();
        volumenPedido = volumen;
        silencio = descanso;
        entrada = Mathf.Max(0.05f, aparece);
        if (clip == pedida) return;
        pedida = clip;
        volumenAlIrse = musicSource.volume;
        proxima = Time.unscaledTime + demora;
    }

    /// <summary>La musica se apaga de a poco. La proxima vez, aunque sea la misma, arranca de cero.</summary>
    public void StopMusic(float segundos = 1.5f)
    {
        if (pedida == null) return;
        pedida = null;
        cortar = true;
        salida = Mathf.Max(0.05f, segundos);
        volumenAlIrse = musicSource != null ? musicSource.volume : 0f;
    }

    void Update()
    {
        if (musicSource == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // anda aunque el juego este pausado o congelado por un golpe

        if (pedida != sonando || cortar)   // la de antes se va; recien ahi entra la nueva
        {
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, 0f, volumenAlIrse * dt / salida);
            if (musicSource.isPlaying && musicSource.volume > 0.001f) return;
            musicSource.Stop();
            musicSource.clip = sonando = pedida;
            esperando = true;
            enPausa = cortar = false;
            salida = 1.5f;
        }
        if (sonando == null) return;

        // en las cinematicas no suena: se apaga rapido y, cuando Obby vuelve a tener el control, sigue
        var obby = PlayerController2D.Actual;
        if (obby != null && obby.EnCinematica)
        {
            if (esperando) { proxima = Mathf.Max(proxima, Time.unscaledTime + 1f); return; }
            if (enPausa) return;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, 0f, Mathf.Max(0.05f, musicVolume * volumenPedido) * dt / 0.8f);
            if (musicSource.volume <= 0.001f) { musicSource.Pause(); enPausa = true; }
            return;
        }
        if (enPausa) { enPausa = false; musicSource.UnPause(); }

        if (!musicSource.isPlaying)
        {
            if (!esperando) { esperando = true; proxima = Time.unscaledTime + Random.Range(silencio.x, silencio.y); }   // termino la vuelta: descansa
            if (Time.unscaledTime < proxima) return;
            esperando = false;
            musicSource.volume = 0f;
            musicSource.loop = silencio.y <= 0f;
            musicSource.Play();
        }
        float hasta = musicVolume * Mathf.Clamp01(volumenPedido);
        musicSource.volume = Mathf.MoveTowards(musicSource.volume, hasta, Mathf.Max(hasta, 0.05f) * dt / entrada);
    }

    /// <summary>Reproduce un efecto una vez. Cada llamada usa una voz distinta, con un
    /// toque de variacion de tono, asi dos efectos simultaneos se escuchan separados.
    /// volumen (0..1) = que tan fuerte suena este en particular (ej: mas bajo si esta lejos).</summary>
    public void PlaySFX(AudioClip clip, float volumen = 1f)
    {
        if (clip == null || volumen <= 0f) return;
        EnsureSources();

        var src = sfxPool[sfxIndex];
        sfxIndex = (sfxIndex + 1) % sfxPool.Length;

        src.pitch = 1f + Random.Range(-sfxPitchVariation, sfxPitchVariation);
        src.PlayOneShot(clip, sfxVolume * Mathf.Clamp01(volumen));
    }
}
