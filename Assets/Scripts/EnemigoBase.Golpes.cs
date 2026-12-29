using System.Collections;
using UnityEngine;

// Parte de EnemigoBase: quedar ATURDIDO, distinto segun con que le pegan.
// - Piedrita: se le va la cabeza para atras, suelta el arma y queda parado bamboleandose.
// - Valija: le pega de frente, sale volando y queda tirado de espaldas; al final se sienta y se levanta.
// El que no tiene esos dibujos usa el stun de siempre. Dura lo mismo con los dos.
public abstract partial class EnemigoBase
{
    [System.Serializable]
    public class Golpe
    {
        [Tooltip("El golpe, una vez.")]
        public Anim golpe;
        [Tooltip("En loop mientras esta aturdido.")]
        public Anim mareado;
        [Tooltip("Una vez, justo antes de levantarse: avisa que se despierta.")]
        public Anim despierta;
    }

    [Header("Aturdido segun el golpe (vacio = el stun de siempre)")]
    public Golpe conPiedra;
    public Golpe conValija;

    Golpe golpeRecibido;   // con que le acaban de pegar (null = otra cosa)
    Golpe golpeActual;     // con que quedo aturdido
    Anim animAturdido;
    bool esValija;

    /// <summary>La animacion que va mientras esta aturdido.</summary>
    protected Anim AnimStun => animAturdido != null ? animAturdido : stun;

    /// <summary>Le pega una valija: igual que la piedra, pero lo tira al piso.</summary>
    public void HitByValija(Vector2 desde)
    {
        esValija = true;
        HitByRock(desde);
        esValija = false;
    }

    /// <summary>Lo aturde un golpe que vino de ese lado: lo encara, asi cae para atras.</summary>
    protected void StunDeGolpe(Vector2 desde)
    {
        if (muerto || Escondido || !PuedeAturdirse) return;
        Golpe g = esValija && conValija != null && Tiene(conValija.mareado) ? conValija : conPiedra;   // sin dibujo de valija, el de la piedra
        if (isStunned && golpeActual != null && golpeActual == conValija) g = conValija;   // ya esta tirado: sigue tirado
        else if (g != null && Tiene(g.mareado))
        {
            float dx = desde.x - CentroX();
            int hacia = dx >= 0f ? 1 : -1;
            if (Mathf.Abs(dx) > 0.15f && hacia != dir) { dir = hacia; ApplyFacing(); }
        }
        golpeRecibido = g;
        Stun();
        golpeRecibido = null;
    }

    public void Stun() { Stun(defaultStunTime); }

    public void Stun(float duration)
    {
        if (muerto || Escondido || !PuedeAturdirse) return;
        CortarEntrada();
        StopAllCoroutines();
        CortarAtaque();
        StartCoroutine(StunRoutine(duration, golpeRecibido));
    }

    IEnumerator StunRoutine(float duration, Golpe g)
    {
        // 1) aturdido: el golpe, el loop mientras dura, y al final el aviso de que se despierta
        if (g != null && !Tiene(g.mareado)) g = null;
        bool yaTirado = isStunned && g != null && g == conValija && golpeActual == g;
        golpeActual = g;
        isStunned = true;
        isRecovering = false;
        rb.linearVelocity = Vector2.zero;
        if (g == null) { Mostrar(null); yield return new WaitForSeconds(duration); }
        else
        {
            float queda = duration, despertar = Tiene(g.despierta) ? AnimDuration(g.despierta) : 0f;
            if (Tiene(g.golpe) && !yaTirado)
            {
                Mostrar(g.golpe);
                float dura = AnimDuration(g.golpe) - 0.02f;   // un pelito antes, para que no vuelva a empezar
                queda -= dura;
                yield return new WaitForSeconds(dura);
            }
            Mostrar(g.mareado);
            yield return new WaitForSeconds(Mathf.Max(0f, queda - despertar));
            if (despertar > 0f)
            {
                Mostrar(g.despierta);
                yield return new WaitForSeconds(despertar - 0.02f);
            }
        }

        // 2) se levanta (una vez)
        golpeActual = null;
        animAturdido = null;
        isStunned = false;
        isRecovering = true;
        SetAnim(stunRecover);
        yield return new WaitForSeconds(AnimDuration(stunRecover));

        isRecovering = false;
    }

    // La cambia en el momento (null = el stun de siempre).
    void Mostrar(Anim a)
    {
        animAturdido = a;
        SetAnim(AnimStun);
    }

    [ContextMenu("Test Stun")]
    void TestStun() { Stun(); }
}
