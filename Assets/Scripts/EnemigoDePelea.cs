using UnityEngine;

/// <summary>
/// Los que PERSIGUEN Y PEGAN heredan de aca (el guerrero, la sierra y los del agua): sus velocidades, a que distancia
/// te ven y te pegan, cada cuanto, el aviso y el sonido. Todo lo demas (vision, stun, muerte, piso) esta en EnemigoBase.
/// El que pega caminando por el piso hereda de EnemigoDeEspada, que agrega un poco mas.
/// Cada uno pone sus propios valores en su constructor: son los que trae al agregarlo a un objeto nuevo.
/// No va en ningun objeto.
/// </summary>
public abstract class EnemigoDePelea : EnemigoBase
{
    [Header("Ataque")]
    public Anim attack;
    [Tooltip("Al pegar. Vacio = el de fabrica (el que tiene).")]
    public AudioClip attackSound;
    [Tooltip("Color con el que titila antes de pegar (aviso para esquivar).")]
    public Color attackWarnColor = new Color(1f, 0.45f, 0.45f, 1f);
    [Tooltip("Distancia a la que te detecta. Saltar no te saca del rango.")]
    public float detectRange = 6f;
    [Tooltip("Distancia a la que arranca el golpe (en la sierra, cuanto llega adelante desde el borde del cuerpo).")]
    public float attackRange = 1.3f;
    [Tooltip("Segundos entre un golpe y el siguiente.")]
    public float attackCooldown = 1.2f;

    [Header("Movimiento")]
    [Tooltip("Velocidad tranquilo, patrullando.")]
    public float patrolSpeed = 1.5f;
    [Tooltip("Velocidad persiguiendote.")]
    public float chaseSpeed = 2.8f;
}

/// <summary>
/// Los que pegan parados en el PISO (el guerrero y la sierra): ademas, cuanto tarda el golpe y hasta que altura te alcanzan.
/// </summary>
public abstract class EnemigoDeEspada : EnemigoDePelea
{
    [Tooltip("Tiempo de la anim antes de que el golpe pegue.")]
    public float attackWindup = 0.3f;
    [Tooltip("Si Obby esta mas alto que esto (ej: colgado de una pared), no lo persigue ni gira debajo.")]
    public float maxReachHeight = 2.5f;

    protected bool isAttacking;
    protected float attackCdTimer;

    protected override bool Atacando => isAttacking;
    protected override void CortarAtaque() { isAttacking = false; sr.color = colorBase; }   // por si lo agarro en medio del amague

    /// <summary>Obby esta a una altura que puede alcanzar (no colgado arriba de una pared).</summary>
    protected bool Reachable()
    {
        if (player == null) return false;
        return player.position.y - col.bounds.center.y <= maxReachHeight;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
