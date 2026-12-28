using UnityEngine;

// Parte de PlayerAnimator: LO QUE LLEVA ARRIBA DE LA CABEZA. Las valijas del tren y la roca grande de LEBOSS, cada una con sus
// dibujos: la agarra, la sostiene, corre con ella y la tira tomando envion (la roca ademas la tironea cuando esta clavada).
// En cada cuadro esta anotado donde va el objeto, asi va pegado a las manos.
// Los dibujos salen de Resources/Dibujos (obby_valija_*, obby_roca_*): no hay que ponerlos en ningun nivel.
public partial class PlayerAnimator
{
    // Una animacion y, para cada cuadro, donde esta la BASE del objeto (en pixeles del dibujo de Obby, 64 x 64, desde arriba a
    // la izquierda) y cuantos grados esta girado (z).
    class Gesto { public SpriteAnim anim; public Vector3[] objeto; }

    class Carga
    {
        public Gesto tironea, agarra, quieto, corre, tira;
        public float demora;      // segundos desde que aprieta hasta que sale de las manos
        public bool lista;
    }

    static Carga valija, roca;
    Carga carga;                  // lo que lleva (o esta agarrando, o tirando)

    static Carga Valija_ => valija != null && valija.lista ? valija : valija = new Carga
    {
        agarra = Cargar("valija_agarra", 18f, new(50, 47), new(49, 47), new(44, 40), new(41, 30), new(33, 16), new(32, 24)),
        quieto = Cargar("valija_quieto", 5f, new(32, 21), new(32, 21), new(32, 22), new(32, 22)),
        corre = Cargar("valija_corre", 16f, new(33, 19), new(33, 20), new(33, 22), new(33, 21), new(33, 19), new(33, 20), new(33, 22), new(33, 21)),
        tira = Cargar("valija_tira", 18f, new(25, 19), new(18, 22), new(47, 24), Nada, Nada, Nada),
        demora = 2f / 18f,
        lista = s_estan
    };

    static Carga Roca_ => roca != null && roca.lista ? roca : roca = new Carga
    {
        tironea = Cargar("roca_tironea", 11f, Nada, Nada, Nada, Nada, Nada, Nada),
        agarra = Cargar("roca_levanta", 14f, new(50, 46), new(47, 42), new(43, 35, -6), new(38, 23, -10), new(32, 15, 4), new(32, 24, -4), new(32, 21)),
        quieto = Cargar("roca_quieto", 7f, new(32, 21, 2), new(32, 22, 2), new(32, 22, -2), new(32, 21, -2)),
        corre = Cargar("roca_corre", 13f, new(32, 19, 4), new(32, 20, 4), new(32, 22, 4), new(32, 21, 4), new(32, 19, -4), new(32, 20, -4), new(32, 22, -4), new(32, 21, -4)),
        tira = Cargar("roca_tira", 18f, new(31, 25), new(23, 23, 14), new(37, 14), new(50, 21, -10), Nada, Nada, Nada),
        demora = 3f / 18f,
        lista = s_estan
    };

    static readonly Vector3 Nada = Vector3.zero;
    static bool s_estan;

    static Gesto Cargar(string cual, float fps, params Vector3[] objeto)
    {
        var c = new Sprite[objeto.Length];
        for (int i = 0; i < c.Length; i++) c[i] = Resources.Load<Sprite>("Dibujos/obby_" + cual + "_0" + i);
        s_estan = c[0] != null;
        return new Gesto { anim = new SpriteAnim { frames = c, fps = fps }, objeto = objeto };
    }

    /// <summary>La agarra del piso y se la sube a la cabeza (despues pasa solo a llevarla).</summary>
    public void PlayAgarrar(ICargable que)
    {
        carga = que is Valija ? Valija_ : Roca_;
        if (!carga.lista) { carga = null; PlayLift(); return; }
        UnaVez(carga.agarra.anim, State.Lift);
    }

    /// <summary>Toma envion y la tira.</summary>
    public void PlayTirarCarga()
    {
        if (carga == null) { PlayAttack(); return; }
        UnaVez(carga.tira.anim, State.Attack);
    }

    void UnaVez(SpriteAnim a, State s)
    {
        if (isDead) return;
        isWaving = false;
        oneShotPlaying = true;
        Play(a, s, false);
    }

    /// <summary>Segundos desde que se aprieta el boton hasta que lo que lleva sale de las manos.</summary>
    public float DemoraAlTirar => carga != null ? carga.demora : 0f;

    // Corriendo la lleva a los saltitos; quieto o en el aire la sostiene. false = no lleva nada (o no tiene estos dibujos).
    bool LlevarCarga()
    {
        if (Pulling && Roca_.lista)   // tironeando la roca clavada
        {
            idleTimer = 0f;
            SwitchLoop(roca.tironea.anim, State.Lift);
            return true;
        }
        if (carga == null || !LlevaRoca || InWater) return false;
        idleTimer = 0f;
        bool corre = player.IsGrounded && (Mathf.Abs(player.Velocity.x) > walkThreshold || player.IsDashing);
        if (corre) SwitchLoop(carga.corre.anim, State.Carry);
        else SwitchLoop(carga.quieto.anim, State.CarryStill);
        return true;
    }

    /// <summary>Donde va el centro de lo que lleva, y girado cuanto, segun el dibujo de ahora. medioAlto = la mitad de su alto.
    /// false = Obby no esta en ninguno de estos dibujos.</summary>
    public bool LugarDeCarga(float medioAlto, out Vector3 donde, out float giro)
    {
        donde = default;
        giro = 0f;
        if (carga == null || visual == null || current == null) return false;
        Gesto g = current == carga.agarra.anim ? carga.agarra : current == carga.quieto.anim ? carga.quieto
                : current == carga.corre.anim ? carga.corre : current == carga.tira.anim ? carga.tira : null;
        if (g == null) return false;
        Vector3 p = g.objeto[Mathf.Clamp(frame, 0, g.objeto.Length - 1)];
        if (p == Nada) return false;   // ya la solto
        donde = visual.TransformPoint(new Vector3((p.x - 32f) / 32f, (32f - p.y) / 32f, 0f)) + Vector3.up * medioAlto;
        giro = p.z * Mathf.Sign(visual.lossyScale.x);
        return true;
    }
}
