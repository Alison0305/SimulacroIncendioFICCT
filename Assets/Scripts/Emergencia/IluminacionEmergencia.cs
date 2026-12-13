using System.Collections.Generic;
using UnityEngine;

public class IluminacionEmergencia : MonoBehaviour
{
    [SerializeField] Light[] lucesEmergencia;
    readonly List<Light> lucesNormales = new List<Light>();
    void OnEnable() { GestorEmergencia.EmergenciaIniciada += Activar; }
    void OnDisable() { GestorEmergencia.EmergenciaIniciada -= Activar; }
    void Activar()
    {
        foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (System.Array.IndexOf(lucesEmergencia, light) >= 0 || light.GetComponentInParent<Fuego>() != null)
                continue;
            lucesNormales.Add(light);
            light.enabled = false;
        }
        foreach (Light light in lucesEmergencia)
            if (light != null) { light.shadows = LightShadows.None; light.enabled = true; }
    }
}
