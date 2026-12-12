using System;
using UnityEngine;
using UnityEngine.Events;

public class GestorEmergencia : MonoBehaviour
{
    public static bool EmergenciaActiva { get; private set; }
    public static event Action EmergenciaIniciada;

    [SerializeField] float segundosAntesDeEmpezar = 5f;
    [SerializeField] UnityEvent alIniciarEmergencia;

    void Start()
    {
        EmergenciaActiva = false;
        Invoke(nameof(IniciarEmergencia), segundosAntesDeEmpezar);        
    }

    public void IniciarEmergencia()
    {
        if (EmergenciaActiva)
            return;

        EmergenciaActiva = true;
        Debug.Log("!Empezo la emergencia!");
        alIniciarEmergencia.Invoke();
        EmergenciaIniciada?.Invoke();
    }
}
