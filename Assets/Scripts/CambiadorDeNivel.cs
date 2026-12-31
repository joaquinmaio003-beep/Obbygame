using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Cambiador de nivel (la meta). Cuando Obby toca este cuadradito la pantalla se funde a negro,
/// se carga el nivel siguiente y aparece con otro fundido. Mientras funde, Obby SIGUE SOLO para el lado que
/// venia (nunca se queda parado): corre si hay lugar y afloja si adelante hay una pared o un pozo. Sin pantalla de carga. Si no hay nivel siguiente en la lista de escenas, reinicia este.
///
/// Setup: arrastra el prefab Prefab/PasarDeNivel al final del nivel (o un objeto con un
/// Collider2D en Is Trigger + este script). En la escena se ve como un recuadro verde. Los
/// niveles tienen que estar en File > Build Profiles > Scene List, en orden (nivel 1, nivel 2...).
///
/// Para mas adelante: Loading Text / Min Loading Time dejan algo en el medio mientras carga, y
/// Celebrate Time hace que Obby salude antes de irse.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class CambiadorDeNivel : MonoBehaviour
{
    [Header("A donde lleva")]
    [Tooltip("Nombre de la escena a cargar. Vacio = el nivel siguiente de la lista de escenas (si es el ultimo, reinicia este).")]
    public string nextScene = "";

    [Header("Pantalla de carga (por ahora no hay)")]
    [Tooltip("Texto sobre el negro mientras carga. Vacio = negro solo.")]
    public string loadingText = "";
    [Tooltip("Fuente del texto (ej: PublicPixel SDF). Vacio = la fuente por defecto de TextMeshPro.")]
    public TMP_FontAsset loadingFont;
    [Tooltip("Segundos minimos que la pantalla queda en negro entre un nivel y el otro. 0 = lo que tarde en cargar.")]
    public float minLoadingTime = 0f;

    [Header("Transicion")]
    [Tooltip("Segundos de festejo de Obby (saluda) antes de ponerse negro. 0 = directo, sin festejo.")]
    public float celebrateTime = 0f;
    [Tooltip("Segundos que se lo ve seguir de largo antes de empezar a ponerse negro (si adelante hay poco lugar, menos).")]
    public float sigueSolo = 0.35f;
    [Tooltip("Duracion del fundido a negro (y del de vuelta en el nivel nuevo).")]
    public float fadeDuration = 0.6f;
    [Tooltip("Sonido al llegar (opcional).")]
    public AudioClip finishSound;
    [Tooltip("Algo extra que quieras que pase al llegar (opcional).")]
    public UnityEvent onFinish;

    bool finished;

    void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (finished) return;
        var pc = other.GetComponentInParent<PlayerController2D>();
        if (pc == null) return;

        // desde aca nada lo lastima (si justo se estaba muriendo, manda la muerte)
        var resp = pc.GetComponent<PlayerRespawn>();
        if (resp != null && !resp.EmpezarFestejo()) return;

        finished = true;
        StartCoroutine(Terminar(pc));
    }

    IEnumerator Terminar(PlayerController2D pc)
    {
        onFinish?.Invoke();
        Sonidos.Play(finishSound, "nivel_completo");   // vacio = el de fabrica

        // Obby deja de responder (tampoco tira piedras), pero la fisica sigue: si llego saltando, cae.
        bool yaLoLlevan = pc.ControlBloqueado && Mathf.Abs(pc.MoverSolo) > 0.01f;   // la boca de la cueva (nivel 4) ya lo hace entrar solo
        pc.ControlBloqueado = true;
        var rb = pc.GetComponent<Rigidbody2D>();
        bool sigue = celebrateTime <= 0f && !yaLoLlevan && rb != null;
        if (celebrateTime > 0f && rb != null)
            rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y)); // festeja quieto; si subia, empieza a caer

        // Con festejo: la camara se acerca, Obby saluda y recien despues se va. Sin festejo
        // (Celebrate Time en 0) pasa directo al fundido.
        if (celebrateTime > 0f)
        {
            var cam = CameraFollow2D.Principal;
            if (cam != null) cam.Acercar();

            // saluda recien al tocar el piso (en el aire el saludo se cortaba). Con tope, por si la meta esta sobre un pozo.
            for (float t = 0f; t < 1f && !pc.IsGrounded; t += Time.deltaTime) yield return null;
            var anim = pc.GetComponent<PlayerAnimator>();
            if (anim != null) anim.PlayWave();

            yield return new WaitForSeconds(celebrateTime);
        }

        // El cambio lo hace el ScreenFader, que sobrevive al cambio de escena (esta meta no:
        // se destruye junto con su nivel, y con ella cualquier corrutina suya).
        int actual = SceneManager.GetActiveScene().buildIndex;
        int siguiente = (actual >= 0 && actual + 1 < SceneManager.sceneCountInBuildSettings)
            ? actual + 1
            : Mathf.Max(0, actual);   // ultimo nivel: reinicia este
        float lado = 1f, falta = 0f;
        if (sigue)
        {
            lado = Lado(pc, rb);
            float rapido = pc.Nadando ? pc.swimSpeed : pc.moveSpeed;
            falta = Mathf.Clamp(Libre(pc, lado) / (rapido * 0.65f) - fadeDuration, 0f, sigueSolo);
            for (; falta > 0f; falta -= Time.deltaTime) { Seguir(pc, lado, falta + fadeDuration); yield return null; }
        }
        ScreenFader.Instance.CambiarDeNivel(nextScene, siguiente, loadingText, loadingFont,
                                            fadeDuration, minLoadingTime);
        if (!sigue) yield break;
        // sigue andando mientras funde; ya en negro se queda quieto
        for (falta = fadeDuration; falta > 0f && pc != null; falta -= Mathf.Min(Time.unscaledDeltaTime, 0.05f)) { Seguir(pc, lado, falta); yield return null; }
        if (pc != null) pc.MoverSolo = 0f;
    }

    // Para que lado sigue: hacia la meta (llego por un costado) o, si cayo adentro desde arriba, para donde venia.
    float Lado(PlayerController2D pc, Rigidbody2D rb)
    {
        float d = GetComponent<Collider2D>().bounds.center.x - pc.transform.position.x;
        if (Mathf.Abs(d) > 0.5f) return Mathf.Sign(d);
        return Mathf.Abs(rb.linearVelocity.x) > 0.5f ? Mathf.Sign(rb.linearVelocity.x) : 1f;
    }

    // Reparte el lugar que queda en el tiempo que queda: asi no llega a chocar la pared ni a caerse antes del negro.
    void Seguir(PlayerController2D pc, float lado, float tiempo)
    {
        float libre = Libre(pc, lado), rapido = pc.Nadando ? pc.swimSpeed : pc.moveSpeed;
        pc.MoverSolo = libre < 0.05f ? 0f : lado * Mathf.Clamp(libre / (rapido * Mathf.Max(0.15f, tiempo)), 0.2f, 1f);
    }

    // Cuanto puede avanzar antes de una pared o de quedarse sin piso.
    float Libre(PlayerController2D pc, float lado)
    {
        const float Mucho = 12f;
        if (!pc.TryGetComponent(out BoxCollider2D cuerpo)) return Mucho;
        Bounds b = cuerpo.bounds;
        var filtro = new ContactFilter2D { useLayerMask = true, layerMask = pc.groundLayer | pc.wallLayer, useTriggers = false };
        float libre = Mucho;
        if (Physics2D.BoxCast(b.center + Vector3.up * 0.1f, new Vector2(b.size.x * 0.9f, b.size.y * 0.7f), 0f, new Vector2(lado, 0f), filtro, s_choque, Mucho) > 0
            && Mathf.Abs(s_choque[0].normal.x) > 0.7f)
            libre = s_choque[0].distance;
        if (pc.Nadando) return Mathf.Max(0f, libre - 0.1f);
        for (float d = 0.5f; d < libre; d += 0.5f)   // un pozo adelante
            if (Physics2D.Raycast(new Vector2(b.center.x + lado * d, b.min.y + 0.4f), Vector2.down, filtro, s_choque, 14f) == 0)
                return Mathf.Max(0f, d - 0.9f);
        return Mathf.Max(0f, libre - 0.1f);
    }
    static readonly RaycastHit2D[] s_choque = new RaycastHit2D[1];

    // Recuadro verde en la escena: el cuadradito no tiene dibujo, asi se ve donde esta.
    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (c == null) return;
        Bounds b = c.bounds;
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.25f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 1f);
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
