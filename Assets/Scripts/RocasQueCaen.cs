using UnityEngine;

/// <summary>
/// ROCAS QUE SE HUNDEN (niveles de agua). Cada tanto cae una roca desde arriba, al azar adentro de la franja, y baja
/// de a poco girando y meciendose. Al bicho que agarra se lo lleva al fondo y lo aplasta. A Obby tambien (o, si se
/// destilda 'Se Lo Lleva', le saca una vida y se rompe). Con el dash se la atraviesa sin que pase nada.
/// Contra una piedra o el moai rebota un poquito, frenada por el agua, se va para el costado mas cercano y sigue bajando.
/// Se rompe en pixeles recien en el fondo (o si quedo encajonada y ya reboto muchas veces).
/// Solo caen con Obby cerca. Son la roca grande y la del jefe, con colores de mar, musgo y corales (Art/Agua/Rocas).
/// Uso: arrastra el prefab Rocas_Que_Caen y estira 'Ancho'. En el editor se ve la franja celeste donde caen.
/// </summary>
public partial class RocasQueCaen : MonoBehaviour
{
    [Header("Donde")]
    [Tooltip("Ancho de la franja, con este objeto en el medio.")]
    public float ancho = 24f;
    [Tooltip("De que altura salen (arriba de la pantalla).")]
    public float desdeY = 6.6f;

    [Header("Cuantas")]
    [Tooltip("Segundos entre una y otra, al azar entre estos dos.")]
    public Vector2 cada = new Vector2(1.6f, 3.6f);
    [Tooltip("Como mucho estas a la vez.")]
    public int maximo = 4;
    [Tooltip("Obby tiene que estar a menos de esto de la franja.")]
    public float cerca = 14f;

    [Header("Como")]
    [Tooltip("Unidades por segundo para abajo, al azar entre estos dos.")]
    public Vector2 baja = new Vector2(1.5f, 2.6f);
    [Tooltip("Tamano (el radio), al azar entre estos dos.")]
    public Vector2 radio = new Vector2(0.6f, 1.15f);
    [Tooltip("Tildado: se lleva a Obby al fondo y lo mata. Destildado: le saca una vida y la roca se rompe.")]
    public bool seLoLleva = true;
    [Tooltip("La roca grande girando, una vuelta entera.")]
    public Sprite[] rueda;
    [Tooltip("Otras rocas de un solo dibujo (la del jefe): giran enteras. Salen mezcladas, mitad y mitad.")]
    public Sprite[] otras;

    const float LoLlevaA = 5.5f;   // velocidad con alguien abajo

    class Roca
    {
        public Transform tr;
        public SpriteRenderer sr;
        public bool viva;
        public float x, y, r, vel, giro, gira, fase, vaiven;
        public float vx, vy, ultimoGolpe;   // lo que se mueve suelta (los rebotes)
        public int rebotes;
        public Sprite entera;        // != null: de un solo dibujo
        public float bajo;           // de su medio a la parte de abajo
        public EnemigoBase bicho;
        public float altoBicho, desdeBicho;
        public bool aObby;
    }
    Roca[] rocas;
    float proxima;
    PlayerController2D obby;
    PlayerAnimator anim;
    PlayerRespawn vidas;
    Rigidbody2D rbObby;
    Collider2D cuerpo;
    int piso;
    static Sprite[] s_debajo;   // Obby abajo de la roca: 2 cuadros del golpe y 8 empujandola para arriba (se repiten)
    float agarradoDesde;
    static readonly Collider2D[] s_buf = new Collider2D[12];

    void Awake()
    {
        piso = LayerMask.GetMask("Grounded");
        obby = PlayerController2D.Actual;
        if (obby != null)
        {
            anim = obby.GetComponent<PlayerAnimator>();
            vidas = obby.GetComponent<PlayerRespawn>();
            rbObby = obby.GetComponent<Rigidbody2D>();
            cuerpo = obby.GetComponent<Collider2D>();
        }
        rocas = new Roca[Mathf.Max(1, maximo)];
        for (int i = 0; i < rocas.Length; i++)
        {
            var go = new GameObject("Roca que cae");
            go.transform.SetParent(transform, true);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 3;
            sr.enabled = false;
            rocas[i] = new Roca { tr = go.transform, sr = sr };
        }
        proxima = Time.time + Random.Range(0.3f, cada.y);
    }

    // Todas las zonas, para que los peces les escapen a las rocas.
    static readonly System.Collections.Generic.List<RocasQueCaen> s_zonas = new();
    void OnEnable() { s_zonas.Add(this); }

    /// <summary>Hay una roca cayendo a menos de 'margen' (desde su borde)? 'donde' = la mas cercana.</summary>
    public static bool RocaCerca(Vector2 p, float margen, out Vector2 donde)
    {
        donde = p;
        float mejor = margen;
        foreach (var z in s_zonas)
        {
            if (z.rocas == null) continue;
            foreach (var k in z.rocas)
            {
                if (!k.viva) continue;
                float d = Vector2.Distance(p, new Vector2(k.x, k.y)) - k.r;
                if (d < mejor) { mejor = d; donde = new Vector2(k.x, k.y); }
            }
        }
        return mejor < margen;
    }

    void OnDisable()
    {
        s_zonas.Remove(this);
        if (rocas == null) return;
        foreach (var k in rocas) if (k.viva) { SoltarAObby(k); k.viva = false; if (k.sr != null) k.sr.enabled = false; }
    }

    void FixedUpdate()
    {
        if (obby == null || rueda == null || rueda.Length == 0) return;
        float lejos = Mathf.Abs(obby.transform.position.x - transform.position.x) - ancho * 0.5f;
        if (lejos < cerca && Time.time >= proxima)
        {
            proxima = Time.time + Random.Range(cada.x, cada.y);
            Largar();
        }
        foreach (var k in rocas) if (k.viva) Hundir(k);
    }

    void Largar()
    {
        Roca k = null;
        foreach (var x in rocas) if (!x.viva) { k = x; break; }
        if (k == null) return;
        k.r = Random.Range(radio.x, radio.y);
        k.vaiven = Random.Range(0.1f, 0.3f);
        if (!Elegir(k)) return;   // esta todo tapado
        k.y = desdeY + k.r;   // entera afuera de la pantalla
        k.vel = Random.Range(baja.x, baja.y);
        k.giro = Random.Range(0f, 360f);
        k.gira = Random.Range(35f, 80f) * (Random.value < 0.5f ? -1f : 1f);
        k.fase = Random.Range(0f, 6.28f);
        k.vx = 0f;
        k.vy = -k.vel;
        k.rebotes = 0;
        k.ultimoGolpe = 0f;
        k.bicho = null;
        k.aObby = false;
        k.viva = k.sr.enabled = true;
        k.entera = otras != null && otras.Length > 0 && Random.value < 0.5f ? otras[Random.Range(0, otras.Length)] : null;
        float mitad = k.entera != null ? k.entera.bounds.extents.x : 17.5f / rueda[0].pixelsPerUnit;   // lo que mide el dibujo sin agrandar
        k.bajo = k.entera != null ? k.r * k.entera.bounds.extents.y / mitad : k.r;                                                  // la del jefe es mas ancha que alta
        k.tr.localScale = Vector3.one * (k.r / mitad) / Mathf.Max(0.01f, transform.lossyScale.x);
        Acomodar(k);
    }

    // Por donde cae: repartidas por toda la franja, menos donde hay piedra colgando de arriba. De varios lugares al azar
    // se queda con el que esta mas lejos de las ultimas, asi no caen siempre por el mismo lado.
    bool Elegir(Roca k)
    {
        float mejor = -1f;
        for (int i = 0, sirven = 0; i < 40 && sirven < 5; i++)
        {
            float x = transform.position.x + Random.Range(-0.5f, 0.5f) * ancho;
            if (HastaDonde(x, k.r + k.vaiven) < 0.8f) continue;
            sirven++;
            float lejos = 1000f;
            foreach (float u in ultimas) lejos = Mathf.Min(lejos, Mathf.Abs(u - x));
            if (lejos <= mejor) continue;
            mejor = lejos;
            k.x = x;
        }
        if (mejor < 0f) return false;
        ultimas[cualUltima++ % ultimas.Length] = k.x;
        return true;
    }
    readonly float[] ultimas = { -9999f, -9999f, -9999f, -9999f };
    int cualUltima;

    const float Fondo = -7.4f;

    // Cuanto baja por ahi antes de tocar algo, desde abajo de lo que cuelga del techo.
    float HastaDonde(float x, float r)
    {
        var desde = new Vector2(x, desdeY - 2.6f);
        if (Physics2D.OverlapCircle(desde, r, piso) != null) return 0f;
        var h = Physics2D.CircleCast(desde, r, Vector2.down, 30f, piso);
        return h.collider != null ? h.distance : 30f;
    }

    Vector2 Lugar(Roca k) { return new Vector2(k.x, k.y); }

    void Acomodar(Roca k)
    {
        k.tr.position = Lugar(k);
        if (k.entera != null)   // gira de a saltitos, como si fueran cuadros
        {
            k.sr.sprite = k.entera;
            k.tr.rotation = Quaternion.Euler(0f, 0f, -Mathf.Round(k.giro / 15f) * 15f);
            return;
        }
        k.tr.rotation = Quaternion.identity;
        int n = rueda.Length;
        k.sr.sprite = rueda[((Mathf.RoundToInt(k.giro * n / 360f) % n) + n) % n];
    }

    void Hundir(Roca k)
    {
        float dt = Time.fixedDeltaTime;
        bool lleva = k.aObby || k.bicho != null;
        if (lleva)
        {
            k.vel = Mathf.MoveTowards(k.vel, LoLlevaA, 9f * dt);
            k.y -= k.vel * dt;
        }
        else if (!Soltarse(k, dt)) return;   // llego al fondo
        // con alguien abajo la del jefe se pone derecha, apoyada en su parte chata
        if (lleva && k.entera != null) k.giro = Mathf.MoveTowardsAngle(k.giro, 0f, 420f * dt);
        else k.giro += k.gira * (lleva ? 0.3f : 1f) * dt;
        Acomodar(k);
        Vector2 p = Lugar(k);

        if (k.bicho != null && !k.bicho.Muerto) k.bicho = null;   // reaparecio (Obby volvio a un ancla)
        if (k.aObby && (vidas == null || vidas.EstaMuerto)) SoltarAObby(k);   // lo mato otra cosa en el camino
        if (k.aObby) Arrastrar(k, p);
        else if (k.bicho != null) k.bicho.BajoLaRoca(p + Vector2.down * (k.bajo - 0.05f), Time.time - k.desdeBicho);

        // con alguien abajo no rebota: lo aplasta contra lo primero que toca (cuenta desde los pies del que lleva)
        float hastaAbajo = k.bajo * 0.8f + (k.aObby ? 0.75f : k.bicho != null ? k.altoBicho * 2f : 0f);
        if (lleva && k.y < desdeY - 1.6f)   // el borde de arriba del mar no cuenta
        {
            var h = Physics2D.Raycast(p, Vector2.down, hastaAbajo, piso);
            if (h.collider != null && !h.collider.isTrigger) { TocarFondo(k, p); return; }
        }
        if (k.y < -14f) { TocarFondo(k, p); return; }
        if (!lleva) Buscar(k, p);
    }

    // A quien le cae encima.
    void Buscar(Roca k, Vector2 p)
    {
        if (cuerpo != null && !vidas.EstaMuerto && obby.enabled && !obby.IsDashInvulnerable && !obby.ControlBloqueado && !Algas.LoTienen)
        {
            Vector2 c = cuerpo.ClosestPoint(p) - p;
            float ax = c.x / (k.r * 0.9f), ay = c.y / (k.bajo * 0.95f);   // la forma de la roca, no un circulo: la del jefe es chata
            if (ax * ax + ay * ay < 1f)
            {
                if (seLoLleva) AgarrarAObby(k);
                else if (vidas.Hurt(p, Muerte.Chato)) Romper(k, p);
                return;
            }
        }
        int n = Physics2D.OverlapBox(p, new Vector2(k.r * 1.5f, k.bajo * 1.9f), 0f, new ContactFilter2D { useTriggers = true }, s_buf);
        for (int i = 0; i < n; i++)
        {
            var bicho = s_buf[i] != null ? s_buf[i].GetComponentInParent<EnemigoBase>() : null;
            if (bicho == null || bicho.Muerto) continue;
            k.bicho = bicho;
            k.altoBicho = bicho.Cuerpo.bounds.extents.y;
            k.desdeBicho = Time.time;
            bicho.LlevarPuesto();
            Sonidos.PlayEn(null, "roca_golpe_agua", p, Sonidos.EnPantalla, 0.8f);
            return;
        }
    }

    void AgarrarAObby(Roca k)
    {
        k.aObby = true;
        k.x = Lugar(k).x;
        obby.BloquearControl(this, true);
        var red = obby.GetComponent<RedDePesca>();
        if (red != null) red.SoltarAlQueLleva();
        anim.DeFrente = true;
        agarradoDesde = Time.time;
        Sonidos.PlayEn(null, "roca_golpe_agua", k.tr.position, Sonidos.EnPantalla);
        Sonidos.Play(null, "obby_fuerza", 0.7f);
        if (CameraFollow2D.Principal != null) CameraFollow2D.Principal.Shake(0.15f, 0.12f);
    }

    // Va abajo de la roca, empujandola con las manos y pataleando.
    void Arrastrar(Roca k, Vector2 p)
    {
        if (s_debajo == null || s_debajo[0] == null)
        {
            s_debajo = new Sprite[10];
            for (int i = 0; i < 10; i++) s_debajo[i] = Resources.Load<Sprite>("Dibujos/obby_bajo_roca_" + i.ToString("00"));
        }
        float t = Time.time - agarradoDesde;
        anim.Pose = s_debajo[t < 0.12f ? (int)(t / 0.06f) : 2 + (int)((t - 0.12f) * 13f) % 8];
        rbObby.position = p + Vector2.down * (k.bajo + 0.24f);
        rbObby.linearVelocity = Vector2.zero;
    }

    void SoltarAObby(Roca k)
    {
        if (!k.aObby) return;
        k.aObby = false;
        if (obby == null) return;
        obby.BloquearControl(this, false);
        anim.Pose = null;
        anim.DeFrente = false;
    }

    void TocarFondo(Roca k, Vector2 p)
    {
        if (k.aObby)
        {
            SoltarAObby(k);
            vidas.Morir(Muerte.Chato);
        }
        if (k.bicho != null)
        {
            k.bicho.DeshacerseYa();
            k.bicho = null;
        }
        Romper(k, p);
    }

    void Romper(Roca k, Vector2 p)
    {
        Sonidos.PlayEn(null, "roca_golpe_agua", p, Sonidos.EnPantalla);
        EnemigoFX.Pixelar(k.sr, null, 0.7f);
        for (int i = 0; i < 6; i++)
            NubePolvo.Lanzar(null, p + new Vector2(Random.Range(-1f, 1f) * k.r, -k.r * 0.6f), new Vector2(Random.Range(-1f, 1f), Random.Range(0.2f, 0.8f)), 0.2f, 0.7f, 0.6f, 0.6f, 0, 3);
        k.viva = k.sr.enabled = false;
    }

    void OnDrawGizmos()
    {
        Vector3 c = new Vector3(transform.position.x, desdeY - 7f, 0f), t = new Vector3(ancho, 14f, 0f);
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.07f);
        Gizmos.DrawCube(c, t);
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.7f);
        Gizmos.DrawWireCube(c, t);
        for (int i = 0; i < 5; i++)   // unas rocas de muestra, para ver el tamano
            Gizmos.DrawWireSphere(new Vector3(c.x + (i - 2) * ancho * 0.21f, desdeY - 1.5f - (i * 37 % 5) * 1.7f, 0f), Mathf.Lerp(radio.x, radio.y, (i * 3 % 5) / 4f));
    }
}
