using System.Collections;
using UnityEngine;

/// <summary>
/// EL COMIENZO DEL JUEGO (nivel 1). Obby baja de a poquito en paracaidas, de frente a la camara. La camara lo mira un
/// ratito y se va al costado: un soldado esta revisando la baliza, la levanta, ve a Obby, pega un salto del susto y sale
/// corriendo con ella. Despues vuelve a Obby, que termina de caer; la tela se desinfla, se deshace en pixeles y arranca
/// el jugador.
///
/// Obby aterriza donde este puesto el Player en la escena. Este objeto va donde esta parado el soldado.
/// Se ve cada vez que se entra al nivel; si se perdieron todas las vidas y el nivel arranca de nuevo, no se repite.
/// </summary>
[DefaultExecutionOrder(60)]   // despues de que Obby se apoye en el piso: de ahi sale donde aterriza
public class LlegaEnParacaidas : MonoBehaviour
{
    [Header("Obby")]
    [Tooltip("Colgado del paracaidas, de frente.")]
    public Sprite[] obbyCae;
    [Tooltip("La tela y las cuerdas: un cuadro por cada uno de los de Obby.")]
    public Sprite[] tela;
    [Tooltip("La tela cuando se desinfla en el piso.")]
    public Sprite[] telaCae;
    [Tooltip("Desde cuantas unidades arriba del piso viene.")]
    public float altura = 12.5f;
    [Tooltip("Unidades por segundo.")]
    public float velocidad = 1.9f;
    [Tooltip("Cuanto se hamaca para los costados.")]
    public float hamaca = 0.25f;
    [Tooltip("A que altura del piso esta Obby cuando la camara vuelve con el.")]
    public float alturaAlVolver = 5f;

    [Header("El soldado de la baliza")]
    public ActorSoldado soldado;
    [Tooltip("Mira la baliza, la toca y se rasca la pera.")]
    public Sprite[] revisa;
    [Tooltip("Parado con la baliza en la cabeza. El ultimo: mira para arriba.")]
    public Sprite[] lleva;
    [Tooltip("El susto con la baliza encima. Los ultimos 2 son el temblor.")]
    public Sprite[] sustoConBaliza;
    [Tooltip("Hasta donde corre (X). Tiene que quedar fuera de la pantalla.")]
    public float correHastaX = 21.4f;
    public float velocidadHuida = 10f;

    [Header("Camara")]
    [Tooltip("Segundos que tarda en ir hasta el soldado, y en volver.")]
    public float paneo = 1.3f;

    const float CuadrosPorSegundo = 8f;

    PlayerController2D obby;
    PlayerAnimator anim;
    Rigidbody2D rb;
    CameraFollow2D camara;
    SpriteRenderer paracaidas;
    ActorSoldado actor;
    Transform mira;          // lo que mira la camara
    Vector3 suelo;           // donde aterriza
    float alto, baja, tiempo;
    bool cayendo, siguiendo, andando;

    IEnumerator Start()
    {
        obby = PlayerController2D.Actual;
        camara = CameraFollow2D.Principal;
        if (obby == null || camara == null || soldado == null || Vacio(obbyCae) || Vacio(telaCae) || Vacio(revisa) || Vacio(lleva)
            || Vacio(sustoConBaliza) || tela == null || tela.Length != obbyCae.Length)
        {
            Debug.LogWarning("LlegaEnParacaidas: falta asignar algo.", this);
            yield break;
        }
        var vidas = obby.GetComponent<PlayerRespawn>();
        if (vidas != null && vidas.VieneDeMorir) yield break;

        Preparar();

        // 1) Obby bajando
        while (alto > altura * 0.6f) yield return null;

        // 2) la camara se va con el soldado; mientras, Obby casi no baja
        siguiendo = false;
        baja = 0.2f;
        camara.Acercar();
        Vector3 alSoldado = actor.transform.position + new Vector3(0.2f, -0.4f, 0f);
        yield return Paneo(() => alSoldado);
        yield return ElSoldado();

        // 3) vuelve con Obby, que termina de caer
        alto = Mathf.Min(alto, alturaAlVolver);
        baja = velocidad;
        camara.SoltarZoom();
        yield return Paneo(() => new Vector3(suelo.x, suelo.y + alto, 0f));
        siguiendo = true;
        if (actor != null) Destroy(actor.gameObject);
        while (cayendo) yield return null;

        // 4) en el piso: la tela se desinfla atras de el y ya se puede jugar
        StartCoroutine(Desinflar());
        yield return new WaitForSeconds(0.4f);
        Soltar();
    }

    static bool Vacio(Sprite[] s) => s == null || s.Length == 0;

    void Preparar()
    {
        andando = true;
        anim = obby.GetComponent<PlayerAnimator>();
        rb = obby.GetComponent<Rigidbody2D>();
        suelo = obby.transform.position;
        obby.BloquearControl(this, true);
        obby.MirarHacia(1);
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;   // lo baja la cinematica; en el aire nada lo toca

        paracaidas = new GameObject("Paracaidas").AddComponent<SpriteRenderer>();
        paracaidas.sharedMaterial = anim.Dibujo.sharedMaterial;
        paracaidas.sortingLayerID = anim.Dibujo.sortingLayerID;
        paracaidas.sortingOrder = anim.Dibujo.sortingOrder - 1;

        actor = Instantiate(soldado, transform.position, Quaternion.identity);
        actor.Apoyar();
        actor.Mirar(1);
        actor.PlantarBaliza(1);
        actor.Repetir(actor.quieto, 5f);

        mira = new GameObject("Mira la camara").transform;
        alto = altura;
        baja = velocidad;
        cayendo = siguiendo = true;
        Bajar(0f);
        camara.Enfocar(mira, true);
        camara.SnapToTarget();
    }

    void Update() { if (cayendo) Bajar(Time.deltaTime); }

    void Bajar(float dt)
    {
        tiempo += dt;
        alto -= baja * dt;
        rb.linearVelocity = Vector2.zero;   // que la gravedad no se le junte (la camara creeria que cae a fondo)
        if (alto <= 0.12f) { Aterrizar(); return; }

        float vuelta = tiempo * CuadrosPorSegundo / obbyCae.Length;
        int c = (int)(tiempo * CuadrosPorSegundo) % obbyCae.Length;
        anim.Pose = obbyCae[c];
        paracaidas.sprite = tela[c];
        // cerca del piso se hamaca menos: cae justo en su lugar
        float x = -Mathf.Sin(vuelta * 2f * Mathf.PI) * hamaca * Mathf.Clamp01(alto / 2f);
        obby.transform.position = suelo + new Vector3(x, alto, 0f);
        paracaidas.transform.position = obby.transform.position;
        if (siguiendo) mira.position = new Vector3(suelo.x, suelo.y + alto, 0f);   // sin la hamaca: la camara no marea
    }

    void Aterrizar()
    {
        cayendo = false;
        anim.Pose = null;
        Vector3 p = suelo + Vector3.up * 0.12f;
        obby.transform.position = p;
        rb.simulated = true;
        rb.position = p;
        rb.linearVelocity = Vector2.down * 7f;   // el ultimo pasito lo da la fisica: se aplasta, polvo y ruido como siempre
        Physics2D.SyncTransforms();
        if (mira != null) mira.position = suelo;
        if (paracaidas != null) paracaidas.transform.position = suelo;
    }

    IEnumerator Desinflar()
    {
        for (int i = 0; i < telaCae.Length; i++)
        {
            paracaidas.sprite = telaCae[i];
            yield return new WaitForSeconds(0.09f);
        }
        yield return new WaitForSeconds(0.5f);
        EnemigoFX.Pixelar(paracaidas, null, 0.6f);
        Destroy(paracaidas.gameObject);
    }

    // ---- el soldado ----

    IEnumerator ElSoldado()
    {
        // la mira de cerca, la toca (se bambolea), y se queda pensando
        yield return Cuadro(revisa[0], 0.3f);
        yield return Cuadro(revisa[1], 0.3f);
        for (int i = 0; i < 2; i++)
        {
            actor.BambolearBaliza();
            Sonidos.PlayEn(null, "piedrita_rebota", actor.transform.position, Sonidos.EnPantalla, 0.6f);
            yield return Cuadro(revisa[2], 0.16f);
            yield return Cuadro(revisa[3], 0.18f);
        }
        yield return Cuadro(revisa[4], 0.4f);
        yield return Cuadro(revisa[5], 0.35f);
        yield return Cuadro(revisa[6], 0.12f);
        yield return Cuadro(revisa[5], 0.3f);
        yield return Cuadro(revisa[7], 0.2f);

        // se la lleva a la cabeza, contento
        yield return actor.Agarrar(11f);
        yield return Cuadro(lleva[1], 0.14f);
        yield return Cuadro(lleva[0], 0.14f);
        yield return Cuadro(lleva[2], 0.3f);
        yield return Cuadro(lleva[0], 0.2f);

        // se da vuelta y ve algo en el cielo: Obby
        actor.Mirar(-1);
        yield return Cuadro(lleva[0], 0.3f);
        yield return Cuadro(lleva[lleva.Length - 1], 0.45f);
        var signo = actor.Signo(0.7f);
        Sonidos.Play(null, "enemigo_alerta");
        int salto = sustoConBaliza.Length - 2;
        for (int i = 0; i < salto; i++) yield return Cuadro(sustoConBaliza[i], i < 2 ? 0.12f : 0.09f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            actor.Clavar(sustoConBaliza[salto + (int)(t * 18f) % 2]);
            yield return null;
        }
        if (signo != null) Destroy(signo);

        // y raja para el otro lado
        Sonidos.Play(null, "enemigo_susto");
        actor.StartCoroutine(actor.Correr(correHastaX, velocidadHuida));
        yield return new WaitForSeconds(0.8f);
    }

    WaitForSeconds Cuadro(Sprite s, float segundos)
    {
        actor.Clavar(s);
        return new WaitForSeconds(segundos);
    }

    // ---- camara ----

    IEnumerator Paneo(System.Func<Vector3> hasta)
    {
        Vector3 desde = mira.position;
        for (float t = 0f; t < paneo; t += Time.deltaTime)
        {
            mira.position = Vector3.Lerp(desde, hasta(), Mathf.SmoothStep(0f, 1f, t / paneo));
            yield return null;
        }
        mira.position = hasta();
    }

    void Soltar()
    {
        if (!andando) return;
        andando = false;
        if (camara != null) { camara.SoltarFoco(); camara.SoltarZoom(); }
        if (mira != null) Destroy(mira.gameObject);
        if (obby != null) obby.BloquearControl(this, false);
    }

    void OnDisable()
    {
        if (andando && cayendo && obby != null) Aterrizar();   // lo apagaron en el medio: que no quede colgado
        Soltar();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(transform.position, new Vector3(correHastaX, transform.position.y, 0f));
        Gizmos.DrawWireSphere(transform.position, 0.4f);
    }
}
