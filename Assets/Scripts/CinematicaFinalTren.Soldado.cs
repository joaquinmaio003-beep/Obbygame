using System.Collections;
using UnityEngine;

// Parte de CinematicaFinalTren: EL SOLDADO DE LA BALIZA. Obby lo alcanzo en el vagon de al lado del carbon: se asusta, agarra
// la baliza, corre y salta al carbon. Se mete en el tunel con el tren; Obby se queda afuera y se tira.
// Lo pasa TechoDelTren. Si no hay soldado, la cinematica es la de antes.
public partial class CinematicaFinalTren
{
    [Header("El soldado de la baliza")]
    [Tooltip("La punta del ultimo vagon: desde aca salta (X).")]
    public float saltaDesdeX = 219f;
    [Tooltip("Donde cae, en el carbon (X).")]
    public float carbonX = 224.5f;

    /// <summary>El de la persecucion. null = sin soldado.</summary>
    public ActorSoldado soldado { get; set; }

    IEnumerator SoldadoSeAsusta()
    {
        obby.MirarHacia(1);
        yield return soldado.Asustarse(0.25f);
        soldado.Mirar(1);
        yield return soldado.Agarrar(14f);
        soldado.StartCoroutine(SoldadoAlCarbon());   // sigue mientras la camara va para la locomotora
        yield return new WaitForSeconds(0.35f);
    }

    IEnumerator SoldadoAlCarbon()
    {
        yield return soldado.Correr(saltaDesdeX, 11f);
        var h = Physics2D.Raycast(new Vector2(carbonX, soldado.Pies.y + 4f), Vector2.down, 12f, soldado.piso);
        float y = h.collider != null ? h.point.y : soldado.Pies.y;
        yield return soldado.Saltar(new Vector3(carbonX, y, 0f), 1.8f, 0.6f);
        Sonidos.Play(null, "roca_impacto", 0.6f);
        camara.Shake(0.12f, 0.08f);
        soldado.Agacharse();                          // se queda ahi, temblando, y el tunel se lo traga
        foreach (Transform h2 in tren.transform)      // se va con el tren
            if (h2 != vias) { soldado.transform.SetParent(h2, true); break; }
    }
}