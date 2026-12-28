using System.Collections;
using UnityEngine;

// Parte de CinematicaTren: EL SOLDADO DE LA BALIZA. Esta en la punta de la cornisa; Obby se le acerca, el piso se rompe y
// caen los dos. En el tren cae primero el, se mete en el vagon y despues cae Obby. Adentro se escapa corriendo para el fondo.
// Si 'soldado' queda vacio, la cinematica es la de antes, con Obby solo. Lo demas esta en CinematicaTren.cs
public partial class CinematicaTren
{
    [Header("El soldado de la baliza")]
    [Tooltip("Prefab/SoldadoBaliza. Vacio = sin soldado.")]
    public ActorSoldado soldado;
    [Tooltip("A que distancia de el se queda Obby, en la cornisa.")]
    public float seAcerca = 2.6f;
    [Tooltip("Velocidad con la que se escapa por los vagones.")]
    public float escapa = 10f;
    [Tooltip("La puerta del primer vagon: se levanta para el y se le cierra atras.")]
    public PuertaDelVagon primeraPuerta;

    ActorSoldado actor;      // el de esta escena
    bool actorListo;         // ya vio a Obby y tiene la baliza en la cabeza

    // Donde frena Obby: en la punta, o un poco antes si ahi esta el soldado.
    float ParaObby(int lado) => dondeSePara.position.x - (soldado != null ? lado * seAcerca : 0f);

    void PonerSoldado()
    {
        SacarSoldado();
        if (soldado == null) return;
        actor = Instantiate(soldado, dondeSePara.position, Quaternion.identity);
        actor.Apoyar();
        int lado = dondeSePara.position.x >= obby.transform.position.x ? 1 : -1;
        actor.Mirar(lado);                 // mira para afuera, de espaldas a Obby
        actor.Repetir(actor.quieto, 5f);
        actor.PlantarBaliza(-lado);        // la baliza del lado de adentro: del otro se acaba el piso
        actorListo = false;
    }

    void SacarSoldado()
    {
        if (actor != null) Destroy(actor.gameObject);
        actor = null;
    }

    // Siente que viene alguien, se da vuelta, se asusta y agarra la baliza.
    IEnumerator SoldadoLoVe(int lado)
    {
        while (actor != null && Mathf.Abs(obby.transform.position.x - actor.transform.position.x) > seAcerca + 1.6f) yield return null;
        if (actor == null) yield break;
        actor.Mirar(-lado);
        yield return actor.Asustarse();
        if (actor == null) yield break;
        yield return actor.Agarrar();
        actorListo = true;
    }

    // Se rompio el piso: cae con la baliza volando arriba.
    void SoldadoCae()
    {
        if (actor == null) return;
        Sonidos.Play(null, "enemigo_susto");
        actor.StartCoroutine(actor.Caer(actor.Pies.y - 40f, 3f, 30f, 60f));
    }

    // Cae en el carbon antes que Obby, rebota y se mete corriendo en el vagon.
    IEnumerator SoldadoAlTren()
    {
        if (actor == null) yield break;
        actor.StopAllCoroutines();
        actor.transform.rotation = Quaternion.identity;
        actor.Orden(0);
        float x = dondeCae.position.x - 0.4f;
        var h = Physics2D.Raycast(new Vector2(x, dondeCae.position.y + 4f), Vector2.down, 12f, obby.groundLayer);
        float suelo = h.collider != null ? h.point.y : dondeCae.position.y - 0.4f;
        actor.Pies = new Vector3(x, suelo + alturaCaida, 0f);
        actor.Mirar(-1);
        yield return actor.Caer(suelo, -4f);
        Sonidos.Play(carbonSound, "roca_impacto", 0.7f);
        if (cam != null) cam.Shake(0.2f, 0.12f);
        SaltarCarbon(18, actor.Pies);
        yield return actor.UnaVez(actor.susto, 4, 1, 5f);        // aplastado
        yield return actor.Agarrar(20f);
        yield return actor.Correr(entrada.position.x, 8f, true);
        actor.gameObject.SetActive(false);                        // ya lo tapa el vagon
        yield return new WaitForSeconds(0.25f);
    }

    // Adentro: lo ve entrar a Obby rodando y se escapa para el fondo; la camara lo sigue hasta que se le cierra la puerta.
    void SoldadoAdentro(Vector3 fin)
    {
        if (actor == null) return;
        actor.gameObject.SetActive(true);
        actor.transform.position = fin + Vector3.left * 2.6f + Vector3.up * 0.5f;
        actor.Apoyar();
        actor.Mirar(1);
        actor.Repetir(actor.agarra, 0f);
        actor.Clavar(actor.agarra[actor.agarra.Length - 1]);
    }

    IEnumerator SoldadoSeEscapa()
    {
        if (actor == null) yield break;
        if (cam != null) cam.Enfocar(actor.transform, true);
        Sonidos.Play(null, "enemigo_susto");
        yield return actor.UnaVez(actor.tropieza, 2, 4, 11f);    // del susto se le vuela la baliza y la ataja
        float puerta = primeraPuerta != null ? primeraPuerta.puerta.transform.position.x : actor.transform.position.x - 12f;
        if (primeraPuerta != null) primeraPuerta.DejarPasar(actor.transform);
        yield return actor.Correr(puerta - 7f, escapa);
        var fondo = actor;
        fondo.StartCoroutine(fondo.Correr(puerta - 17f, escapa));   // sigue de largo mientras la camara vuelve
        if (cam != null) cam.SoltarFoco();
        yield return new WaitForSeconds(0.7f);
        SacarSoldado();
    }

    // Los soldados de los vagones no hacen nada mientras dura la cinematica (Obby no se puede defender).
    void Congelar(bool si)
    {
        foreach (var e in FindObjectsByType<EnemigoBase>(FindObjectsSortMode.None))
        {
            if (e.Muerto) continue;
            e.enabled = !si;
            var r = e.GetComponent<Rigidbody2D>();
            if (r != null) r.linearVelocity = Vector2.zero;
        }
        congelados = si;
    }
    bool congelados;
}
