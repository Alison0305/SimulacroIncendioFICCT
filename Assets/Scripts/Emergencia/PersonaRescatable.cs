using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PersonaRescatable : MonoBehaviour
{
    public enum RolRescate { Estudiante, Docente, Decano }

    [SerializeField] Transform jugador;
    [SerializeField] Transform puntoEncuentro;
    [SerializeField] Collider zonaEncuentro;
    [SerializeField] GameObject indicadorRescate;
    [SerializeField] Transform modeloVisual;
    [SerializeField] TextMesh identificacion;
    [SerializeField] RolRescate rol = RolRescate.Estudiante;
    [SerializeField] int puntos = 10;
    [SerializeField] float distanciaAyuda = 2.2f;
    [SerializeField] float velocidadSeguimiento = 2.2f;
    [SerializeField] float separacionSeguimiento = 1.5f;
    [SerializeField] float duracionLevantarse = 0.6f;

    CharacterController controlador;
    SeguidorJugador seguidor;
    Quaternion rotacionVisualDePie;
    bool ayudada;
    bool contabilizada;
    float progresoLevantarse;

    public bool Completada => contabilizada;
    public bool NecesitaAyuda => !ayudada;
    public RolRescate Rol => rol;
    public int Puntos => puntos;

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        seguidor = jugador != null ? jugador.GetComponent<SeguidorJugador>() : null;
        if (modeloVisual == null)
            modeloVisual = transform.Find("AparienciaHumana");
        if (modeloVisual != null)
        {
            rotacionVisualDePie = modeloVisual.localRotation;
            modeloVisual.localRotation = rotacionVisualDePie * Quaternion.Euler(0f, 0f, 90f);
        }
        ActualizarIdentificacion();
    }

    void Update()
    {
        ActualizarBillboard();
        if (!ayudada)
        {
            ActualizarAyuda();
            return;
        }

        if (progresoLevantarse < 1f)
        {
            progresoLevantarse = Mathf.MoveTowards(progresoLevantarse, 1f, Time.deltaTime / Mathf.Max(0.01f, duracionLevantarse));
            if (modeloVisual != null)
                modeloVisual.localRotation = Quaternion.Slerp(rotacionVisualDePie * Quaternion.Euler(0f, 0f, 90f), rotacionVisualDePie, progresoLevantarse);
            return;
        }
        SeguirJugador();
    }

    void ActualizarAyuda()
    {
        if (jugador == null || Vector3.Distance(jugador.position, transform.position) > distanciaAyuda || !MiradoPorCamara())
            return;
        EstadoSimulacro.MostrarInteraccion("E - Rescatar");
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
                EstadoSimulacro.Instancia?.RegistrarRescate(this);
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

        if (plano.sqrMagnitude <= 0.04f)
            return;

        Vector3 direccion = plano.normalized;
        controlador.Move(direccion * velocidadSeguimiento * Time.deltaTime + Vector3.down * 2f * Time.deltaTime);
        if (modeloVisual != null)
            modeloVisual.rotation = Quaternion.RotateTowards(modeloVisual.rotation, Quaternion.LookRotation(direccion), 360f * Time.deltaTime);
    }

    void ActualizarIdentificacion()
    {
        if (identificacion != null)
            identificacion.text = $"{rol.ToString().ToUpperInvariant()}\n{puntos} puntos";
    }

    void ActualizarBillboard()
    {
        if (identificacion == null || Camera.main == null)
            return;
        identificacion.transform.rotation = Quaternion.LookRotation(identificacion.transform.position - Camera.main.transform.position);
    }

    bool HaLlegadoAlPuntoEncuentro()
    {
        if (zonaEncuentro != null)
        {
            Bounds bounds = zonaEncuentro.bounds;
            Vector3 position = transform.position;
            return position.x >= bounds.min.x && position.x <= bounds.max.x && position.z >= bounds.min.z && position.z <= bounds.max.z;
        }
        return puntoEncuentro != null && Vector3.Distance(transform.position, puntoEncuentro.position) <= 1.35f;
    }

    bool MiradoPorCamara()
    {
        Camera cameraPrincipal = Camera.main;
        return cameraPrincipal != null && Physics.Raycast(cameraPrincipal.transform.position, cameraPrincipal.transform.forward, out RaycastHit hit, distanciaAyuda, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<PersonaRescatable>() == this;
    }
}
