#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// TRUCO DE PRUEBA para los niveles del tren: con la J se pasan de una. PARA SACARLO, borrar este archivo.
/// - Nivel 8: pasa al 9.
/// - Nivel 9: en la pelea del techo, la gana y arranca la cinematica del final; en la cinematica, pasa al 10.
/// Se pone solo en esos dos niveles (no hay nada en las escenas) y no existe en el juego final: solo en el editor
/// de Unity y en builds de desarrollo.
/// </summary>
public class TrucoTren : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Instalar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
        AlCargar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void AlCargar(Scene escena, LoadSceneMode modo)
    {
        if (escena.name == "Nivel8" || escena.name == "Nivel9") new GameObject("Truco del tren (J)").AddComponent<TrucoTren>();
    }

    bool yaSalteo;

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.jKey.wasPressedThisFrame) return;

        var techo = FindFirstObjectByType<TechoDelTren>();
        if (techo != null)
        {
            if (techo.Andando) { yaSalteo = true; techo.GanarYa(); return; }
            if (techo.final == null || !techo.final.Andando)   // todavia esta en la escena del comienzo: tambien se saltea
            {
                var subida = FindFirstObjectByType<SubidaAlTecho>();
                if (subida != null && !yaSalteo) { yaSalteo = true; subida.Saltear(); }
                return;
            }
        }
        int siguiente = SceneManager.GetActiveScene().buildIndex + 1;
        if (siguiente > 0 && siguiente < SceneManager.sceneCountInBuildSettings)
            ScreenFader.Instance.CambiarDeNivel("", siguiente, "", null, 0.4f, 0f);
    }
}
#endif
