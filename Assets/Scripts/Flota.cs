using UnityEngine;

/// <summary>
/// FLOTA ABAJO DEL AGUA: sube y baja despacio y se hamaca un poco, sin irse de su lugar. Va en las anclas
/// (los checkpoints del agua), y sirve para cualquier otra cosa que tenga que flotar.
/// </summary>
public class Flota : MonoBehaviour
{
    [Tooltip("Cuanto sube y baja, en unidades.")]
    public float cuanto = 0.35f;
    [Tooltip("Segundos que tarda en subir y volver a bajar.")]
    public float tarda = 3.2f;
    [Tooltip("Cuanto se hamaca, en grados.")]
    public float hamaca = 4f;
    [Tooltip("Cuanto se despega del piso, para no hundirse al bajar.")]
    public float despegado = 0.5f;

    Vector3 lugar;
    float fase;

    void Start()
    {
        lugar = transform.localPosition;
        fase = Mathf.Repeat(lugar.x * 0.37f, 1f) * Mathf.PI * 2f;   // cada una a su ritmo
    }

    void Update()
    {
        float t = Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, tarda) + fase;
        transform.localPosition = lugar + Vector3.up * (despegado + Mathf.Sin(t) * cuanto);
        transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.5f + 0.6f) * hamaca);
    }
}
