using System.Collections.Generic;
using UnityEngine;

// Parte de PlayerAnimator: las animaciones que salen AL AZAR cuando Obby se queda quieto.
// Los dibujos son Resources/Dibujos/idle_<nombre>_00, _01, ... (para cambiarlos, reemplaza esos
// archivos). Se cargan solas: no hay que arrastrar nada en ningun nivel.
public partial class PlayerAnimator
{
    [Header("Quieto: animaciones al azar")]
    [Tooltip("Al quedarse quieto un rato (Wave After Idle) hace una animacion al azar y sigue en esa hasta que te moves. Destildado: solo saluda, como antes.")]
    public bool idlesAlAzar = true;

    List<SpriteAnim> alAzar;     // el saludo + las que se cargan de Resources
    int ultimaAlAzar = -1;       // para no repetir la misma dos veces seguidas
    bool enIdleAlAzar;           // la de ahora salio al azar (no es el saludo de la meta)

    void CargarIdles()
    {
        alAzar = new List<SpriteAnim>();
        if (wave != null && wave.frames != null && wave.frames.Length > 0) alAzar.Add(wave);

        // el numero es cuanto dura cada cuadro, en segundos
        CargarIdle("piedrita", 0.26f, 0.11f, 0.16f, 0.16f, 0.11f, 0.28f);
        CargarIdle("farol", 0.35f, 0.2f, 0.2f, 0.2f, 0.2f, 0.2f);
        CargarIdle("sentado", 0.35f, 0.35f, 0.35f, 0.35f, 0.35f, 0.35f);
    }

    void CargarIdle(string nombre, params float[] tiempos)
    {
        var cuadros = new Sprite[tiempos.Length];
        for (int i = 0; i < cuadros.Length; i++)
        {
            string ruta = "Dibujos/idle_" + nombre + "_" + i.ToString("00");
            cuadros[i] = Resources.Load<Sprite>(ruta);
            if (cuadros[i] == null) { Debug.LogWarning("PlayerAnimator: falta Resources/" + ruta + "."); return; }
        }
        alAzar.Add(new SpriteAnim { frames = cuadros, tiempos = tiempos });
    }

    // Se quedo quieto un rato: elige una al azar, distinta de la anterior.
    void EmpezarIdleAlAzar()
    {
        if (!idlesAlAzar) { StartWave(); return; }
        if (alAzar == null) CargarIdles();
        if (alAzar.Count == 0) { idleTimer = 0f; return; }

        int i = Random.Range(0, alAzar.Count);
        if (i == ultimaAlAzar) i = (i + 1 + Random.Range(0, alAzar.Count - 1)) % alAzar.Count;
        ultimaAlAzar = i;

        enIdleAlAzar = true;
        isWaving = true;   // se comporta como el saludo: sigue en loop hasta que el jugador hace algo
        idleTimer = 0f;
        Play(alAzar[i], State.Wave, true);
    }

    // Si arranca una cinematica mientras tanto, la corta y vuelve a quedarse parado.
    void CortarIdleEnCinematica()
    {
        if (!isWaving || !enIdleAlAzar || player == null || !player.ControlBloqueado) return;
        enIdleAlAzar = false;
        isWaving = false;
        idleTimer = 0f;
    }

    static float DuracionCuadro(SpriteAnim anim, int cuadro)
    {
        return anim.tiempos != null && cuadro < anim.tiempos.Length
            ? anim.tiempos[cuadro]
            : 1f / Mathf.Max(1f, anim.fps);
    }
}
