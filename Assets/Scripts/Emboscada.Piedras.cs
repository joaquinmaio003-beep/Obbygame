using System.Collections;
using UnityEngine;

// Parte de Emboscada: SALEN DE ATRAS DE LAS PIEDRAS. Si hay algo en 'Escondites' no llegan de a uno desde afuera de la
// pantalla: estan todos escondidos ahi. Algunos se asoman a espiar, y de golpe saltan todos por arriba de las piedras y
// corren juntos a Obby con las espadas en alto.
public partial class Emboscada
{
    [Header("Salen de atras de unas piedras")]
    [Tooltip("Las piedras del decorado donde se esconden (no tienen que tener collider). Vacio = llegan desde afuera de la pantalla.")]
    public SpriteRenderer[] escondites;
    [Tooltip("Cuantos se asoman a espiar antes de salir.")]
    public int espias = 4;
    [Tooltip("Que tan pegados corren (distancia entre uno y otro).")]
    public float apretados = 0.6f;
    [Tooltip("Distancia entre uno y otro cuando quedan amenazando en la cornisa.")]
    public float enLaCornisa = 0.75f;

    const float LlegaLaCamara = 0.45f, Espian = 0.85f, EntreSaltos = 0.06f, Amenazan = 0.9f;

    bool HayEscondites
    {
        get
        {
            if (escondites == null) return false;
            foreach (var p in escondites) if (p != null) return true;
            return false;
        }
    }

    IEnumerator SalirDeLasPiedras()
    {
        int cuantos = Mathf.Max(1, totalEnemies > 0 ? Mathf.Min(totalEnemies, maxAlive) : maxAlive);
        float medio = 0f;
        int piedras = 0;
        foreach (var p in escondites) if (p != null) { medio += p.bounds.center.x; piedras++; }
        ultimoPie = new Vector2(medio / piedras, obby.transform.position.y);

        BloquearControl(true);
        if (cam != null) cam.Enfocar(DondeMirar());

        var horda = new WarriorEnemy[cuantos];
        for (int i = 0, k = 0; i < cuantos; k++)
        {
            var piedra = escondites[k % escondites.Length];
            if (piedra == null) continue;
            horda[i] = Esconder(piedra, i / piedras);
            i++;
        }

        // unos se asoman a espiar, uno atras del otro
        for (float t = -LlegaLaCamara; t < Espian; t += Time.deltaTime)
        {
            for (int i = 0; i < Mathf.Min(espias, cuantos); i++)
            {
                float k = (t - i * 0.13f) / 0.4f;
                if (k >= 0f && horda[i] != null) horda[i].Espiar(k);
            }
            yield return null;
        }

        // y salen todos juntos
        if (cameraShake && cam != null) cam.Shake(0.35f, 0.15f);
        obby.Susto();
        esperarHasta = Time.time + cuantos * EntreSaltos + Amenazan + cameraReturnTime;
        foreach (var g in horda)
        {
            if (g == null) continue;
            g.SaltarLaPiedra(Random.Range(1.05f, 1.25f), Random.Range(0.5f, 0.9f));
            g.Esperar(esperarHasta - Time.time);   // amenazan en el lugar hasta que la camara vuelve
            StartCoroutine(AvisarCaida(g.gameObject, g, false));
            Sonidos.PlayEn(null, "dash", g.transform.position, Sonidos.EnPantalla, 0.35f);
            yield return new WaitForSeconds(EntreSaltos);
        }
        yield return new WaitForSeconds(Amenazan);
        if (cam != null) cam.SoltarFoco();
        yield return new WaitForSeconds(cameraReturnTime);
        BloquearControl(false);
    }

    // Uno atras de esa piedra, corrido un poco para que no queden uno encima del otro.
    WarriorEnemy Esconder(SpriteRenderer piedra, int numero)
    {
        Bounds b = piedra.bounds;
        float x = b.center.x + (numero % 3 - 1) * b.extents.x * 0.2f;
        var go = Instantiate(enemyPrefabs[Random.Range(0, enemyPrefabs.Length)], new Vector3(x, b.max.y, 0f), Quaternion.identity);
        enemigos.Add(go);
        caidos++;
        var g = go.GetComponent<WarriorEnemy>();
        if (g == null) { Debug.LogWarning("Emboscada: de atras de las piedras solo salen guerreros (WarriorEnemy).", this); return null; }
        PrepararGuerrero(g, apretados);
        Physics2D.SyncTransforms();
        // lo que va atras de la piedra es el cuerpo, no el medio del dibujo
        g.transform.position += Vector3.right * (x - g.Cuerpo.bounds.center.x);
        g.Esconderse(b.max.y - 0.1f, piedra.sortingOrder - 1);
        return g;
    }
}
