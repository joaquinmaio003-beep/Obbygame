#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

/// <summary>
/// PLAY RAPIDO. Unity recargaba todo el codigo cada vez que se tocaba Play (3 a 6 segundos con la escena quieta). Eso
/// queda apagado, y aca se hace lo unico que hacia falta de esa recarga: al tocar Play, las variables compartidas
/// (static) de los scripts del juego vuelven a como estaban al principio.
/// Solo es del editor: el juego compilado no cambia. Para volver a lo de antes: Edit > Project Settings > Editor >
/// When entering Play Mode > Reload Domain and Scene.
/// </summary>
[InitializeOnLoad]
public static class PlayRapido
{
    const string YaPuesto = "obby.playRapido.puesto";

    static readonly List<KeyValuePair<FieldInfo, object>> valores = new();   // como arrancan las que cambian
    static readonly List<object> listas = new();                             // las que arrancan vacias

    static PlayRapido()
    {
        Anotar();
        EditorApplication.playModeStateChanged += AlCambiar;
        if (EditorPrefs.GetBool(YaPuesto, false)) return;   // una sola vez: si despues lo cambias a mano, queda como lo dejes
        EditorPrefs.SetBool(YaPuesto, true);
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        Debug.Log("PlayRapido: Play ya no recarga todo el codigo.");
    }

    // Recien cargado el codigo: se guarda con que valor arranca cada una.
    static void Anotar()
    {
        const BindingFlags Todas = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (var tipo in typeof(PlayerController2D).Assembly.GetTypes())
        {
            if (tipo.ContainsGenericParameters || tipo.IsEnum || tipo.IsDefined(typeof(CompilerGeneratedAttribute), false)) continue;
            var campos = tipo.GetFields(Todas);
            if (campos.Length == 0) continue;
            try { RuntimeHelpers.RunClassConstructor(tipo.TypeHandle); }
            catch (System.Exception e) { Debug.LogWarning("PlayRapido: " + tipo.Name + ": " + e.Message); continue; }
            foreach (var c in campos)
            {
                if (c.IsLiteral) continue;
                object v = c.GetValue(null);
                if (!c.IsInitOnly) valores.Add(new KeyValuePair<FieldInfo, object>(c, v));
                else if (Cuantos(v) == 0) listas.Add(v);   // las que ya vienen con datos son tablas: no se tocan
            }
        }
    }

    static int Cuantos(object v)
    {
        if (v == null || v is System.Array || v is string || !(v is IEnumerable)) return -1;
        var p = v.GetType().GetProperty("Count");
        return p != null && v.GetType().GetMethod("Clear", System.Type.EmptyTypes) != null ? (int)p.GetValue(v) : -1;
    }

    static void AlCambiar(PlayModeStateChange cambio)
    {
        if (cambio != PlayModeStateChange.ExitingEditMode) return;
        foreach (var par in valores) par.Key.SetValue(null, par.Value);
        foreach (var l in listas) l.GetType().GetMethod("Clear", System.Type.EmptyTypes).Invoke(l, null);
    }
}
#endif
