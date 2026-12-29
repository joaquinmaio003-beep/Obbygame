using System.Collections;
using UnityEngine;

// Parte de EnemigoBase: salir volando por un golpe fuerte (una navecita que se estrella o que pasa en carga).
public abstract partial class EnemigoBase
{
    /// <summary>
    /// Sale volando dando vueltas con esta velocidad. Si 'muere', se deshace en pixeles al final del vuelo; si no,
    /// cae a la misma altura de la que salio y queda aturdido. Vivo nunca cae mas alla de 'xMin' y 'xMax'.
    /// </summary>
    public void SalirVolando(Vector2 velocidad, bool muere, float xMin, float xMax)
    {
        if (muerto || !gameObject.activeInHierarchy) return;
        StopAllCoroutines();
        CortarAtaque();
        CortarEntrada();
        isStunned = false;
        isRecovering = false;
        rb.linearVelocity = Vector2.zero;
        if (alertIcon != null) alertIcon.SetActive(false);
        if (hitFX != null) hitFX.Flash();
        if (muere) EmpezarMuerte();
        SetAnim(stun);
        enabled = false;   // mientras vuela no piensa ni busca piso
        StartCoroutine(Vuelo(velocidad, muere, xMin, xMax));
    }

    IEnumerator Vuelo(Vector2 vel, bool muere, float xMin, float xMax)
    {
        float suelo = transform.position.y, giro = 0f;
        for (float t = 0f; ; t += Time.deltaTime)
        {
            vel.y -= fallGravity * Time.deltaTime;
            Vector3 p = transform.position + (Vector3)(vel * Time.deltaTime);
            if (!muere) p.x = Mathf.Clamp(p.x, xMin, xMax);
            bool llego = vel.y < 0f && p.y <= suelo;
            if (llego) p.y = suelo;
            transform.position = p;
            giro -= Mathf.Sign(vel.x) * 620f * Time.deltaTime;
            transform.rotation = Quaternion.Euler(0f, 0f, giro);
            if (llego || t > 2f) break;
            yield return null;
        }
        if (muere)
        {
            Sonidos.PlayEn(deathSound, MuerteDeFabrica, transform.position, Sonidos.EnPantalla);
            EnemigoFX.Pixelar(sr, hitFX != null ? hitFX.NormalMaterial : null);
            transform.rotation = Quaternion.identity;
            enabled = true;
            Desaparecer();
            yield break;
        }
        transform.rotation = Quaternion.identity;
        enabled = true;
        Sonidos.PlayEn(null, "enemigo_cae", transform.position, Sonidos.EnPantalla);
        Stun();
    }
}
