using UnityEngine;

// Parte de WarriorEnemy: apoyarse en el piso con saltitos y entradas a traves del techo.
// Lo demas del piso y las paredes esta en EnemigoBase.Sensores.cs
public partial class WarriorEnemy
{
    protected override void SnapToGround()
    {
        float dt = Time.fixedDeltaTime;
        Bounds b = col.bounds;

        // saliendo de un techo (emboscada): hasta que todo el cuerpo quede por debajo no busca piso
        bool atravesando = b.max.y > atravesarHastaY;
        if (!atravesando) atravesarHastaY = float.PositiveInfinity;
        // ya paso el techo (cayendo) o ya dejo de subir (saltando desde abajo): vuelve a su orden de dibujo
        if (porDelante && !atravesando && fallVel >= 0f) PonerDelante(false);

        // Subiendo (saltito) tampoco busca piso. Y en el aire aterriza recien cuando los pies LLEGAN
        // al piso: si no, un saltito bajito se cortaba en lo mas alto, porque el piso ya estaba
        // dentro del alcance del apoyo.
        if (!atravesando && fallVel >= 0f && SuperficieDebajo(out float superficieY)
            && (!enElAire || b.min.y - superficieY <= fallVel * dt + 0.03f))
        {
            enElAire = false;
            fallVel = 0f;
            aireVelX = 0f;
            ApoyarEn(superficieY);
            return;
        }

        // nada abajo: se cae acelerando. En un saltito avanza mientras esta en el aire, salvo que
        // tenga adelante una pared u otro guerrero.
        float costado = 0f;
        if (aireVelX != 0f)
        {
            var ojo = new Vector2(b.center.x, b.min.y + maxStepHeight + 0.05f);
            var hacia = new Vector2(Mathf.Sign(aireVelX), 0f);
            MirarFila(out bool frenar, out _);
            if (ParedAdelante(ojo, hacia, b.extents.x + Mathf.Abs(aireVelX) * dt + 0.05f, false) || frenar) aireVelX = 0f;
            else costado = aireVelX * dt;
        }
        Caer(new Vector3(costado, 0f, 0f));
    }
}
