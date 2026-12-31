using System.Collections.Generic;
using UnityEngine;

// El tiburoncito y el pez naranja se comen a los chiquitos (pasa uno por vez). Sale de frente a un cardumen, lo persigue con la boca abierta y se los va
// tragando de a uno (todo esto pasa en el fondo). Los chiquitos se abren para escaparle.
// Cuando el cardumen vuelve a pasar, esta completo de nuevo.
public partial class PecesDelFondo
{
    [Header("Caza (solo el que tiene 'Muerde')")]
    [Tooltip("Cuantos se come como mucho cada vez que pasa. 0 = no come.")]
    public int seCome = 3;
    [Tooltip("A que distancia los chiquitos le tienen miedo.")]
    public float asusta = 3.4f;

    const float FpsMordida = 9f;
    const int CuadroTraga = 4;          // cuando cierra la boca
    static readonly Vector2 Boca = new Vector2(0.55f, 0f);   // desde el medio del pez, mirando a la derecha

    static readonly List<PecesDelFondo> s_todos = new();
    void OnEnable() { s_todos.Add(this); }
    void OnDisable() { s_todos.Remove(this); }

    const float Adelante = -0.1f;       // el grande tapa al chiquito: se ve como se le mete en la boca
    bool Cazador => seCome > 0 && muerde != null && muerde.Length > CuadroTraga;
    bool SonChiquitos => !Cazador && nada != null && nada.Length > 0 && nada[0].bounds.size.x < 1.4f;
    bool ALaVista => peces != null && espera <= 0f;

    Pez presa;
    float mordidaDesde = -1f, proximaCaza, paciencia = 20f;
    int comidos;

    bool Mordiendo => mordidaDesde >= 0f;
    int CuadroMordida => (int)((Time.time - mordidaDesde) * FpsMordida);

    // Un cardumen de chiquitos que recien esta entrando: asi se lo cruza por el medio de la pantalla.
    static PecesDelFondo Cardumen()
    {
        foreach (var c in s_todos) if (c.SonChiquitos && c.ALaVista && c.x * c.dir < -5f) return c;
        return null;
    }

    // Si no hay a quien comerse, espera un poco mas antes de pasar.
    bool EsperaPresas()
    {
        if (Cazador) foreach (var c in s_todos) if (c != this && c.Cazador && c.ALaVista) { espera = 0.4f; return true; }   // esta cazando el otro
        if (!Cazador || paciencia <= 0f || Cardumen() != null) { paciencia = 20f; return false; }
        paciencia -= 0.4f;
        espera = 0.4f;
        return true;
    }

    void SalirACazar()
    {
        comidos = 0;
        presa = null;
        mordidaDesde = -1f;
        var c = Cardumen();
        if (c == null) return;
        dir = -c.dir;
        y = c.y;
    }

    // Devuelve cuanto se apura. Mueve al pez para arriba, para abajo y para adelante hasta la presa.
    float Cazar()
    {
        var yo = peces[0];
        float dt = Time.deltaTime;
        // al dar el tarascon se lo mete cada vez mas adentro: cuando cierra la boca ya no asoma nada
        float hondo = Mordiendo ? Mathf.Lerp(Boca.x, 0.25f, (CuadroMordida - 1) / 2f) : Boca.x;
        Vector2 boca = (Vector2)yo.sr.transform.position + new Vector2(hondo * dir, Boca.y);

        if (Mordiendo)
        {
            int k = CuadroMordida;
            if (presa != null)
            {
                Vector2 d = (Vector2)presa.sr.transform.position - boca;
                if (k > 0) x += Mathf.Clamp(d.x, -3.8f * dt, 3.8f * dt);   // el tarascon: entra cuando la boca esta mas abierta
                y += Mathf.Clamp(d.y, -5f * dt, 5f * dt);
                if (k >= CuadroTraga)
                {
                    if (d.sqrMagnitude < 0.8f)
                    {
                        presa.comido = true;
                        presa.sr.enabled = false;
                        comidos++;
                        Burbujear((Vector2)yo.sr.transform.position + new Vector2(0.8f * dir, 0f));
                    }
                    presa = null;
                }
            }
            if (k >= muerde.Length) { mordidaDesde = -1f; proximaCaza = Time.time + 0.3f; yo.muerdeEn = Time.time + Random.Range(3f, 5f); }
            return 0.6f;
        }

        if (comidos >= seCome || Time.time < proximaCaza) return 1f;
        presa = MasCerca(boca, out float lejos);
        if (presa == null) return 1f;
        float dy = presa.sr.transform.position.y - boca.y;
        y += Mathf.Clamp(dy, -2f * dt, 2f * dt);
        if (lejos < 2.2f) mordidaDesde = Time.time;
        return 1.6f;
    }

    // El chiquito mas cercano que tiene adelante.
    Pez MasCerca(Vector2 boca, out float lejos)
    {
        Pez mejor = null;
        lejos = 6f;
        foreach (var c in s_todos)
        {
            if (!c.SonChiquitos || !c.ALaVista) continue;
            foreach (var p in c.peces)
            {
                if (p.comido) continue;
                Vector2 d = (Vector2)p.sr.transform.position - boca;
                if (d.x * dir < 0.1f || Mathf.Abs(d.y) > 3f || d.magnitude >= lejos) continue;
                lejos = d.magnitude;
                mejor = p;
            }
        }
        return mejor;
    }

    // Los chiquitos: si tienen al grande cerca se abren para los costados y se apuran.
    float Asustarse()
    {
        if (!SonChiquitos) return 1f;
        float dt = Time.deltaTime, apuro = 1f;
        PecesDelFondo malo = null;
        foreach (var c in s_todos) if (c.Cazador && c.ALaVista) { malo = c; break; }
        int capa = malo != null ? Mathf.Min(orden, malo.orden) : orden;   // siempre atras del que se los come
        foreach (var p in peces)
        {
            p.sr.sortingOrder = capa;
            Vector2 quiere = Vector2.zero;
            float rapido = 0.9f;   // vuelve tranquilo a su lugar
            if (malo != null && malo.presa != p)   // al que ya eligio no le da tiempo
            {
                Vector2 d = p.sr.transform.position - malo.peces[0].sr.transform.position;
                float cerca = malo.asusta - d.magnitude;
                if (cerca > 0f)
                {
                    quiere = p.corrido + new Vector2(d.x * 0.3f, d.y >= 0f ? 1f : -1f).normalized * cerca;
                    quiere = Vector2.ClampMagnitude(quiere, 2.2f);
                    rapido = 2.6f;
                    apuro = 1.4f;
                }
            }
            p.corrido = Vector2.MoveTowards(p.corrido, quiere, rapido * dt);
        }
        return apuro;
    }

    // Unas burbujitas al tragar (el dibujo de las burbujas del nivel).
    static Sprite s_burbuja;
    void Burbujear(Vector2 donde)
    {
        if (s_burbuja == null)
        {
            var delNivel = FindFirstObjectByType<Burbujas>();
            if (delNivel == null) return;
            s_burbuja = delNivel.dibujo;
        }
        for (int i = 0; i < 4; i++)
            NubePolvo.Lanzar(s_burbuja, donde + Random.insideUnitCircle * 0.3f, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.7f, 1.4f)), 0.7f, 0.4f, Random.Range(0.6f, 1.1f), 0.6f, 0, orden + 1);
    }
}
