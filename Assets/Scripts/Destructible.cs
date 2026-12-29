using UnityEngine;

/// <summary>
/// Marca un objeto como ROMPIBLE por el Enemigo Sierra (arboles, rocas, pinchos...).
/// El enemigo destruye UNICAMENTE lo que tenga este componente, asi el piso y las
/// paredes del tilemap nunca se rompen por accidente (no lo llevan).
///
/// Al romperse suelta pedazos que salen volando y caen, igual que la plataforma fragil.
///
/// Setup: agregalo al objeto que quieras que sea rompible. Necesita un Collider2D
/// para que el enemigo pueda detectarlo adelante.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Destructible : MonoBehaviour
{
    [Header("Muerte en pixeles")]
    [Tooltip("Al romperse se deshace en cuadraditos de su propio dibujo. Apagado = usa los pedazos de abajo.")]
    public bool pixelBreak = true;

    [Header("Pedazos que salen volando")]
    [Tooltip("Si esta activo, al romperse salen pedazos que se abren y caen.")]
    public bool spawnPieces = true;
    [Tooltip("Sprites de los pedazos (opcional). Vacio = usa el propio sprite en chico.")]
    public Sprite[] pieceSprites;
    [Tooltip("Cuantos pedazos salen.")]
    public int pieceCount = 6;
    [Tooltip("Fuerza con la que salen despedidos.")]
    public float pieceForce = 4.5f;
    [Tooltip("Cuanto se abren hacia los COSTADOS (mas alto = mas dispersos).")]
    public float pieceSideSpread = 1.6f;
    [Tooltip("Que tan rapido giran.")]
    public float pieceSpin = 260f;
    [Tooltip("Gravedad de los pedazos.")]
    public float pieceGravity = 3f;
    [Tooltip("Segundos que duran antes de desaparecer.")]
    public float pieceLifetime = 1.5f;
    [Tooltip("Escala de cada pedazo (si usa el sprite de fallback).")]
    public float pieceScale = 0.4f;

    [Header("Sonido")]
    [Tooltip("Sonido al romperse (opcional).")]
    public AudioClip breakSound;

    bool broken;

    // Registro de todos (para rearmarlos al volver a un checkpoint).
    static readonly System.Collections.Generic.List<Destructible> todos = new();

    /// <summary>Hay algo rompible en el nivel?</summary>
    public static bool Hay => todos.Count > 0;
    /// <summary>Este collider es de algo rompible? Sin rompibles en el nivel contesta sin buscar nada.</summary>
    public static bool Es(Collider2D c) => todos.Count > 0 && c != null && c.GetComponentInParent<Destructible>() != null;

    void Awake()     { todos.Add(this); }
    void OnDestroy() { todos.Remove(this); }

    /// <summary>Vuelve a armar todo lo que se rompio. Lo llama PlayerRespawn al volver a un checkpoint.</summary>
    public static void ResetAll()
    {
        for (int i = 0; i < todos.Count; i++)
            if (todos[i] != null && todos[i].broken) todos[i].Reparar();
    }

    void Reparar()
    {
        broken = false;
        gameObject.SetActive(true);
    }

    /// <summary>Lo rompe: suelta los pedazos, suena y desaparece.</summary>
    public void Break()
    {
        if (broken) return;
        broken = true;

        Sonidos.PlayEn(breakSound, transform.position, Sonidos.EnPantalla);

        // ANTES de apagarlo, para tener los bounds validos
        bool pixelado = pixelBreak && EnemigoFX.Pixelar(ElQueSeVe(), null, 0.8f);
        if (!pixelado && spawnPieces) SpawnPieces();
        gameObject.SetActive(false);   // se apaga (no se destruye) para poder volver en el checkpoint
    }

    // El dibujo que se ve ahora (la roca grande rueda con un hijo y tiene apagado el suyo).
    SpriteRenderer ElQueSeVe()
    {
        foreach (var s in GetComponentsInChildren<SpriteRenderer>()) if (s.enabled) return s;
        return GetComponent<SpriteRenderer>();
    }

    // Pedazos que se abren hacia afuera y caen, y se destruyen solos.
    void SpawnPieces()
    {
        var col = GetComponent<Collider2D>();
        if (col == null) return;
        EnemigoFX.Pedazos(col.bounds, ElQueSeVe(), pieceSprites, pieceCount, pieceScale,
                          pieceGravity, pieceSideSpread, pieceForce, pieceSpin, pieceLifetime);
    }
}
