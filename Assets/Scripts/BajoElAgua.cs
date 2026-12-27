using System.Collections;
using UnityEngine;

/// <summary>
/// NIVEL DE ABAJO DEL AGUA. Con esto en la escena Obby nada (ver PlayerController2D.Nado) y se inclina para donde
/// va. Al empezar entra solo, nadando para abajo desde donde este puesto el Player, y despues se le da el control.
/// </summary>
public class BajoElAgua : MonoBehaviour
{
    [Tooltip("Cuanto baja nadando solo al empezar, en unidades. 0 = arranca directo.")]
    public float bajaSolo = 4.5f;
    [Tooltip("Cuanto se inclina como mucho, en grados.")]
    public float inclinacion = 40f;

    PlayerController2D obby;
    PlayerAnimator anim;
    PlayerRespawn vidas;

    void Awake()
    {
        obby = FindFirstObjectByType<PlayerController2D>();
        if (obby == null) { enabled = false; return; }
        anim = obby.GetComponent<PlayerAnimator>();
        vidas = obby.GetComponent<PlayerRespawn>();
        obby.Nadando = true;
        if (anim != null) anim.InWater = true;
    }

    IEnumerator Start()
    {
        if (bajaSolo <= 0f) yield break;
        obby.BloquearControl(this, true);
        obby.MoverSoloY = -0.75f;
        float hasta = obby.transform.position.y - bajaSolo, limite = Time.time + 4f;
        while (obby.transform.position.y > hasta && Time.time < limite) yield return null;
        obby.MoverSoloY = 0f;
        obby.BloquearControl(this, false);
    }

    void LateUpdate()
    {
        if (anim == null) return;
        float quiere = 0f;
        Vector2 v = obby.DireccionNado;   // lo que aprieta, no la velocidad: asi no tiembla al frenar o chocar
        if ((vidas == null || !vidas.EstaMuerto) && v.sqrMagnitude > 0.05f)
            quiere = Mathf.Clamp(Mathf.Atan2(v.y, Mathf.Abs(v.x)) * Mathf.Rad2Deg, -inclinacion, inclinacion);
        anim.Inclinado = Mathf.Lerp(anim.Inclinado, quiere, 1f - Mathf.Exp(-12f * Time.deltaTime));
    }

    void OnDisable()
    {
        if (obby == null) return;
        obby.MoverSoloY = 0f;
        obby.BloquearControl(this, false);
    }
}
