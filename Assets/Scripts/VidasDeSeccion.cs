using UnityEngine;

/// <summary>
/// Vidas ESCONDIDAS de cada seccion del juego (no se muestran nunca).
/// Obby tiene sus 3 vidas de siempre en cada nivel. Aparte, cada seccion (bosque, cueva, tren, agua)
/// aguanta 13 muertes completas: cada vez que pierde las 3 vidas se gasta una. Al gastar las 13 es
/// GAME OVER y vuelve al primer nivel de esa seccion. Al pasar a otra seccion arranca de nuevo con 13.
/// No va en ningun objeto: lo usa PlayerRespawn cuando Obby se muere.
/// </summary>
public static class VidasDeSeccion
{
    const int Total = 13;

    // El primer nivel de cada seccion: bosque 1 a 4, cueva 5 a 7, tren 8 y 9, agua 10 en adelante.
    static readonly int[] Primeros = { 1, 5, 8, 10 };

    static int seccion;   // primer nivel de la seccion que se viene contando (0 = ninguna)
    static int quedan;

    // cada vez que se abre el juego (o se le da Play) empieza de cero
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Empezar() { seccion = 0; quedan = Total; }

    /// <summary>
    /// Obby perdio las 3 vidas en 'escena'. Devuelve el nivel donde tiene que volver a empezar si
    /// ya gasto todas las de la seccion, o null si todavia le quedan (sigue todo como siempre).
    /// </summary>
    public static string GastarUna(string escena)
    {
        if (!escena.StartsWith("Nivel") || !int.TryParse(escena.Substring(5), out int nivel)) return null;

        int primero = Primeros[0];
        foreach (int p in Primeros)
            if (nivel >= p) primero = p;

        if (primero != seccion) { seccion = primero; quedan = Total; }   // seccion nueva

        quedan--;
        if (quedan > 0) return null;
        quedan = Total;
        return "Nivel" + primero;
    }
}
