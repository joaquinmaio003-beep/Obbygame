using UnityEngine;

// La roca suelta, sin nadie abajo: baja meciendose y, si pega en una piedra o en el moai, rebota como abajo del agua.
public partial class RocasQueCaen
{
    const int MaxRebotes = 9;
    static readonly RaycastHit2D[] s_toque = new RaycastHit2D[1];

    // Devuelve false si se rompio.
    bool Soltarse(Roca k, float dt)
    {
        k.vy = Mathf.MoveTowards(k.vy, -k.vel, 3.4f * dt);   // el agua: sube poquito y vuelve a hundirse despacio
        k.vx = Mathf.MoveTowards(k.vx, 0f, 0.8f * dt);
        var p = new Vector2(k.x, k.y);
        var paso = new Vector2(k.vx + Mathf.Cos(Time.time * 1.3f + k.fase) * 1.3f * k.vaiven, k.vy) * dt;
        float largo = paso.magnitude;

        if (k.y < desdeY - 1.6f && largo > 0f)   // el borde de arriba del mar no cuenta
        {
            var filtro = new ContactFilter2D { useLayerMask = true, layerMask = piso, useTriggers = false };
            var forma = new Vector2(k.r * 1.8f, k.bajo * 1.8f);
            if (Physics2D.CapsuleCast(p, forma, CapsuleDirection2D.Horizontal, 0f, paso / largo, filtro, s_toque, largo + 0.02f) > 0)
            {
                var h = s_toque[0];
                Vector2 n = h.normal, donde = h.point;
                if (h.distance <= 0.0001f)   // ya lo estaba tocando (le empujaron el moai encima): sale para afuera
                {
                    donde = h.collider.ClosestPoint(p);
                    n = p - donde;
                    if (n.sqrMagnitude < 0.0001f) { TocarFondo(k, p); return false; }
                    n.Normalize();
                    p += n * 0.04f;
                }
                else p += paso / largo * Mathf.Max(0f, h.distance - 0.02f);
                k.x = p.x;
                k.y = p.y;
                if ((n.y > 0.5f && donde.y < Fondo + 0.7f) || k.rebotes >= MaxRebotes) { TocarFondo(k, p); return false; }
                Rebotar(k, p, donde, n);
                return true;
            }
        }
        k.x += paso.x;
        k.y += paso.y;
        return true;
    }

    void Rebotar(Roca k, Vector2 p, Vector2 donde, Vector2 n)
    {
        if (n.y > 0.5f)   // cayo arriba de algo
        {
            float lado = Mathf.Abs(n.x) > 0.25f ? Mathf.Sign(n.x) : Mathf.Abs(k.vx) > 0.3f ? Mathf.Sign(k.vx) : Salida(k, p);
            k.vx = lado * Random.Range(1.7f, 2.3f);
            k.vy = Random.Range(1.1f, 1.5f) * Mathf.Pow(0.85f, k.rebotes);   // cada rebote, mas bajito
            k.gira = lado * Random.Range(90f, 130f);                         // rueda para donde va
        }
        else   // de costado, o contra un techo
        {
            if (Mathf.Abs(n.x) > 0.3f) k.vx = Mathf.Sign(n.x) * Mathf.Max(0.8f, Mathf.Abs(k.vx) * 0.6f);
            if (n.y < -0.3f) k.vy = Mathf.Min(k.vy, 0f);
        }
        if (Time.time - k.ultimoGolpe < 0.15f) return;   // el mismo golpe
        k.ultimoGolpe = Time.time;
        k.rebotes++;
        Sonidos.PlayEn(null, "roca_golpe_agua", p, Sonidos.EnPantalla, 0.45f);
        for (int i = 0; i < 3; i++)
            NubePolvo.Lanzar(null, donde, new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(0.1f, 0.5f)), 0.15f, 0.45f, 0.5f, 0.5f, 0, 3);
    }

    // Para que lado se termina antes la piedra donde cayo.
    float Salida(Roca k, Vector2 p)
    {
        float azar = Random.value < 0.5f ? 1f : -1f;
        for (float d = 0.5f; d <= 9f; d += 0.5f)
            for (int i = 0; i < 2; i++)
            {
                float lado = i == 0 ? azar : -azar;
                if (Physics2D.Raycast(p, new Vector2(lado, 0f), d, piso).collider != null) continue;   // por ahi hay pared
                if (Physics2D.Raycast(p + new Vector2(lado * d, 0f), Vector2.down, k.bajo + 1f, piso).collider == null) return lado;
            }
        return azar;
    }
}
