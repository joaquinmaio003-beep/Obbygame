using System.Collections;
using UnityEngine;

// Parte de TechoDelTren: LA PERSECUCION. El soldado de la baliza se escapa corriendo por los techos hasta el vagon de al lado
// del carbon y Obby lo corre de punta a punta, sin parar: la camara va con el, las navecitas lo acompanan volando, los
// soldados le caen adelante y los carteles pasan uno atras del otro. Cuando lo alcanza, arranca el final.
// Los enemigos estan en TechoDelTren.cs y el cartel en TechoDelTren.Cartel.cs
public partial class TechoDelTren
{
    [Header("La persecucion (lugares en X, en el mundo)")]
    [Tooltip("Prefab/SoldadoBaliza.")]
    public ActorSoldado soldado;
    [Tooltip("Donde se lo ve al empezar, adelante del balcon.")]
    public float soldadoArranca = 63f;
    [Tooltip("Donde se queda: el vagon de al lado del carbon.")]
    public float soldadoLlega = 212f;
    [Tooltip("Velocidad con la que se escapa.")]
    public float soldadoCorre = 13f;
    [Tooltip("Segundos que lo sigue la camara antes de volver con Obby.")]
    public float seLoVe = 2.6f;
    [Tooltip("Cuando Obby llega hasta aca, lo alcanzo.")]
    public float loAlcanza = 204f;
    [Tooltip("Lo mas a la izquierda y lo mas a la derecha que llega el centro de la camara.")]
    public Vector2 camaraEntre = new Vector2(68.2f, 205f);
    [Tooltip("Cuanto mira la camara para adelante de Obby.")]
    public float miraAdelante = 3.5f;
    [Tooltip("Segundos entre una tanda de enemigos y la otra: al empezar y al final.")]
    public Vector2 cadaTanda = new Vector2(3.4f, 2.2f);
    [Tooltip("Segundos de respiro entre un cartel y el otro: al empezar y al final.")]
    public Vector2 entreCarteles = new Vector2(1.8f, 0.9f);
    [Tooltip("Segundos que tienen las navecitas desde que llegan hasta el aviso del cartel: X = siempre, Y = como mucho, si una esta atacando.")]
    public Vector2 vidaDeNavecitas = new Vector2(1.9f, 3.7f);

    ActorSoldado actor;
    float centroX, camAntes, arranco;     // el medio de la pantalla, donde estaba en el cuadro anterior, y desde donde salio Obby
    float bordeAtras = float.NegativeInfinity;

    /// <summary>El soldado, para la cinematica del final.</summary>
    public ActorSoldado Actor => actor;

    /// <summary>La camara sigue a Obby a lo largo del techo, sin subir ni bajar.</summary>
    public void PonerCamara(CameraFollow2D c)
    {
        if (c == null || centroCamara == null) return;
        float medio = tamanoCamara * Camera.main.aspect;
        var centro = new Vector3((camaraEntre.x + camaraEntre.y) * 0.5f, centroCamara.position.y, 0f);
        c.offset = new Vector2(miraAdelante, c.offset.y);
        c.EntrarASala(new Bounds(centro, new Vector3(camaraEntre.y - camaraEntre.x + medio * 2f, 0f, 0f)), tamanoCamara);
    }

    // La camara se clava donde esta (para la cinematica del final).
    void ClavarCamara()
    {
        var c = CameraFollow2D.Principal;
        if (c == null) return;
        c.EntrarASala(new Bounds(new Vector3(c.transform.position.x, centroCamara.position.y, 0f), Vector3.zero), tamanoCamara);
    }

    // ---- el soldado ----

    /// <summary>Ya esta arriba del techo cuando empieza el nivel, con la baliza en la cabeza, mirandolo a Obby.</summary>
    public void PonerSoldado()
    {
        if (soldado == null) return;
        actor = Instantiate(soldado, new Vector3(soldadoArranca, Techo + 1.5f, 0f), Quaternion.identity);
        actor.Apoyar();
        actor.Mirar(-1);
        actor.Clavar(actor.agarra[actor.agarra.Length - 1]);
    }

    /// <summary>Se escapa corriendo y la camara lo sigue unos segundos. El sigue de largo hasta su lugar.</summary>
    public IEnumerator MostrarSoldado()
    {
        var c = CameraFollow2D.Principal;
        if (actor == null || c == null) yield break;
        Sonidos.Play(null, "enemigo_susto");
        yield return actor.UnaVez(actor.tropieza, 2, 4, 12f);   // del susto se le vuela la baliza y la ataja
        c.Enfocar(actor.transform, true);
        StartCoroutine(Huir());
        yield return new WaitForSeconds(seLoVe);
        c.SoltarFoco();
        yield return new WaitForSeconds(0.6f);
    }

    IEnumerator Huir()
    {
        yield return actor.Correr(soldadoLlega, soldadoCorre);
        SoldadoListo();
    }

    /// <summary>El soldado ya en su lugar, con la baliza apoyada, mirando para el lado de Obby.</summary>
    public void SoldadoListo()
    {
        if (soldado == null) return;
        if (actor == null) PonerSoldado();
        actor.transform.position = new Vector3(soldadoLlega, Techo + 1.5f, 0f);
        actor.Apoyar();
        actor.PlantarBaliza(1);
        actor.Mirar(-1);
        actor.Repetir(actor.mira, 6f);
    }

    // ---- la corrida ----

    IEnumerator Persecucion()
    {
        StartCoroutine(Carteles());
        yield return new WaitForSeconds(0.3f);
        for (int numero = 0; Falta > 12f; numero++)
        {
            LlegarNavecitas(numero);
            llegoTanda = Time.time;
            int pasados = cartelesPasados;
            float espera = Mathf.Lerp(cadaTanda.x, cadaTanda.y, Avance);
            // la que sigue llega recien cuando paso un cartel: si no, las barreria apenas aparecen
            for (float k = 0f; (k < espera || cartelesPasados == pasados) && Falta > 12f; k += Time.deltaTime) yield return null;
        }
        while (Falta > 0f || (vidas != null && vidas.EstaMuerto)) yield return null;
        yield return Terminar();
    }

    IEnumerator Carteles()
    {
        yield return new WaitForSeconds(1.6f);
        while (Falta > 16f)
        {
            // les da tiempo a las navecitas a tirar, y a la que esta atacando a terminar
            while (Falta > 16f && (Time.time < llegoTanda + vidaDeNavecitas.x
                   || (AlgunaAtaca && Time.time < llegoTanda + vidaDeNavecitas.y))) yield return null;
            yield return Cartel();
            cartelesPasados++;
            yield return new WaitForSeconds(Mathf.Lerp(entreCarteles.x, entreCarteles.y, Avance));
        }
    }
    float llegoTanda;
    int cartelesPasados;

    bool AlgunaAtaca
    {
        get
        {
            foreach (var n in naves) if (n != null && n.VaAAtacar) return true;
            return false;
        }
    }

    // Lo que le falta a Obby para alcanzarlo.
    float Falta => loAlcanza - obby.position.x;

    /// <summary>De 0 a 1: que tan avanzada va la persecucion (mas dificil).</summary>
    public float Avance => Mathf.InverseLerp(arranco, loAlcanza, obby.position.x);

    // Las navecitas vuelan a la par de la camara, y los que quedaron atras se sacan.
    void Acompanar()
    {
        centroX = cam.transform.position.x;
        float corrio = centroX - camAntes;
        camAntes = centroX;
        foreach (var n in naves) if (n != null) n.Acompanar(corrio);
        float atras = 2f * centroX - Borde - 3f;
        foreach (var s in soldados) if (s != null && s.transform.position.x < atras) Destroy(s.gameObject);
    }

    // Las paredes invisibles: la de atras avanza con la pantalla (no se vuelve) y la de adelante no deja pasarse del soldado.
    void MoverParedes()
    {
        bordeAtras = Mathf.Max(bordeAtras, 2f * cam.transform.position.x - Borde);
        if (paredAtras != null) PonerX(paredAtras, bordeAtras - 0.5f);
        if (paredAdelante != null) PonerX(paredAdelante, loAlcanza + 1.5f);
    }

    static void PonerX(Collider2D c, float x)
    {
        Vector3 p = c.transform.position;
        if (Mathf.Approximately(p.x, x)) return;
        p.x = x;
        c.transform.position = p;
    }
}
