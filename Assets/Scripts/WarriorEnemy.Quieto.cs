using UnityEngine;

// Parte de WarriorEnemy: lo que hace antes de pelear.
// - El minero del pico duerme la siesta o alumbra con el farol, y no reacciona hasta que Obby le cae cerca.
// - El caballero golpea el escudo cuando ve a Obby y Obby no se le acerca.
public partial class WarriorEnemy
{
    public enum QueHace { AlAzar, Siesta, Farol, Patrulla }

    [Header("Hasta que Obby le cae cerca (minero)")]
    [Tooltip("Al Azar = a cada uno le toca siesta, farol o patrullar, y cambia cada vez que reaparece.")]
    public QueHace queHace = QueHace.AlAzar;
    public Anim siesta;
    public Anim farol;
    [Tooltip("Durmiendo o con el farol, recien se da cuenta de que esta Obby a esta distancia.")]
    public float rangoDespertar = 3.5f;

    [Header("Desafio (caballero)")]
    [Tooltip("Golpea el escudo cuando ve a Obby y Obby no se le acerca. Vacio = no lo hace.")]
    public Anim golpeEscudo;
    [Tooltip("Segundos que persigue antes de volver a frenar para golpear el escudo.")]
    public float desafioCada = 4f;

    Anim ocupado;          // siesta o farol (null = despierto)
    bool golpeando;        // golpeando el escudo ahora
    float desafioHasta, proximoDesafio;
    Rigidbody2D rbObby;

    void ElegirOcupacion()
    {
        var q = queHace == QueHace.AlAzar ? (QueHace)Random.Range(1, 4) : queHace;
        ocupado = q == QueHace.Siesta ? siesta : q == QueHace.Farol ? farol : null;
        if (!Tiene(ocupado)) ocupado = null;
        golpeando = false;
        desafioHasta = proximoDesafio = 0f;
    }

    // Persiguiendo: le toca frenar a golpear el escudo? Los de la emboscada no: ellos hacen fila.
    bool GolpearEscudo()
    {
        if (!Tiene(golpeEscudo) || amenaza || separacion > 0f || saltoCada > 0f) return false;
        // Obby ya esta encima o viene para aca: a pelear
        if (InRange(attackRange + 1.5f) || ObbySeAcerca()) { desafioHasta = 0f; return false; }
        if (!CanAdvance()) return true;   // no puede llegar hasta Obby (un pozo, una pared): lo desafia desde ahi
        if (Time.time < desafioHasta) return true;
        if (Time.time < proximoDesafio) return false;
        desafioHasta = Time.time + AnimDuration(golpeEscudo);
        proximoDesafio = desafioHasta + desafioCada;
        return true;
    }

    bool ObbySeAcerca()
    {
        if (player == null) return false;
        if (rbObby == null) rbObby = player.GetComponent<Rigidbody2D>();
        if (rbObby == null) return false;
        float hacia = Mathf.Sign(CentroX() - player.position.x);
        return rbObby.linearVelocity.x * hacia > 1f;
    }
}
