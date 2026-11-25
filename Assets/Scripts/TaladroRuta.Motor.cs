using UnityEngine;
using UnityEngine.Rendering.Universal;

// Parte de TaladroRuta: el MOTOR y el FAROL. Apagado mientras espera (escondido en la roca no se
// ve ni se oye). Al arrancar se prende el farol de adelante (titila en la cinematica) y suena el
// motor: fuerte y mas agudo andando, mas bajo en marcha atras y despacito parado.
public partial class TaladroRuta
{
    [Header("Motor")]
    [Tooltip("Ruido del motor, en loop mientras esta prendido. Vacio = el de fabrica.")]
    public AudioClip motorSound;
    [Range(0f, 1f)] public float volumenMotor = 0.5f;
    [Tooltip("Hasta que distancia de la camara se escucha el motor (de la mitad para afuera se va apagando).")]
    public float alcanceMotor = 22f;
    [Tooltip("Que tan fuerte suenan los bloques que rompe (1 = como siempre).")]
    [Range(0f, 1f)] public float volumenRomper = 0.35f;

    [Header("Farol")]
    [Tooltip("Luz de adelante, sale del farolito amarillo y alumbra para donde va.")]
    public bool farol = true;
    public Color colorFarol = new Color(1f, 0.88f, 0.55f, 1f);
    public float intensidadFarol = 1.4f;
    [Tooltip("Hasta donde llega el haz, en unidades.")]
    public float largoFarol = 9f;
    [Tooltip("Que tan abierto es el haz, en grados.")]
    public float anguloFarol = 55f;
    [Tooltip("Donde esta el farolito en el dibujo (relativo, mirando a la derecha).")]
    public Vector2 posicionFarol = new Vector2(0.203f, 0.9375f);

    AudioSource motor;
    float motorNivel;            // 0 apagado .. 1 a fondo (sube y baja suave)
    bool motorPrendido, encendiendo;
    Light2D brillo, haz;
    float farolNivel;

    void CrearMotor()
    {
        var clip = Sonidos.O(motorSound, "taladro_motor");
        if (clip == null) return;
        motor = gameObject.AddComponent<AudioSource>();
        motor.clip = clip;
        motor.loop = true;
        motor.playOnAwake = false;
        motor.spatialBlend = 0f;   // el volumen por distancia lo calcula el script
        motor.volume = 0f;
    }

    void CrearFarol()
    {
        if (!farol) return;
        Vector3 donde = transform.TransformPoint(new Vector2(posicionFarol.x * mira, posicionFarol.y));
        // el foquito en si y el haz para adelante
        brillo = Luces.Punto(transform, donde, colorFarol, 0f, 1.2f, "Farol");
        haz = Luces.Punto(transform, donde, colorFarol, 0f, largoFarol, "Haz del farol");
        haz.pointLightInnerAngle = anguloFarol * 0.4f;
        haz.pointLightOuterAngle = anguloFarol;
        haz.transform.rotation = Quaternion.Euler(0f, 0f, mira > 0 ? -95f : 95f);   // apunta para adelante, un toque para abajo
        brillo.enabled = haz.enabled = false;
    }

    // se llama en cada Update
    void ActualizarMotor()
    {
        float dt = Time.deltaTime;

        if (motor != null)
        {
            // fuerte andando para adelante, un poco menos marcha atras, despacito parado
            float objetivo = !motorPrendido ? 0f : moviendo ? (sentidoAnim > 0 ? 1f : 0.75f) : 0.4f;
            float tono = !moviendo ? 0.75f : (0.8f + 0.3f * animVel) * (sentidoAnim > 0 ? 1f : 0.9f);
            motorNivel = Mathf.MoveTowards(motorNivel, objetivo, dt * 2f);
            motor.pitch = Mathf.Lerp(motor.pitch, tono, dt * 4f);

            float general = AudioManager.Instance != null ? AudioManager.Instance.sfxVolume : 1f;
            float vol = volumenMotor * motorNivel * general * Sonidos.Volumen(transform.position, alcanceMotor);
            if (Time.timeScale <= 0f) vol = 0f;   // juego en pausa: no sigue sonando
            motor.volume = vol;
            if (vol > 0.001f && !motor.isPlaying) motor.Play();   // despues sigue en loop (en 0 no se oye)
        }

        if (haz != null)
        {
            farolNivel = Mathf.MoveTowards(farolNivel, motorPrendido ? 1f : 0f, dt * 3f);
            float k = farolNivel;
            if (encendiendo) k *= Random.value < 0.35f ? 0.15f : 1f;   // titila mientras arranca
            bool algo = k > 0.001f;
            brillo.enabled = haz.enabled = algo;
            brillo.intensity = intensidadFarol * 0.8f * k;
            haz.intensity = intensidadFarol * k;
        }
    }
}
