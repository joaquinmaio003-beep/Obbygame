using UnityEngine;

/// <summary>
/// Los dibujos de Obby ENREDADO en la red de pesca (carpeta Resources/Dibujos). Los usan el final del tren, cuando
/// cae en el bote, y el comienzo del nivel del agua, cuando se suelta. No va en ningun objeto.
/// </summary>
public static class ObbyEnredado
{
    static Sprite[] forcejea, seSuelta;
    static float avance;   // por que cuadro va: se suma de a poco, asi cambiar la velocidad no lo hace saltar

    /// <summary>Se suelta: junta fuerza, empuja para arriba, la red se le va bajando, se agacha y la levanta.</summary>
    public static Sprite[] SeSuelta => seSuelta ??= Cargar("obby_se_suelta", 9);

    /// <summary>El cuadro de ahora, forcejeando (en loop). Llamalo una vez por cuadro. fps mas alto = mas desesperado.</summary>
    public static Sprite Forcejeando(float fps)
    {
        forcejea ??= Cargar("obby_enredado", 8);
        avance = (avance + Time.deltaTime * fps) % forcejea.Length;
        return forcejea[(int)avance];
    }

    static Sprite[] Cargar(string nombre, int cuantos)
    {
        var s = new Sprite[cuantos];
        for (int i = 0; i < s.Length; i++) s[i] = Resources.Load<Sprite>("Dibujos/" + nombre + "_0" + i);
        return s;
    }
}
