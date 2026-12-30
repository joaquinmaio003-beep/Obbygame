using UnityEngine;

// Parte de PlayerAnimator: LLEVAR LA RED CON UN ENEMIGO ADENTRO (abajo del agua). La agarra del nudo con una mano y nada
// con la otra; quieto le cuelga; para tirarla la revolea. La bolsa es otro objeto (ver RedDePesca.Agarre), que va pegado a
// la mano de cada cuadro. Los dibujos salen de Resources/Dibujos: obby_lleva_red, obby_sostiene_red y obby_lanza_red.
public partial class PlayerAnimator
{
    static SpriteAnim s_llevaRed, s_sostieneRed, s_lanzaRed;

    // segundos de cada cuadro al tirarla: la suelta en el quinto
    static readonly float[] TiemposLanzar = { 0.05f, 0.06f, 0.05f, 0.045f, 0.09f, 0.09f, 0.08f };

    /// <summary>Segundos desde que aprieta hasta que la bolsa sale de la mano.</summary>
    public const float DemoraLanzar = 0.22f;

    // Donde esta la mano que agarra el nudo en cada cuadro, desde el centro del dibujo.
    static readonly Vector2[] ManoLleva = {
        new Vector2(-0.540f, -0.046f), new Vector2(-0.534f, -0.063f), new Vector2(-0.571f, -0.048f), new Vector2(-0.616f, -0.039f),
        new Vector2(-0.634f, -0.007f), new Vector2(-0.648f, -0.017f), new Vector2(-0.653f, 0.000f), new Vector2(-0.617f, -0.015f),
        new Vector2(-0.571f, -0.024f), new Vector2(-0.554f, -0.055f) };
    static readonly Vector2[] ManoSostiene = {
        new Vector2(-0.175f, -0.406f), new Vector2(-0.166f, -0.451f), new Vector2(-0.170f, -0.456f), new Vector2(-0.184f, -0.451f),
        new Vector2(-0.200f, -0.406f), new Vector2(-0.209f, -0.362f), new Vector2(-0.205f, -0.356f), new Vector2(-0.191f, -0.362f) };
    static readonly Vector2[] ManoLanza = {
        new Vector2(-0.672f, -0.078f), new Vector2(-0.734f, -0.297f), new Vector2(-0.484f, -0.484f), new Vector2(-0.047f, -0.422f),
        new Vector2(0.266f, -0.141f), new Vector2(0.266f, -0.109f), new Vector2(0.078f, -0.266f) };

    /// <summary>Lleva la red con un enemigo adentro.</summary>
    public bool LlevaRed { get; set; }

    /// <summary>Donde tiene la mano con la que agarra el nudo de la red.</summary>
    public Vector3 ManoDeLaRed
    {
        get
        {
            var tabla = current != null && current == s_lanzaRed ? ManoLanza
                      : current != null && current == s_sostieneRed ? ManoSostiene : ManoLleva;
            return visual.TransformPoint(tabla[Mathf.Clamp(frame, 0, tabla.Length - 1)]);
        }
    }

    // false = faltan los dibujos: nada como siempre
    bool AnimarConRed(bool avanza)
    {
        var a = avanza ? DelAgua(ref s_llevaRed, "lleva_red", 10, 11f) : DelAgua(ref s_sostieneRed, "sostiene_red", 8, 6.5f);
        if (a.frames[0] == null) return false;
        SwitchLoop(a, avanza ? State.NetSwim : State.NetStill);
        return true;
    }

    /// <summary>Revolea la red con el enemigo y la suelta para adelante.</summary>
    public void PlayLanzarRed()
    {
        var a = DelAgua(ref s_lanzaRed, "lanza_red", 7, 14f, TiemposLanzar);
        if (a.frames[0] != null) UnaVez(a, State.Attack);
    }
}
