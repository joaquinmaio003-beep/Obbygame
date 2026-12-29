using UnityEngine;

// Parte de WarriorEnemy: la HORDA de la emboscada (Emboscada.Piedras.cs).
// - Espia desde atras de una piedra y salta por arriba.
// - Corre a Obby con la espada en alto.
// - Cuando Obby se escapo, llega hasta la cornisa y se queda ahi amenazandolo.
public partial class WarriorEnemy
{
    [Header("Horda (emboscada)")]
    [Tooltip("Corriendo a Obby con la espada en alto. Vacio = camina revoleando la espada.")]
    public Anim carga;
    [Tooltip("Parado, amenazando con la espada.")]
    public Anim grito;

    const float EspiaHundido = 0.95f;   // cuanto mas abajo del borde de la piedra tiene los pies mientras espia

    bool escondido;     // atras de la piedra: no hace nada
    bool vigila;        // en la cornisa, amenazando (ver QuedarseAmenazando)

    /// <summary>Atras de una piedra: no se lo ve ni hace nada. 'borde' = altura de arriba de la piedra.</summary>
    public void Esconderse(float borde, int orden)
    {
        escondido = true;
        FacePlayer();
        ApoyarEn(borde);
        PonerDelante(true);      // al saltar vuelve solo a su orden de siempre, cuando ya paso por arriba
        sr.sortingOrder = orden;
        sr.enabled = false;
        if (alertIcon != null) alertIcon.SetActive(false);
    }

    /// <summary>Se asoma a espiar: k va de 0 (una mano) a 1 (la cabeza entera, mirando).</summary>
    public void Espiar(float k)
    {
        if (!escondido || !Tiene(trepa)) return;
        sr.enabled = true;
        sr.sprite = trepa.frames[Mathf.Clamp((int)(k * 5f), 0, Mathf.Min(4, trepa.frames.Length - 1))];
    }

    /// <summary>Salta por arriba de la piedra y cae adelante. 'altura' desde donde esta escondido, 'avance' en unidades.</summary>
    public void SaltarLaPiedra(float altura, float avance)
    {
        if (!escondido) return;
        escondido = false;
        sr.enabled = true;
        transform.position += Vector3.down * EspiaHundido;   // el cuerpo ya estaba ahi: en el dibujo de espiar va mas abajo
        FacePlayer();
        fallVel = -Mathf.Sqrt(2f * fallGravity * altura);
        aireVelX = dir * avance / (2f * Mathf.Sqrt(2f * altura / fallGravity));
        enElAire = true;
        if (Tiene(cae)) SetAnim(cae);
    }

    /// <summary>
    /// Obby se escapo: corre a 'velocidad' hasta la cornisa (o hasta el que tiene adelante) y se queda amenazandolo.
    /// Si Obby vuelve, le pega como siempre.
    /// </summary>
    public void QuedarseAmenazando(float velocidad, float distancia)
    {
        if (muerto || retirada) return;
        vigila = true;
        amenaza = true;
        chaseSpeed = Mathf.Max(chaseSpeed, velocidad);
        separacion = distancia;
        saltoCada = 0f;
        quietoHasta = 0f;
        sleepDistance = 25f;   // con Obby ya lejos, se pausa
    }

    // Lo de la horda que se ve ahora (null = lo comun).
    Anim AnimHorda()
    {
        if (!amenaza || (!atento && !porDelante) || !Tiene(carga)) return null;
        if (enElAire) return porDelante && Tiene(cae) ? cae : carga;
        if (Mathf.Abs(rb.linearVelocity.x) > 0.05f) return carga;
        // pegado a Obby no amenaza: ahi cada espadazo que se ve es uno de verdad
        return Tiene(grito) && (vigila || Time.time < quietoHasta || !InRange(attackRange + 1.5f)) ? grito : null;
    }

    // Cada uno arranca en un cuadro distinto: si no, corren y amenazan todos iguales, como un espejo.
    void PonerAnim(Anim a)
    {
        if (a == current) return;
        SetAnim(a);
        if ((a == carga || a == grito) && Tiene(a)) frame = Random.Range(0, a.frames.Length);
    }
}
