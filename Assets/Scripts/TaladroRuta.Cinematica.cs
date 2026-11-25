using System.Collections;
using UnityEngine;

// Parte de TaladroRuta: la CINEMATICA DE ARRANQUE. Cuando se activa, Obby queda quieto, la camara
// va a mostrar el taladro, se enciende (tiembla, las ruedas arrancan despacio y van tomando
// velocidad, cae polvo del techo), sale andando y la camara vuelve a Obby para que corra.
// Pasa una sola vez: si Obby vuelve al checkpoint, el taladro arranca de una.
public partial class TaladroRuta
{
    [Header("Cinematica de arranque")]
    [Tooltip("Antes de salir, la camara lo muestra encendiendose (Obby queda quieto). Una sola vez.")]
    public bool cinematica = false;
    [Tooltip("Segundos que tarda la camara en llegar al taladro.")]
    public float verAntes = 0.8f;
    [Tooltip("Segundos que tarda en encenderse (tiembla y las ruedas toman velocidad).")]
    public float encendido = 1.6f;
    [Tooltip("Segundos que la camara lo sigue ya andando, antes de volver a Obby.")]
    public float verArrancar = 0.8f;
    [Tooltip("Sonido al encenderse. Vacio = el de fabrica.")]
    public AudioClip arranqueSound;

    bool cinematicaVista, bloqueeControl;
    Transform foco;
    CameraFollow2D cam;

    // la camara mira la punta, que es lo primero que asoma
    void CrearFoco()
    {
        foco = new GameObject("Foco de la camara").transform;
        Vector3 donde = transform.position;
        if (puntaLocal != null && puntaLocal.Length > 0) { ActualizarPunta(); donde = CajaPunta().center; }
        foco.position = new Vector3(donde.x, donde.y, transform.position.z);
        foco.SetParent(transform, true);
    }

    IEnumerator Encender()
    {
        cinematicaVista = true;
        cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
        Bloquear(true);
        if (cam != null) cam.Enfocar(foco);
        yield return new WaitForSeconds(verAntes);

        // se enciende: tiembla cada vez mas y las ruedas arrancan despacio
        Sonidos.PlayEn(arranqueSound, "taladro_fuego", foco.position, Sonidos.EnPantalla);
        motorPrendido = true; encendiendo = true;   // arranca el motor y titila el farol
        Vector2 parado = rb.position;
        moviendo = true; sentidoAnim = 1;
        float proximoPolvo = 0f;
        for (float t = 0f; t < encendido; t += Time.fixedDeltaTime)
        {
            float k = t / encendido;
            animVel = k;
            rb.position = parado + Random.insideUnitCircle * 0.06f * k;
            if (t >= proximoPolvo)
            {
                proximoPolvo = t + 0.35f;
                PolvoDelTecho.Sacudir(foco.position, 3f, 3, rb);
                if (cam != null) cam.Shake(0.2f, 0.05f + 0.1f * k);
            }
            yield return s_pasoFisica;
        }
        rb.position = parado;
        animVel = 1f;
        encendiendo = false;
        if (cam != null) cam.Shake(0.35f, 0.2f);

        // ya sale andando: la camara lo sigue un toque y despues vuelve a Obby
        StartCoroutine(VolverAObby());
    }

    IEnumerator VolverAObby()
    {
        yield return new WaitForSeconds(verArrancar);
        if (cam != null) cam.SoltarFoco();
        yield return new WaitForSeconds(0.4f);
        Bloquear(false);
    }

    void Bloquear(bool si)
    {
        if (obbyPc == null) return;
        if (si) { obbyPc.ControlBloqueado = true; bloqueeControl = true; }
        else if (bloqueeControl) { obbyPc.ControlBloqueado = false; bloqueeControl = false; }
    }

    // por si se corta en el medio (volver al checkpoint): devuelve todo
    void TerminarCinematica()
    {
        if (cam != null && bloqueeControl) cam.SoltarFoco();
        Bloquear(false);
    }
}
