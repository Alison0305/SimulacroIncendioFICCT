using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PersonaRescatable : MonoBehaviour
{
    [SerializeField] Transform jugador;
    [SerializeField] Transform puntoEncuentro;
    [SerializeField] Collider zonaEncuentro;
    [SerializeField] GameObject indicadorRescate;
    [SerializeField] float distanciaAyuda = 2.2f;
    [SerializeField] float velocidadSeguimiento = 2.2f;
    [SerializeField] float separacionSeguimiento = 1.5f;

    CharacterController controlador;
    SeguidorJugador seguidor;
    bool ayudada;
    bool contabilizada;

    public bool Completada => contabilizada;
    public bool NecesitaAyuda => !ayudada;

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        seguidor = jugador != null ? jugador.GetComponent<SeguidorJugador>() : null;
    }

    void Update()
    {
        if (!ayudada)
        {
            ActualizarAyuda();
            return;
        }
        SeguirJugador();
    }

    void ActualizarAyuda()
    {
        if (jugador == null || Vector3.Distance(jugador.position, transform.position) > distanciaAyuda || !MiradoPorCamara())
            return;
        EstadoSimulacro.MostrarInteraccion("E - Ayudar a persona");
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            ayudada = true;
            if (indicadorRescate != null)
                indicadorRescate.SetActive(false);
        }
    }

    void SeguirJugador()
    {
        if (HaLlegadoAlPuntoEncuentro())
        {
            if (!contabilizada)
            {
                contabilizada = true;
                EstadoSimulacro.Instancia.RegistrarRescate();
            }
            return;
        }

        Vector3 objetivo = seguidor != null ? seguidor.PuntoDetras(separacionSeguimiento) : jugador.position;
        Vector3 plano = Vector3.ProjectOnPlane(objetivo - transform.position, Vector3.up);
        foreach (Collider cercano in Physics.OverlapSphere(transform.position, 0.75f, ~0, QueryTriggerInteraction.Ignore))
        {
            PersonaRescatable otraPersona = cercano.GetComponentInParent<PersonaRescatable>();
            if (otraPersona != null && otraPersona != this)
                plano += Vector3.ProjectOnPlane(transform.position - otraPersona.transform.position, Vector3.up) * 0.8f;
        }

        if (plano.sqrMagnitude > 0.04f)
        {
            Vector3 direccion = plano.normalized;
            controlador.Move(direccion * velocidadSeguimiento * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direccion), 360f * Time.deltaTime);
        }
    }

    bool HaLlegadoAlPuntoEncuentro()
    {
        if (zonaEncuentro != null)
        {
            Bounds bounds = zonaEncuentro.bounds;
            Vector3 position = transform.position;
            return position.x >= bounds.min.x && position.x <= bounds.max.x &&
                   position.z >= bounds.min.z && position.z <= bounds.max.z;
        }
        return puntoEncuentro != null && Vector3.Distance(transform.position, puntoEncuentro.position) <= 1.35f;
    }

    bool MiradoPorCamara()
    {
        Camera cameraPrincipal = Camera.main;
        if (cameraPrincipal == null)
            return false;
        return Physics.Raycast(cameraPrincipal.transform.position, cameraPrincipal.transform.forward, out RaycastHit hit, distanciaAyuda, ~0, QueryTriggerInteraction.Ignore) &&
               hit.collider.GetComponentInParent<PersonaRescatable>() == this;
    }
}
