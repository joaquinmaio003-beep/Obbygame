using UnityEngine;

// Parte de PlayerController2D: NADAR (los niveles de abajo del agua). Como en la version vieja del juego: se
// mueve en las 8 direcciones, sin gravedad. Espacio tambien sube. El dash sale para donde esta nadando.
// Lo prende BajoElAgua. Las demas variables y el Update estan en PlayerController2D.cs
public partial class PlayerController2D
{
    [Header("Nadar (niveles de agua)")]
    [Tooltip("Velocidad nadando.")]
    public float swimSpeed = 6f;
    [Tooltip("Que tan rapido agarra velocidad.")]
    public float swimAcceleration = 45f;
    [Tooltip("Que tan rapido frena al soltar. Mas bajo = se desliza mas.")]
    public float swimDeceleration = 28f;

    /// <summary>Esta abajo del agua: nada en vez de caminar y saltar.</summary>
    public bool Nadando { get; set; }
    /// <summary>Piloto automatico nadando: para arriba (1) o para abajo (-1). Va junto con MoverSolo.</summary>
    public float MoverSoloY { get; set; }

    /// <summary>Para donde esta nadando (lo que aprieta el jugador, o el piloto automatico).</summary>
    public Vector2 DireccionNado => nadoInput;

    Vector2 nadoInput, dashNado;

    void LeerNado(Vector2 direccion, bool conControl)
    {
        if (!Nadando) return;
        nadoInput = conControl ? direccion : new Vector2(MoverSolo, MoverSoloY);
        if (conControl && jumpAction != null && jumpAction.IsPressed()) nadoInput.y = 1f;
        nadoInput = Vector2.ClampMagnitude(nadoInput, 1f);   // en diagonal no va mas rapido
    }

    // El dash abajo del agua: en las 8 direcciones. Sin apretar nada, para donde mira.
    void DashNadando()
    {
        if (dashNado == Vector2.zero) dashNado = nadoInput.sqrMagnitude > 0.05f ? nadoInput.normalized : new Vector2(dashDir, 0f);
        dashTimer -= Time.fixedDeltaTime;
        rb.linearVelocity = dashNado * dashSpeed;
        if (dashTimer > 0f) return;
        isDashing = false;
        dashGraceTimer = dashInvulnGrace;
        dashNado = Vector2.zero;
        rb.linearVelocity = Vector2.ClampMagnitude(rb.linearVelocity, swimSpeed);   // sale del dash nadando, sin patinar
    }

    void Nadar()
    {
        if (isDashing) { DashNadando(); return; }
        isGrounded = false;
        isPushing = false;
        isWallSliding = wasWallSliding = false;
        wallContact = 0;
        coyoteCounter = bufferCounter = 0f;

        Vector2 vel = rb.linearVelocity;
        if (empujonTimer > 0f)   // un golpe lo mando para atras
        {
            empujonTimer -= Time.fixedDeltaTime;
            vel = Vector2.MoveTowards(vel, Vector2.zero, 8f * Time.fixedDeltaTime);
        }
        else
        {
            float cambio = nadoInput.sqrMagnitude > 0.01f ? swimAcceleration : swimDeceleration;
            vel = Vector2.MoveTowards(vel, nadoInput * swimSpeed, cambio * Time.fixedDeltaTime);
        }
        rb.linearVelocity = vel;
    }
}
