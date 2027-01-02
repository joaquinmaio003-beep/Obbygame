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
    public bool Nadando
    {
        get => nadando;
        set { if (nadando != value) { nadando = value; CuerpoDeNado(value); } }
    }
    bool nadando;

    // Nadando va acostado: es mas ancho que parado. Con el cuerpo finito de caminar, al girar pegado a una piedra se le
    // metia medio dibujo adentro. El dibujo va centrado en este cuerpo (ver PlayerAnimator.CorridoNadando).
    static readonly Vector2 TamanoNadando = new Vector2(0.84f, 0.76f), CentroNadando = new Vector2(0f, 0.02f);
    Vector2 tamanoParado, centroParado;

    void CuerpoDeNado(bool nada)
    {
        if (!TryGetComponent(out BoxCollider2D caja)) return;
        if (nada) { tamanoParado = caja.size; centroParado = caja.offset; }
        caja.size = nada ? TamanoNadando : tamanoParado;
        caja.offset = nada ? CentroNadando : centroParado;
    }
    /// <summary>Piloto automatico nadando: para arriba (1) o para abajo (-1). Va junto con MoverSolo.</summary>
    public float MoverSoloY { get; set; }

    /// <summary>Para donde esta nadando (lo que aprieta el jugador, o el piloto automatico).</summary>
    public Vector2 DireccionNado => nadoInput;

    /// <summary>Lleva algo pesado: se va para abajo a esta velocidad mientras no nade para arriba. 0 = nada normal.</summary>
    public float Hundimiento { get; set; }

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
            vel = Vector2.MoveTowards(vel, nadoInput * swimSpeed + Vector2.down * Hundimiento, cambio * Time.fixedDeltaTime);
        }
        rb.linearVelocity = vel;

        // empujando un moai: nadando de costado contra el (lo mueve PushableBox, igual que a la roca de tierra)
        if (empujonTimer <= 0f && Mathf.Abs(nadoInput.x) > 0.1f) isPushing = BoxAhead(nadoInput.x > 0f ? 1 : -1);
    }
}
