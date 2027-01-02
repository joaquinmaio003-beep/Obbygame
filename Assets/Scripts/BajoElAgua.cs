using System.Collections;
using UnityEngine;

/// <summary>
/// NIVEL DE ABAJO DEL AGUA. Con esto en la escena Obby nada (ver PlayerController2D.Nado) y se inclina para donde
/// va. Al empezar entra solo, bajando desde donde este puesto el Player, y despues se le da el control.
/// Si el Player tiene la RedDePesca, llega enredado en ella (viene de caer en el bote del final del tren): se
/// desenreda y se la queda para tirarla. Si vuelve a empezar porque se murio, ya la tiene: entra nadando.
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
    RedDePesca pesca;
    bool enredado;

    void Awake()
    {
        obby = PlayerController2D.Actual;
        if (obby == null) { enabled = false; return; }
        anim = obby.GetComponent<PlayerAnimator>();
        vidas = obby.GetComponent<PlayerRespawn>();
        obby.Nadando = true;
        if (anim != null) anim.InWater = true;
        pesca = obby.GetComponent<RedDePesca>();
        // nadar para abajo no es caerse: la camara no se aleja (con el dash se acercaba y alejaba todo el tiempo)
        if (CameraFollow2D.Principal != null) CameraFollow2D.Principal.fallZoom = 1f;
        // las rocas: el choque sigue solo a los bloques que esten pintados en el Tilemap
        foreach (var roca in FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None))
        {
            if (roca.TryGetComponent(out UnityEngine.Tilemaps.TilemapCollider2D bloques)) bloques.ProcessTilemapChanges();
            roca.GenerateGeometry();
        }
    }

    IEnumerator Start()
    {
        if (bajaSolo <= 0f) yield break;
        obby.BloquearControl(this, true);
        if (pesca != null && anim != null && (vidas == null || !vidas.VieneDeMorir))
        {
            yield return LlegarEnredado();
            obby.BloquearControl(this, false);
            yield break;
        }
        obby.MoverSoloY = -0.75f;
        float hasta = obby.transform.position.y - bajaSolo, limite = Time.time + 4f;
        while (obby.transform.position.y > hasta && Time.time < limite) yield return null;
        obby.MoverSoloY = 0f;
        obby.BloquearControl(this, false);
    }

    // Baja enredado, forcejea, se suelta y agarra la red: desde ahi la puede tirar.
    IEnumerator LlegarEnredado()
    {
        enredado = true;
        pesca.LaTiene = false;

        // se va para abajo, dando vueltas despacio
        obby.MoverSoloY = -0.45f;
        float hasta = obby.transform.position.y - bajaSolo, limite = Time.time + 4f;
        while (obby.transform.position.y > hasta && Time.time < limite)
        {
            anim.Pose = ObbyEnredado.Forcejeando(9f);
            anim.Giro = Mathf.Sin(Time.time * 1.7f) * 14f;
            yield return null;
        }
        obby.MoverSoloY = 0f;

        // forcejea cada vez mas fuerte
        float giro = anim.Giro;
        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            float k = t / 1.1f;
            anim.Pose = ObbyEnredado.Forcejeando(10f + 8f * k);
            anim.Giro = giro * (1f - k);
            yield return null;
        }
        anim.Giro = 0f;

        // se suelta y se queda con la red en la mano
        Sprite[] cuadros = ObbyEnredado.SeSuelta;
        for (int i = 0; i < cuadros.Length; i++)
        {
            anim.Pose = cuadros[i];
            if (i == 4) Sonidos.Play(pesca.seRompe, "red_rompe");
            if (i == 8) Sonidos.Play(pesca.atrapa, "red_atrapa");
            yield return new WaitForSeconds(Duran[i]);
        }
        anim.Pose = null;
        enredado = false;
        pesca.LaTiene = true;
    }

    // segundos de cada cuadro al soltarse
    static readonly float[] Duran = { 0.15f, 0.3f, 0.1f, 0.4f, 0.13f, 0.13f, 0.2f, 0.25f, 0.8f };

    void LateUpdate()
    {
        if (anim == null) return;
        if (enredado || anim.DeFrente) { anim.Inclinado = 0f; return; }   // con un dibujo fijo (tirando de una palanca) va derecho: si no, la palanca se torcia y se metia en el piso
        float quiere = 0f;
        Vector2 v = obby.DireccionNado;   // lo que aprieta, no la velocidad: asi no tiembla al frenar o chocar
        if ((vidas == null || !vidas.EstaMuerto) && !obby.IsPushing && v.sqrMagnitude > 0.05f)   // empujando queda derecho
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
