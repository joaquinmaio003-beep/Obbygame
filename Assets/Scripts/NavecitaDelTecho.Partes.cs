using UnityEngine;

// Parte de NavecitaDelTecho: lo que va colgado del barco. Dos torretas que giran apuntando a Obby y tiran una vez cada
// una, el fogonazo del tiro, y el fuego de la cola (mas grande cuando frena al llegar y cuando ataca).
// Los dibujos se cargan en TechoDelTren; sin ellos, la nave tira por la boca del caballo.
public partial class NavecitaDelTecho
{
    // lugares del dibujo, desde su eje y mirando a la derecha
    static readonly Vector2[] LugarTorreta = { new Vector2(0.8125f, -0.59f), new Vector2(0.1875f, -0.59f) };
    static readonly Vector2 Tobera = new Vector2(-0.5625f, -0.5625f);
    const float PuntaDelCanio = 0.875f, LugarFogonazo = 0.65f;
    const float FpsFuego = 14f, FpsFogonazo = 18f, FpsAtaque = 12f;

    SpriteRenderer fuego, fogonazo;
    SpriteRenderer[] torretas;
    readonly float[] apunta = new float[2];   // hacia donde mira cada una, en grados
    int turno, tiroCon;                       // la que tira ahora y la que tiro recien
    float giroFuego;

    bool Atacando => enPicada || (avisada && picadaEn >= 0f) || paso != Paso.No;

    void ArmarPartes()
    {
        if (!Hay(flota)) return;
        if (Hay(pelea.navecitaFuego)) fuego = Parte("Fuego", transform, pelea.navecitaFuego[0], 0.01f);
        if (!Hay(pelea.torreta)) return;
        torretas = new SpriteRenderer[LugarTorreta.Length];
        for (int i = 0; i < torretas.Length; i++)
        {
            torretas[i] = Parte("Torreta", transform, pelea.torreta[0], -0.01f - 0.01f * i);
            apunta[i] = DeFrente;
        }
        if (!Hay(pelea.fogonazo)) return;
        fogonazo = Parte("Fogonazo", torretas[0].transform, pelea.fogonazo[0], -0.05f);
        fogonazo.enabled = false;
    }

    // Mismo orden que el barco: quien tapa a quien lo decide la z.
    SpriteRenderer Parte(string nombre, Transform padre, Sprite dibujo, float z)
    {
        var t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        t.localPosition = new Vector3(0f, 0f, z);
        var r = t.gameObject.AddComponent<SpriteRenderer>();
        r.sprite = dibujo;
        r.sortingOrder = sr.sortingOrder;
        return r;
    }

    // Quietas, miran para adelante y un poco para abajo.
    float DeFrente => lado > 0 ? -30f : -150f;

    void LateUpdate()
    {
        if (reloj < 0f) return;
        AnimarFuego();
        AnimarTorretas();
    }

    void AnimarFuego()
    {
        if (fuego == null) return;
        bool fuerte = (Atacando || reloj < TardaEnCaer) && Hay(pelea.navecitaFuegoFuerte);
        var s = fuerte ? pelea.navecitaFuegoFuerte : pelea.navecitaFuego;
        fuego.sprite = s[(int)((reloj + fase) * FpsFuego) % s.Length];
        fuego.sortingOrder = sr.sortingOrder;
        // al salir disparada, el fuego queda para atras
        bool corre = enPicada || paso == Paso.Corre;
        giroFuego = Mathf.MoveTowards(giroFuego, corre ? -75f * lado : 0f, 500f * Time.deltaTime);
        var t = fuego.transform;
        t.localPosition = new Vector3(Tobera.x * lado, Tobera.y, t.localPosition.z);
        t.localRotation = Quaternion.Euler(0f, 0f, giroFuego);
    }

    void AnimarTorretas()
    {
        if (torretas == null) return;
        bool busca = !Atacando && reloj > TardaEnCaer * 0.6f && obby != null;
        float pasoTiro = reloj - ultimoTiro, falta = proximo - reloj;
        for (int i = 0; i < torretas.Length; i++)
        {
            var t = torretas[i].transform;
            t.localPosition = new Vector3(LugarTorreta[i].x * lado, LugarTorreta[i].y, t.localPosition.z);
            float quiere = DeFrente;
            if (busca)
            {
                Vector2 d = obby.position - t.position;
                quiere = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            }
            // en cada cambio de lado salta con el barco; el resto del tiempo gira de a poco
            apunta[i] = Mathf.MoveTowardsAngle(apunta[i], quiere, 540f * Time.deltaTime);
            Girar(i);

            int c = i == tiroCon && pasoTiro < 0.1f ? 3
                  : i == tiroCon && pasoTiro < 0.26f ? 4
                  : i == turno && busca && falta < 0.1f ? 2
                  : i == turno && busca && falta < AvisoTiro ? 1 : 0;
            torretas[i].sprite = pelea.torreta[Mathf.Min(c, pelea.torreta.Length - 1)];
            torretas[i].color = sr.color;
            torretas[i].sortingOrder = sr.sortingOrder;
        }
        if (fogonazo == null) return;
        int f = (int)(pasoTiro * FpsFogonazo);
        fogonazo.enabled = f < pelea.fogonazo.Length;
        if (!fogonazo.enabled) return;
        fogonazo.sprite = pelea.fogonazo[f];
        fogonazo.sortingOrder = sr.sortingOrder;
    }

    void Girar(int i)
    {
        torretas[i].transform.rotation = Quaternion.Euler(0f, 0f, apunta[i]);
        torretas[i].flipY = Mathf.Cos(apunta[i] * Mathf.Deg2Rad) < 0f;   // la luz siempre de arriba
    }

    // Le toca a una torreta: apunta justo a Obby, prende el fogonazo y devuelve la punta del canio.
    Vector3 SalidaDelTiro()
    {
        if (torretas == null) return Lugar(Boca);
        tiroCon = turno;
        turno = (turno + 1) % torretas.Length;
        Transform t = torretas[tiroCon].transform;
        Vector2 d = ((Vector2)(obby.position - t.position)).normalized;
        apunta[tiroCon] = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        Girar(tiroCon);
        if (fogonazo != null)
        {
            fogonazo.transform.SetParent(t, false);
            fogonazo.transform.localPosition = new Vector3(LugarFogonazo, 0f, -0.05f);
        }
        return new Vector3(t.position.x + d.x * PuntaDelCanio, t.position.y + d.y * PuntaDelCanio, 0f);
    }

    // La agarro el cartel: se apaga el motor y las torretas quedan como estaban.
    void ApagarPartes()
    {
        if (fuego != null) fuego.enabled = false;
        if (fogonazo != null) fogonazo.enabled = false;
        if (torretas == null) return;
        foreach (var t in torretas)
        {
            t.sprite = pelea.torreta[0];
            t.color = colorBase;
            t.sortingOrder = sr.sortingOrder;
        }
    }

    void RomperPartes()
    {
        if (torretas == null) return;
        foreach (var t in torretas)
        {
            t.color = colorBase;
            EnemigoFX.Pixelar(t, null);
        }
    }
}
