using UnityEngine;
using UnityEngine.InputSystem;

public class BotonAlarmaInteractivo : MonoBehaviour
{
    [SerializeField] float distanciaInteraccion = 2.2f;
    bool activadoPorJugador;

    public bool Completada => activadoPorJugador;

    void Update()
    {
        Camera cameraPrincipal = Camera.main;
        if (cameraPrincipal == null || !Physics.Raycast(cameraPrincipal.transform.position, cameraPrincipal.transform.forward, out RaycastHit hit, distanciaInteraccion, ~0, QueryTriggerInteraction.Ignore) ||
            hit.collider.GetComponentInParent<BotonAlarmaInteractivo>() != this)
            return;

        EstadoSimulacro.MostrarInteraccion(activadoPorJugador ? "Alarma activada" : "E - Activar alarma");
        if (!activadoPorJugador && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            activadoPorJugador = true;
            EstadoSimulacro.Instancia.CompletarMisionAlarma();
            GestorEmergencia gestor = FindAnyObjectByType<GestorEmergencia>();
            if (gestor != null)
                gestor.IniciarEmergencia();
        }
    }
}
