using UnityEngine;

/// <summary>
/// Pone la musica de esta escena al arrancar, de a poco. Un GameObject por escena con este script y su track.
/// Al pasar de nivel siempre arranca de cero, aunque el siguiente tenga el mismo track. Track vacio = este nivel no tiene musica.
/// </summary>
public class SceneMusic : MonoBehaviour
{
    public AudioClip track;
    [Range(0f, 1f)] public float volumen = 0.45f;
    [Tooltip("Cuando termina el tema, segundos de silencio antes de que vuelva a sonar (al azar entre estos dos). 0 y 0 = sin parar.")]
    public Vector2 descanso = new Vector2(25f, 50f);
    [Tooltip("Segundos que tarda en aparecer.")]
    public float aparece = 5f;

    void Start() { Arrancar(); }

    /// <summary>Desde el principio (al entrar al nivel, o al revivir).</summary>
    public void Arrancar()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayMusic(track, volumen, descanso, aparece, 1.5f);
    }
}
