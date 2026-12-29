using UnityEngine;

// Parte de EnemigoBase: las ENTRADAS del techo del tren (Nivel 9).
// - Treparse: asoma las manos por el borde de atras del vagon, espia, se levanta y desenvaina.
// - Tirarse de la navecita: se agacha, salta, cae con el arma en alto y aterriza agachado.
// Mientras entra no pelea. El que no tiene estos dibujos entra como siempre.
public abstract partial class EnemigoBase
{
    [Header("Entradas (techo del tren)")]
    [Tooltip("Se trepa por atras del vagon, una vez. Los pies van a la altura del techo: lo de abajo lo tapa el vagon.")]
    public Anim trepa;
    [Tooltip("Se agacha antes de tirarse de la navecita, una vez.")]
    public Anim agacha;
    [Tooltip("Cayendo de la navecita (en loop).")]
    public Anim cae;
    [Tooltip("Toca el techo y se levanta, una vez.")]
    public Anim aterriza;

    const int CuadroSale = 7, CuadroPisa = 9;   // de trepa: pasa la pierna para este lado del borde, y apoya los pies
    const float EnvionSalto = 6f;               // velocidad para arriba al saltar de la navecita
    const int OrdenCayendo = 7;                 // cae por delante de la navecita

    enum Entrada { Ninguna, Trepa, Cae, Aterriza }
    Entrada entrada;
    float entradaReloj;
    int entradaCuadro, ordenDeSiempre;

    /// <summary>Trepandose, todavia atras del vagon: solo se le ven las manos o la cabeza.</summary>
    public bool Escondido => entrada == Entrada.Trepa && entradaCuadro < CuadroSale;

    /// <summary>Se trepa al techo por atras del vagon, dibujado en 'orden' hasta que pasa la pierna. False = no tiene el dibujo.</summary>
    public bool Treparse(float techo, int orden)
    {
        if (!Tiene(trepa)) return false;
        FacePlayer();
        ApoyarEn(techo);
        EmpezarEntrada(Entrada.Trepa, trepa);
        sr.sortingOrder = orden;
        return true;
    }

    /// <summary>Parado en la navecita, por tirarse: k va de 0 a 1.</summary>
    public void Agacharse(float k)
    {
        if (!Tiene(agacha) || isStunned || isRecovering) return;
        FacePlayer();
        sr.sprite = agacha.frames[Mathf.Clamp((int)(k * agacha.frames.Length), 0, agacha.frames.Length - 1)];
    }

    /// <summary>Salta de la navecita al techo. False = no tiene el dibujo, o esta aturdido.</summary>
    public bool TirarseAlTecho()
    {
        if (!Tiene(cae) || isStunned || isRecovering) return false;
        FacePlayer();
        EmpezarEntrada(Entrada.Cae, cae);
        enElAire = true;
        fallVel = -EnvionSalto;
        return true;
    }

    void EmpezarEntrada(Entrada cual, Anim a)
    {
        if (entrada == Entrada.Ninguna) ordenDeSiempre = sr.sortingOrder;
        entrada = cual;
        entradaReloj = 0f;
        entradaCuadro = 0;
        SetAnim(a);
    }

    /// <summary>La termino, o se la cortaron (piedrazo, cartel, navecita): vuelve a su orden de dibujo.</summary>
    protected void CortarEntrada()
    {
        if (entrada == Entrada.Ninguna) return;
        entrada = Entrada.Ninguna;
        sr.sortingOrder = ordenDeSiempre;
    }

    /// <summary>Va al principio del Update: true = esta entrando, no hace nada mas.</summary>
    protected bool EntrandoUpdate()
    {
        if (entrada == Entrada.Ninguna) return false;
        entradaReloj += Time.deltaTime;
        if (entrada == Entrada.Cae)
        {
            if (fallVel >= 0f) sr.sortingOrder = OrdenCayendo;   // arriba de todo del salto pasa por delante de la navecita
            if (enElAire) { Advance(); return true; }
            sr.sortingOrder = ordenDeSiempre;
            Pisar();
            if (Tiene(aterriza)) EmpezarEntrada(Entrada.Aterriza, aterriza);
            else { CortarEntrada(); return false; }
        }

        Anim a = entrada == Entrada.Trepa ? trepa : aterriza;
        int i = (int)(entradaReloj * Mathf.Max(1f, a.fps));
        if (entrada == Entrada.Trepa)
        {
            if (entradaCuadro < CuadroSale && i >= CuadroSale) sr.sortingOrder = ordenDeSiempre;
            if (entradaCuadro < CuadroPisa && i >= CuadroPisa) Pisar();
        }
        entradaCuadro = i;
        if (i >= a.frames.Length) { CortarEntrada(); return false; }
        sr.sprite = a.frames[i];
        return true;
    }

    /// <summary>Va al principio del FixedUpdate: true = esta entrando, no camina.</summary>
    protected bool EntrandoFijo()
    {
        if (entrada == Entrada.Ninguna) return false;
        if (entrada != Entrada.Trepa) SnapToGround();
        rb.linearVelocity = Vector2.zero;
        return true;
    }

    // Polvito y golpe al apoyar los pies.
    void Pisar()
    {
        EnemigoFX.Polvo(col.bounds, sr, 4);
        Sonidos.PlayEn(null, "enemigo_cae", transform.position, Sonidos.EnPantalla, 0.6f);
    }
}
