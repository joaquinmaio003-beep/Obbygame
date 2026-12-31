using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// LA RED DE PESCA: lo que tira Obby abajo del agua, en vez de piedras. Es la red del bote donde cayo al tirarse del
/// tren. Encierra unos segundos al enemigo que toca; despues el enemigo la rompe y vuelve a atacar como siempre.
/// Sale para donde esta nadando (o para donde mira). Tira una sola y tarda en tener lista otra: en el lugar de las
/// piedras del HUD se ve RED cuando esta lista, o los segundos que faltan.
///
/// Al que esta en la red lo puede agarrar con la E y tirarlo contra otros (ver RedDePesca.Agarre.cs).
///
/// Va en el Player, solo en los niveles de agua. BajoElAgua se la da cuando Obby termina de desenredarse.
/// </summary>
[RequireComponent(typeof(PlayerController2D))]
public partial class RedDePesca : MonoBehaviour
{
    [Header("Dibujos")]
    [Tooltip("Volando (abierta, mirando a la derecha).")]
    public Sprite abierta;
    [Tooltip("Con alguien adentro.")]
    public Sprite cerrada;

    [Header("Tiro")]
    [Tooltip("Segundos que tarda en tener lista otra red.")]
    public float recarga = 10f;
    [Tooltip("Segundos que queda atrapado el enemigo.")]
    public float segundosAtrapado = 4f;
    [Tooltip("Segundos que Obby lo puede llevar agarrado. Si no lo tira antes, rompe la red y se escapa.")]
    public float segundosLlevandolo = 5f;
    public float velocidad = 12f;
    [Tooltip("Hasta donde llega, en unidades.")]
    public float alcance = 8f;
    [Tooltip("Tamano de la red volando (1 = como el dibujo).")]
    public float tamano = 1f;

    [Header("Sonidos (vacio = los de fabrica)")]
    public AudioClip tirar;
    public AudioClip atrapa;
    public AudioClip seRompe;
    [Tooltip("Al agarrar con la E al que esta en la red.")]
    public AudioClip agarra;
    [Tooltip("Al tirarlo.")]
    public AudioClip lanza;
    [Tooltip("Cuando el que tiro le pega a otro enemigo.")]
    public AudioClip golpe;

    PlayerController2D controller;
    PlayerAnimator animator;
    HUD hud;
    InputAction atacar;
    float falta;                      // segundos para la proxima
    int mostrado = int.MinValue;

    /// <summary>Ya tiene la red en la mano. Hasta que no se desenreda, no.</summary>
    public bool LaTiene { get; set; } = true;

    void Awake()
    {
        controller = GetComponent<PlayerController2D>();
        animator = GetComponent<PlayerAnimator>();
        var piedras = GetComponent<RockThrower>();
        if (piedras != null) piedras.enabled = false;   // abajo del agua no tira piedras
        hud = FindFirstObjectByType<HUD>();
        if (hud != null) hud.rockThrower = null;         // ese lugar del HUD ahora es de la red
        atacar = InputSystem.actions != null ? InputSystem.actions.FindAction("Attack") : null;
        atacar?.Enable();
    }

    void Update()
    {
        if (falta > 0f) falta -= Time.deltaTime;
        Mostrar();
        if (AgarreUpdate()) return;   // tiene las manos ocupadas
        if (!LaTiene || falta > 0f || atacar == null || !atacar.WasPressedThisFrame()) return;
        if (!controller.enabled || controller.ControlBloqueado) return;   // muerto o en una cinematica

        falta = recarga;
        Vector2 hacia = controller.DireccionNado;
        hacia = hacia.sqrMagnitude > 0.05f ? hacia.normalized : new Vector2(controller.Facing, 0f);
        animator.PlayTirarRed();
        StartCoroutine(Soltar(hacia));
    }

    // toma envion y la suelta cuando estira el brazo
    IEnumerator Soltar(Vector2 hacia)
    {
        yield return new WaitForSeconds(PlayerAnimator.DemoraRed);
        if (!controller.enabled) { falta = 0f; yield break; }   // justo se murio: no la gasta
        RedVoladora.Tirar(this, (Vector2)transform.position + hacia * 0.8f, hacia, animator.Dibujo);
        Sonidos.Play(tirar, "red_tira");
    }

    void Mostrar()
    {
        if (hud == null || hud.rocksText == null) return;
        int va = !LaTiene ? -1 : Mathf.Max(0, Mathf.CeilToInt(falta));
        if (va == mostrado) return;
        mostrado = va;
        hud.rocksText.text = va < 0 ? "" : va == 0 ? "RED" : va.ToString();
    }
}
