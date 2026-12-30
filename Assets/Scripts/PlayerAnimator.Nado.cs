using UnityEngine;

// Parte de PlayerAnimator: ABAJO DEL AGUA. Nadando da brazadas y patea; quieto flota moviendo los brazos; y tira la red
// tomando envion, sin pararse. Los dibujos salen de Resources/Dibujos (obby_nada, obby_flota, obby_tira_red): no hay que
// ponerlos en ningun nivel. Si faltan, usa los de siempre (swim y attack).
public partial class PlayerAnimator
{
    static SpriteAnim s_nada, s_flota, s_tiraRed;

    static SpriteAnim DelAgua(ref SpriteAnim a, string cual, int cuantos, float fps, float[] tiempos = null)
    {
        if (a != null && a.frames[0] != null) return a;
        var c = new Sprite[cuantos];
        for (int i = 0; i < cuantos; i++) c[i] = Resources.Load<Sprite>("Dibujos/obby_" + cual + "_" + i.ToString("00"));
        return a = new SpriteAnim { frames = c, fps = fps, tiempos = tiempos };
    }

    // segundos de cada cuadro al tirar la red: sale de la mano en el quinto
    static readonly float[] TiemposRed = { 0.045f, 0.055f, 0.055f, 0.035f, 0.09f, 0.09f, 0.08f, 0.07f };

    /// <summary>Segundos desde que aprieta hasta que la red sale de la mano.</summary>
    public const float DemoraRed = 0.19f;

    void AnimarNado()
    {
        idleTimer = 0f;
        bool avanza = player.IsDashing || player.DireccionNado.sqrMagnitude > 0.05f;
        if (LlevaRed && AnimarConRed(avanza)) return;   // con un enemigo en la bolsa (ver PlayerAnimator.Red)
        var a = avanza ? DelAgua(ref s_nada, "nada", 10, 13f) : DelAgua(ref s_flota, "flota", 8, 6.5f);
        if (a.frames[0] == null) SwitchLoop(swim, State.Swim);
        else SwitchLoop(a, avanza ? State.Swim : State.Float);
    }

    /// <summary>Tira la red de pesca, nadando.</summary>
    public void PlayTirarRed()
    {
        var a = DelAgua(ref s_tiraRed, "tira_red", 8, 14f, TiemposRed);
        if (a.frames[0] == null) PlayAttack();
        else UnaVez(a, State.Attack);
    }
}
