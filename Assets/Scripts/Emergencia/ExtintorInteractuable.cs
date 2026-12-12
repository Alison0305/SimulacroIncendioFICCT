using UnityEngine;
using UnityEngine.InputSystem;

public class ExtintorInteractuable : MonoBehaviour
{
    [SerializeField] Transform jugador;
    [SerializeField] float distanciaRecogida = 2.2f;

    public bool Recogido { get; private set; }

    void Update()
    {
        Camera cameraPrincipal = Camera.main;
        if (jugador == null || cameraPrincipal == null || !Physics.Raycast(cameraPrincipal.transform.position, cameraPrincipal.transform.forward, out RaycastHit hit, distanciaRecogida, ~0, QueryTriggerInteraction.Ignore) ||
            hit.collider.GetComponentInParent<ExtintorInteractuable>() != this)
            return;

        EstadoSimulacro.MostrarInteraccion("E - Recoger extintor");
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            jugador.GetComponent<ExtintorJugador>().Equipar();
            Recogido = true;
            gameObject.SetActive(false);
        }
    }
}
