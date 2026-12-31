using System.Collections.Generic;
using UnityEngine;

// Parte de PlayerAnimator: EL DASH, en tierra y abajo del agua. Se agacha, sale estirado con los brazos para atras y
// frena clavando los talones; solo el primer instante va en blanco. Del farol sale una estela naranja con chispas, y
// abajo del agua hay burbujas al salir y al frenar (en tierra el polvo lo pone PlayerDustFX).
// Es solo como se ve: la velocidad, la distancia y que sea invencible estan en PlayerController2D.
// Los dibujos salen de Resources/Dibujos (obby_dash y obby_dash_agua). Si faltan, o si lleva algo en las manos, se ve
// como antes: corriendo en blanco, con las copias celestes.
public partial class PlayerAnimator
{
    static SpriteAnim s_dash, s_dashAgua;

    // el dash normal dura 0.15: hasta cuando va cada cuadro (si se cambia la duracion, se estira solo)
    static readonly float[] HastaDash = { 0.025f, 0.055f, 0.09f, 0.12f };
    const float DashDeReferencia = 0.15f, EnBlanco = 0.03f, Frenada = 0.18f, VidaEstela = 0.26f;
    static readonly float[] SinAvanzar = { 99f, 99f, 99f, 99f, 99f, 99f, 99f, 99f };   // el cuadro lo elige AnimarDash

    // Donde esta el farol en cada cuadro, en pixeles del dibujo (64 x 64).
    static readonly Vector2[] FarolTierra = {
        new(12.5f, 24.9f), new(6.2f, 28.2f), new(6.2f, 28.9f), new(7.8f, 28.5f), new(7.8f, 27.8f), new(30.4f, 17.9f), new(18.1f, 24.1f), new(12f, 24.5f) };
    static readonly Vector2[] FarolAgua = {
        new(31.5f, 17f), new(14.5f, 20f), new(14.5f, 20f), new(13.5f, 21f), new(13.5f, 20f), new(34.5f, 15f), new(32.5f, 16f), new(33.5f, 16f) };

    bool dasheaba, frena;
    float dashDesde = -9f, dashHasta = -9f, proximaRaya;
    Vector2 farolAntes, dashHacia;

    SpriteAnim AnimDash => InWater ? DelAgua(ref s_dashAgua, "dash_agua", 8, 1f, SinAvanzar) : DelAgua(ref s_dash, "dash", 8, 1f, SinAvanzar);

    /// <summary>Tiene el dibujo del dash y nada en las manos.</summary>
    bool DashConDibujo => !oneShotPlaying && Pose == null && !LlevaRed && !LlevaRoca && !Pulling && AnimDash.frames[0] != null;

    // Dibuja el dash o la frenada. false = no corresponde: sigue con lo de siempre.
    bool AnimarDash()
    {
        if (!DashConDibujo) return false;
        int cual;
        if (player.IsDashing)
        {
            float t = (Time.time - dashDesde) * DashDeReferencia / Mathf.Max(0.01f, player.dashDuration);
            for (cual = 0; cual < HastaDash.Length && t >= HastaDash[cual];) cual++;
        }
        else
        {
            // la frenada se ve solo si se queda: si sigue corriendo o nadando, o salta, no le corta el ritmo
            float t = Time.time - dashHasta;
            frena &= t < Frenada && (InWater ? player.DireccionNado.sqrMagnitude < 0.05f : player.IsGrounded && Mathf.Abs(player.MoveInput) < 0.1f);
            if (!frena) return false;
            cual = t < 0.055f ? 5 : t < 0.11f ? 6 : 7;
        }
        SwitchLoop(AnimDash, State.Dash);
        current = AnimDash;
        frame = cual;
        frameTimer = 0f;
        idleTimer = 0f;
        return true;
    }

    // En cada cuadro: cuando arranca, cuando termina, y la estela.
    void ActualizarDash()
    {
        MoverBrasas();
        if (player == null) return;
        bool ahora = player.IsDashing && !isDead;
        if (ahora && !dasheaba)
        {
            dashDesde = Time.time;
            proximaRaya = 0.02f;
            farolAntes = Vector2.positiveInfinity;
            if (InWater && dashTrail) Burbujear(9, -1f);
        }
        if (!ahora && dasheaba)
        {
            dashHasta = Time.time;
            frena = !isDead;
            if (InWater && dashTrail && DashConDibujo) Burbujear(6, 0.6f);
        }
        dasheaba = ahora;
        if (!ahora || !dashTrail || state != State.Dash) return;   // el primer cuadro todavia esta en blanco

        if (player.Velocity.sqrMagnitude > 1f) dashHacia = player.Velocity.normalized;
        Vector2 p = (InWater ? FarolAgua : FarolTierra)[Mathf.Clamp(frame, 0, 7)];
        Vector2 farol = visual.TransformPoint(new Vector3((p.x + 0.5f - 32f) / 32f, (31.5f - p.y) / 32f, 0f));
        if (!float.IsInfinity(farolAntes.x)) Estela(farolAntes, farol);
        farolAntes = farol;

        if (Time.time - dashDesde >= proximaRaya)
        {
            proximaRaya += 0.03f;
            for (int i = 0; i < 2; i++) Raya();
        }
    }

    // ---- la estela: cuadraditos que se achican y pasan de amarillo a naranja y a rojo ----

    class Brasa
    {
        public SpriteRenderer sr;
        public Vector2 vel, largo;   // largo: cuanto mide al nacer
        public float t, vida;
        public Color color;
        public bool fuego;           // cambia de color y se achica; si no, solo se desvanece
    }
    readonly List<Brasa> brasas = new();
    static readonly Color Naranja = new(0.875f, 0.443f, 0.149f), Rojo = new(0.73f, 0.227f, 0.078f), Amarillo = new(0.984f, 0.949f, 0.212f);
    static Sprite s_burbuja;

    Brasa Nueva(Sprite dibujo, Vector2 donde, Vector2 largo, float vida, Color color, int delante)
    {
        Brasa b = null;
        foreach (var x in brasas) if (!x.sr.enabled) { b = x; break; }
        if (b == null)
        {
            b = new Brasa { sr = new GameObject("Brasa").AddComponent<SpriteRenderer>() };
            if (raizEstela != null) b.sr.transform.SetParent(raizEstela, false);
            if (NubePolvo.MaterialPolvo != null) b.sr.sharedMaterial = NubePolvo.MaterialPolvo;   // sin luz: brilla
            brasas.Add(b);
        }
        b.sr.sprite = dibujo;
        b.sr.color = color;
        b.sr.sortingLayerID = sr.sortingLayerID;
        b.sr.sortingOrder = sr.sortingOrder - 1;   // detras de Obby
        b.sr.transform.SetPositionAndRotation(new Vector3(donde.x, donde.y, -0.01f * delante), Quaternion.identity);
        b.sr.transform.localScale = new Vector3(largo.x, largo.y, 1f);
        b.sr.enabled = true;
        b.vel = Vector2.zero;
        b.largo = largo;
        b.t = 0f;
        b.vida = vida;
        b.color = color;
        b.fuego = false;
        return b;
    }

    void Estela(Vector2 desde, Vector2 hasta)
    {
        const float Cada = 0.07f, Grueso = 0.2f;
        int n = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(desde, hasta) / Cada), 1, 14);
        for (int i = 1; i <= n; i++)
        {
            Vector2 p = Vector2.Lerp(desde, hasta, i / (float)n) + Random.insideUnitCircle * 0.02f;
            float antes = (n - i) / (float)n * Time.deltaTime;   // los de mas atras nacieron un poquito antes
            for (int capa = 0; capa < 2; capa++)
            {
                if (capa == 1 && i % 2 == 0) continue;
                float g = capa == 0 ? Grueso : Grueso * 0.45f;
                var b = Nueva(CinematicaTren.PixelBlanco, p, new Vector2(g, g), capa == 0 ? VidaEstela : VidaEstela * 0.5f, capa == 0 ? Naranja : Amarillo, capa + 1);
                b.fuego = true;
                b.t = antes;
                b.vel = -dashHacia * 0.4f + (InWater ? Vector2.up * 0.35f : Vector2.zero);
            }
        }
        if (Random.value < 0.6f)
            PixelVolador.Lanzar(CinematicaTren.PixelBlanco, NubePolvo.MaterialPolvo, Random.value < 0.5f ? Amarillo : Naranja, sr.sortingLayerID, sr.sortingOrder - 1,
                                hasta, Vector3.one * Random.Range(0.03f, 0.06f), -dashHacia * Random.Range(0.5f, 2f) + Vector2.up * Random.Range(1f, 2.4f), Random.Range(0.2f, 0.4f));
    }

    // Rayita de velocidad atras de Obby.
    void Raya()
    {
        Vector2 costado = new(-dashHacia.y, dashHacia.x);
        Vector2 p = (Vector2)visual.position - dashHacia * Random.Range(0.9f, 1.4f) + costado * Random.Range(-0.35f, 0.3f);
        var b = Nueva(CinematicaTren.PixelBlanco, p, new Vector2(Random.Range(0.25f, 0.5f), 1f / 32f), 0.08f, InWater ? new Color(0.61f, 0.9f, 0.91f) : new Color(0.79f, 0.85f, 0.87f), 0);
        b.sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dashHacia.y, dashHacia.x) * Mathf.Rad2Deg);
    }

    // Burbujas al salir (para atras) y al frenar (para adelante). Las mismas que hay en el nivel.
    void Burbujear(int cuantas, float adelante)
    {
        if (s_burbuja == null)
        {
            var delNivel = FindFirstObjectByType<Burbujas>();
            if (delNivel == null || delNivel.dibujo == null) return;
            s_burbuja = delNivel.dibujo;
        }
        Vector2 hacia = player.Velocity.sqrMagnitude > 1f ? player.Velocity.normalized : dashHacia == Vector2.zero ? new Vector2(player.Facing, 0f) : dashHacia;
        for (int i = 0; i < cuantas; i++)
        {
            float g = Random.Range(0.35f, 0.95f);
            var b = Nueva(s_burbuja, (Vector2)transform.position + hacia * (adelante * 0.35f) + Random.insideUnitCircle * 0.3f, new Vector2(g, g), Random.Range(0.45f, 0.9f), new Color(1f, 1f, 1f, 0.85f), 0);
            b.vel = hacia * (adelante * Random.Range(0.4f, 1.8f)) + Vector2.up * Random.Range(0.5f, 1.4f);
        }
    }

    void MoverBrasas()
    {
        foreach (var b in brasas)
        {
            if (!b.sr.enabled) continue;
            b.t += Time.deltaTime;
            float k = 1f - b.t / b.vida;
            if (k <= 0f) { b.sr.enabled = false; continue; }
            var t = b.sr.transform;
            t.position += (Vector3)(b.vel * Time.deltaTime);
            Color c = b.color;
            if (b.fuego)
            {
                float g = Mathf.Max(1f / 32f, Mathf.Round(b.largo.x * Mathf.Pow(k, 1.4f) * 32f) / 32f);   // de a pixeles enteros
                t.localScale = new Vector3(g, g, 1f);
                if (c == Naranja && k < 0.5f) c = Rojo;
                if (k < 0.25f) c.a = k * 4f;
            }
            else c.a *= Mathf.Min(1f, k * 2f);
            b.sr.color = c;
        }
    }
}
