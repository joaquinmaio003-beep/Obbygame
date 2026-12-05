using UnityEngine;

// Parte de EnemigoSierra: caja de golpe, romper adelante y el piso "pisable" (las rocas cuentan como
// piso solo si las tiene debajo). Lo demas del piso y las paredes esta en EnemigoBase.Sensores.cs
public partial class EnemigoSierra
{
    // Piso "pisable": como GroundRayNoBox, pero una roca/rompible SI cuenta como piso
    // cuando su superficie esta a la altura de los pies o mas abajo (o sea, cuando venis
    // cayendo desde arriba). Si esta mas alta que los pies, la ignora y la rompe de frente.
    RaycastHit2D GroundRayPisable(Vector2 origin, Vector2 dir, float dist, float feetY)
    {
        int n = Physics2D.Raycast(origin, dir, GroundFilter(), s_hitBuf, dist);
        RaycastHit2D best = default; float bestD = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = s_hitBuf[i];
            if (h.collider == null) continue;
            if (h.distance <= 0.0001f) continue;   // el rayo arranco DENTRO del collider: Unity
                                                   // devuelve el propio origen como punto y el
                                                   // snap lo mandaba volando para arriba

            bool rompible = h.collider.GetComponentInParent<PushableBox>() != null
                         || h.collider.GetComponentInParent<Destructible>() != null;
            if (rompible && h.point.y > feetY + 0.1f) continue;   // esta a su altura: la parte, no se le sube

            if (h.distance < bestD) { bestD = h.distance; best = h; }
        }
        return best;
    }


    // Caja de golpe delante del enemigo: mas fiable que medir distancia, porque cubre
    // el alto del cuerpo + un extra arriba (para el que salta) y todo el frente.
    // ¿Obby esta dentro de la caja de golpe? Cubre el cuerpo del enemigo, un poco hacia
    // adelante (attackRange) y hacia arriba (attackUpReach), asi tambien alcanza al que
    // salta o esta parado en una roca.
    bool PlayerEnCajaDeGolpe()
    {
        if (col == null) return false;
        if (playerHealth != null && playerHealth.EstaMuerto) return false;   // muerto: no le sigue serruchando el cuerpo
        Bounds b = col.bounds;

        float ancho = b.size.x + attackRange;
        float alto  = b.size.y + attackUpReach;
        Vector2 centro = new Vector2(
            b.center.x + dir * (ancho - b.size.x) * 0.5f,   // corrido hacia donde mira
            b.center.y + attackUpReach * 0.5f);             // un poco mas arriba

        var f = new ContactFilter2D();
        f.NoFilter();
        f.useTriggers = false;   // Obby tiene collider solido

        int n = Physics2D.OverlapBox(centro, new Vector2(ancho, alto), 0f, f, s_colBuf);
        for (int i = 0; i < n; i++)
        {
            if (s_colBuf[i] == null) continue;
            if (s_colBuf[i].GetComponentInParent<PlayerController2D>() != null) return true;
        }
        return false;
    }
    // ---- romper obstaculos ----

    // ¿Hay algo ROMPIBLE justo adelante? (arbol, roca, pinchos con el componente Destructible)
    // Devuelve el GameObject rompible que tenga justo adelante: algo con Destructible
    // (arbol, pincho) o una roca empujable (PushableBox). Si no hay nada, null.
    GameObject RompibleAdelante()
    {
        if (col == null) return null;
        Bounds b = col.bounds;

        var f = new ContactFilter2D();
        f.NoFilter();
        f.useTriggers = true;   // sirve tanto si el obstaculo es solido como trigger

        float largo = b.extents.x + breakRange;
        int n = Physics2D.Raycast(b.center, new Vector2(dir, 0f), f, s_hitBuf, largo);
        for (int i = 0; i < n; i++)
        {
            var c = s_hitBuf[i].collider;
            if (c == null) continue;

            var d = c.GetComponentInParent<Destructible>();
            if (d != null) return d.gameObject;

            var caja = c.GetComponentInParent<PushableBox>();   // la roca grande tambien la parte
            if (caja != null) return caja.gameObject;
        }
        return null;
    }

    // Parte lo que tenga adelante (si es algo rompible).
    void RomperAdelante()
    {
        var go = RompibleAdelante();
        if (go == null) return;

        var d = go.GetComponent<Destructible>();
        if (d != null) { d.Break(); return; }

        go.SetActive(false);   // la roca empujable se parte (se apaga para poder volver en el checkpoint)
    }

    // Pared de VERDAD adelante. Lo rompible NO cuenta como pared: en vez de girarse,
    // se le planta adelante y lo parte para seguir avanzando.
    bool ParedRealAdelante(Vector2 origen, Vector2 dirv, float dist)
    {
        int n = Physics2D.Raycast(origen, dirv, GroundFilter(), s_hitBuf, dist);
        for (int i = 0; i < n; i++)
        {
            var c = s_hitBuf[i].collider;
            if (c == null) continue;
            if (c.GetComponentInParent<Destructible>() != null) continue;   // lo rompe, no lo esquiva
            if (c.GetComponentInParent<PushableBox>() != null) continue;    // la roca grande tambien la parte
            if (EsPendienteCaminable(s_hitBuf[i])) continue;                // es una cuesta: la sube caminando
            return true;
        }
        return false;
    }

    // El piso debajo: la roca cuenta como piso solo si la tiene DEBAJO de los pies (cayo encima)
    protected override RaycastHit2D RayoPiso(Vector2 origen, float largo, float pies)
    {
        return GroundRayPisable(origen, Vector2.down, largo, pies);
    }

    // ¿Puede seguir caminando hacia 'dir'? Detecta pared/escalon alto y precipicio,
    // PERO deja bajar y subir pendientes (colinas). Lo rompible no es obstaculo: lo parte.
    protected override bool CanAdvance()
    {
        Bounds b = col.bounds;
        float ahead = b.extents.x + wallCheckMargin;
        Vector2 wdir = new Vector2(dir, 0f);

        // pared vertical alta justo adelante -> girar. OJO: lo ROMPIBLE no cuenta como pared,
        // asi se le planta adelante y lo parte en vez de darse vuelta.
        Vector2 wallEye = new Vector2(b.center.x, b.min.y + maxStepHeight + 0.05f);
        if (ParedRealAdelante(wallEye, wdir, ahead + 0.05f)) return false;

        // buscar el piso adelante: desde un poco arriba del pie hacia abajo.
        // si hay piso dentro de [subida tolerable .. bajada tolerable] -> puede avanzar (pendiente incluida)
        Vector2 probe = new Vector2(b.center.x + dir * (ahead + 0.05f), b.min.y + maxStepHeight);
        // persiguiendo se anima a bajar mucho mas (se tira a buscarte de las plataformas)
        float len = maxStepHeight + (persiguiendo ? chaseDropHeight : maxDropHeight);
        RaycastHit2D hit = GroundRayPisable(probe, Vector2.down, len, b.min.y);
        return hit.collider != null; // no hay piso dentro del alcance -> precipicio -> girar
    }

    // Apoyarse en el piso o CAER con gravedad de verdad (acelerando, no de golpe).
    protected override void SnapToGround()
    {
        if (SuperficieDebajo(out float superficieY))
        {
            if (enElAire) Sonidos.PlayEn(landSound, "sierra_aterriza", transform.position, Sonidos.EnPantalla);   // golpe al aterrizar
            enElAire = false;
            fallVel = 0f;
            float pivotToFoot = transform.position.y - col.bounds.min.y;
            float y = superficieY + pivotToFoot;
            // saliendo de un escondite mas bajo que el piso: sube de a poco, no aparece de golpe arriba
            if (embistiendo && SubidaSuave > 0f && y > transform.position.y)
                y = Mathf.MoveTowards(transform.position.y, y, SubidaSuave * Time.fixedDeltaTime);
            transform.position = new Vector3(transform.position.x, y, transform.position.z);
            return;
        }
        Caer(Vector3.zero);
    }
}
