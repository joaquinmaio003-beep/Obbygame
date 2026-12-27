using UnityEngine;

// Parte de EnemigoBase: lo que hace cuando esta QUIETO. Patrullando frena cada tanto y se pone a
// hacer algo (lustrar el arma, secarse la transpiracion, descansar...); el que no camina lo hace
// todo el tiempo. Apenas ve a Obby, lo aturden o lo empuja la roca, lo corta.
public abstract partial class EnemigoBase
{
    [Header("Cuando esta quieto")]
    [Tooltip("Lo que hace cuando frena a descansar: elige una al azar. Vacio = no frena, patrulla sin parar.")]
    public Anim[] descansos;
    [Tooltip("Segundos que camina entre un descanso y el otro (al azar entre los dos numeros).")]
    public Vector2 caminaEntreDescansos = new Vector2(4f, 8f);
    [Tooltip("Segundos que dura cada descanso (al azar entre los dos numeros).")]
    public Vector2 duraDescanso = new Vector2(3f, 5f);
    [Tooltip("Cuando lo empuja la roca grande. Vacio = patalea en el lugar mirando para todos lados.")]
    public Anim miedo;

    Anim descansando;              // lo que esta haciendo ahora (null = nada)
    float descansoHasta;
    float proximoDescanso = -1f;   // -1 = todavia no sorteo cuando le toca

    protected static bool Tiene(Anim a) { return a != null && a.frames != null && a.frames.Length > 0; }

    /// <summary>La animacion para mostrar parado: el descanso que le toco, o el idle de siempre.</summary>
    protected Anim AnimQuieto => descansando != null ? descansando : idle;

    /// <summary>Patrullando: devuelve true mientras esta frenado descansando.</summary>
    protected bool Descansar()
    {
        if (descansos == null || descansos.Length == 0) return false;
        if (descansando != null && Time.time < descansoHasta) return true;
        descansando = null;

        // recien arranca a caminar: sortea cuando frena
        if (proximoDescanso < 0f) proximoDescanso = Time.time + Random.Range(caminaEntreDescansos.x, caminaEntreDescansos.y);
        if (Time.time < proximoDescanso) return false;

        proximoDescanso = -1f;
        descansoHasta = Time.time + Random.Range(duraDescanso.x, duraDescanso.y);
        SortearDescanso();
        return descansando != null;
    }

    /// <summary>El que no camina nunca: hace lo suyo todo el tiempo.</summary>
    protected void DescansoFijo()
    {
        if (descansando == null) SortearDescanso();
    }

    /// <summary>Paso algo (vio a Obby, lo aturdieron, lo empujan): deja lo que estaba haciendo.</summary>
    protected void CortarDescanso()
    {
        descansando = null;
        proximoDescanso = -1f;
    }

    void SortearDescanso()
    {
        if (descansos == null || descansos.Length == 0) return;
        var a = descansos[Random.Range(0, descansos.Length)];
        descansando = Tiene(a) ? a : null;
    }
}
