using UnityEngine;

// Parte de NavecitaDelTecho: los ataques especiales. A cada una le toca como mucho uno por ronda (lo reparte TechoDelTren).
public partial class NavecitaDelTecho
{
    /// <summary>Le toca un ataque especial y todavia no lo termino.</summary>
    public bool VaAAtacar => picadaEn >= 0f || cargaEn >= 0f;

    // ---- caida suicida ----
    const float AvisoPicada = 0.55f;
    float picadaEn = -1f, picadaVel, techo;     // -1: esta no se tira
    bool enPicada;
    Vector2 rumbo;
    PlayerRespawn vidas;
    Collider2D cuerpo;

    /// <summary>A los 'segundos' de haber llegado se tira en picada contra Obby. Si no lo agarra, se hace pedazos en el techo.</summary>
    public void TirarseEn(float segundos, float velocidad, float alturaTecho, PlayerRespawn aQuien, Collider2D suCuerpo)
    {
        picadaEn = TardaEnCaer + segundos;
        picadaVel = velocidad;
        techo = alturaTecho;
        vidas = aQuien;
        cuerpo = suCuerpo;
    }

    // Avisa temblando en rojo y se tira hacia donde estaba Obby en ese momento: corriendose, se esquiva.
    // Devuelve true mientras se ocupa de moverla.
    bool Picada()
    {
        if (picadaEn < 0f || reloj < picadaEn - AvisoPicada) return false;
        if (!enPicada)
        {
            if (!tira || obby == null || PlayerRespawn.ObbyMuerto(obby)) { picadaEn = -1f; sr.color = colorBase; return false; }   // viene el cartel: no
            if (!avisada)
            {
                avisada = true;
                if (pasajero != null) SoltarPasajero();   // el que venia arriba se baja antes
                ahi = transform.position;
                Sonidos.PlayAtaque(null, "jefe_aviso", ahi);
            }
            transform.position = ahi + (Vector3)(Random.insideUnitCircle * 0.07f) + Vector3.up * (0.5f * Mathf.Clamp01((reloj - picadaEn + AvisoPicada) / AvisoPicada));
            sr.color = Color.Lerp(colorBase, new Color(1f, 0.3f, 0.25f), Mathf.PingPong(reloj * 12f, 1f));
            MirarAObby(0.4f);
            if (reloj < picadaEn) return true;
            enPicada = true;
            rumbo = ((Vector2)(obby.position - transform.position)).normalized;
            if (rumbo.y > -0.35f) rumbo = new Vector2(Mathf.Sign(rumbo.x), -0.5f).normalized;
            lado = rumbo.x >= 0f ? 1 : -1;
            sr.flipX = lado < 0;
            sr.color = new Color(1f, 0.6f, 0.55f);
            Sonidos.PlayAtaque(null, "jefe_dash", transform.position);
        }
        transform.position += (Vector3)(rumbo * (picadaVel * Time.deltaTime));
        float grados = Mathf.Atan2(rumbo.y, Mathf.Abs(rumbo.x)) * Mathf.Rad2Deg;   // la trompa para donde va
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, 0f, grados * lado), 720f * Time.deltaTime);

        Vector2 p = transform.position;
        bool choca = p.y < techo + 0.7f;
        if (cuerpo != null && cuerpo.enabled)
        {
            Bounds b = cuerpo.bounds;
            if (Mathf.Abs(b.center.x - p.x) < b.extents.x + 0.75f && Mathf.Abs(b.center.y - p.y) < b.extents.y + 0.6f)
            {
                if (vidas != null) vidas.Hurt(p);
                choca = true;
            }
        }
        if (choca)
        {
            pelea.Explosion(p);   // a los soldados que esten ahi los manda volando
            if (CameraFollow2D.Principal != null) CameraFollow2D.Principal.Shake(0.25f, 0.18f);
            Romper();
        }
        return true;
    }
    bool avisada;
    Vector3 ahi;

    // ---- carga ----
    // Baja hasta el techo en la otra punta, avisa, y lo cruza entero a la carrera contra Obby. Va por atras del tren:
    // el techo le tapa la bandera. Se esquiva saltandola (o con el dash). Despues vuelve a caer del cielo a su lugar.
    enum Paso { No, Baja, Avisa, Corre }
    const float AlturaCarga = 0.55f, TardaEnBajar = 0.55f, AvisoCarga = 0.45f;

    Paso paso;
    float cargaEn = -1f, cargaVel, izquierda, derecha, relojPaso, velActual;
    Vector3 desdeCarga;
    bool lePego;

    /// <summary>A los 'segundos' de haber llegado hace una carga a lo largo del techo, entre estos dos bordes de la pantalla.</summary>
    public void CargarEn(float segundos, float velocidad, float alturaTecho, float bordeIzquierdo, float bordeDerecho,
                         PlayerRespawn aQuien, Collider2D suCuerpo)
    {
        cargaEn = TardaEnCaer + segundos;
        cargaVel = velocidad;
        techo = alturaTecho;
        izquierda = bordeIzquierdo;
        derecha = bordeDerecho;
        vidas = aQuien;
        cuerpo = suCuerpo;
    }

    // Devuelve true mientras se ocupa de moverla.
    bool Carga()
    {
        if (cargaEn < 0f || reloj < cargaEn) return false;
        Vector3 p = transform.position;
        relojPaso += Time.deltaTime;

        if (paso == Paso.No)
        {
            if (!tira || obby == null || PlayerRespawn.ObbyMuerto(obby)) { cargaEn = -1f; return false; }   // viene el cartel: no
            paso = Paso.Baja;
            if (pasajero != null) SoltarPasajero();
            relojPaso = 0f;
            desdeCarga = p;
            lado = obby.position.x > (izquierda + derecha) * 0.5f ? 1 : -1;   // arranca de la punta que esta mas lejos de Obby
            sr.color = colorBase;
            sr.sortingOrder = 0;
            lePego = false;
        }
        sr.flipX = lado < 0;
        float arranque = lado > 0 ? izquierda + 1.6f : derecha - 1.6f, y = techo + AlturaCarga;

        if (paso == Paso.Baja)
        {
            float k = Mathf.SmoothStep(0f, 1f, relojPaso / TardaEnBajar);
            transform.position = new Vector3(Mathf.Lerp(desdeCarga.x, arranque, k), Mathf.Lerp(desdeCarga.y, y, k), 0f);
            transform.rotation = Quaternion.identity;
            if (relojPaso < TardaEnBajar) return true;
            paso = Paso.Avisa;
            relojPaso = 0f;
            Sonidos.PlayAtaque(null, "jefe_aviso", transform.position);
            return true;
        }
        if (paso == Paso.Avisa)
        {
            // toma impulso para atras, temblando en rojo
            float k = relojPaso / AvisoCarga;
            transform.position = new Vector3(arranque - lado * 0.5f * k, y, 0f) + (Vector3)(Random.insideUnitCircle * 0.06f);
            sr.color = Color.Lerp(colorBase, new Color(1f, 0.3f, 0.25f), Mathf.PingPong(relojPaso * 12f, 1f));
            if (k < 1f) return true;
            paso = Paso.Corre;
            relojPaso = 0f;
            velActual = 4f;
            sr.color = new Color(1f, 0.6f, 0.55f);
            Sonidos.PlayAtaque(null, "jefe_dash", transform.position);
        }

        velActual = Mathf.MoveTowards(velActual, cargaVel, 40f * Time.deltaTime);
        p.x += lado * velActual * Time.deltaTime;
        p.y = y + Mathf.Abs(Mathf.Sin(relojPaso * 16f)) * 0.12f;   // al galope
        transform.position = p;
        transform.rotation = Quaternion.Euler(0f, 0f, -4f * lado);
        pelea.Atropellar(p.x);
        if (!lePego && TocaEnCarga(p.x)) lePego = vidas != null && vidas.Hurt(p);

        if (lado > 0 ? p.x < derecha + 2.5f : p.x > izquierda - 2.5f) return true;
        // salio por la otra punta: vuelve a caer del cielo a su lugar
        paso = Paso.No;
        cargaEn = -1f;
        sr.color = colorBase;
        sr.sortingOrder = 6;
        reloj = -0.4f;
        ultimoTiro = -99f;
        proximo = TardaEnCaer + cada * 0.6f;
        transform.position = new Vector3(lugar.x, desde, 0f);
        transform.rotation = Quaternion.identity;
        return true;
    }

    // El barco y la trompa son bajos; el caballero del medio es mas alto pero angosto.
    bool TocaEnCarga(float x)
    {
        if (cuerpo == null || !cuerpo.enabled) return false;
        Bounds b = cuerpo.bounds;
        float dx = Mathf.Abs(b.center.x - x), pies = b.min.y - techo;
        return (dx < b.extents.x + 1.35f && pies < 1.1f)
            || (Mathf.Abs(b.center.x - x - 0.4f * lado) < b.extents.x + 0.4f && pies < 2.1f);
    }
}
