using UnityEngine;
using UnityEngine.AI;

// Patrulla simple antes de la alarma y evacuacion reutilizable para futuras misiones.
[RequireComponent(typeof(NavMeshAgent))]
public class AgenteAutonomo : MonoBehaviour
{
    [SerializeField] Transform[] destinos;
    [SerializeField] Transform[] destinosEvacuacion;
    [SerializeField] Transform puntoEncuentro;
    [SerializeField] PersonaEvacuando evacuacion;
    [SerializeField] bool esperaOrientacion;
    [SerializeField] string rolRescate = "Evacuado";

    NavMeshAgent agente;
    int destinoActual;
    bool evacuando;
    Transform destinoEnCurso;
    float siguienteRecalculo;
    float siguienteComprobacionRuta;
    bool evacuadoContabilizado;
    NavMeshPath ruta;
    readonly RaycastHit[] impactosRuta = new RaycastHit[16];

    void Awake()
    {
        ruta = new NavMeshPath();
        agente = GetComponent<NavMeshAgent>();
        agente.radius = Mathf.Max(agente.radius, 0.35f);
        agente.height = Mathf.Max(agente.height, 1.8f);
        agente.baseOffset = 0f;
        agente.autoRepath = true;
        // Reparte las comprobaciones de los agentes para evitar un pico simultaneo.
        siguienteComprobacionRuta = Time.time + Mathf.Repeat(Mathf.Abs(GetInstanceID()) * 0.037f, 1f);
    }

    void OnEnable()
    {
        GestorEmergencia.EmergenciaIniciada += Evacuar;
    }

    void OnDisable()
    {
        GestorEmergencia.EmergenciaIniciada -= Evacuar;
    }

    void Start()
    {
        if (GestorEmergencia.EmergenciaActiva)
            Evacuar();
        else if (!esperaOrientacion)
            IrAlSiguienteDestino();
    }

    void Update()
    {
        if (!AgenteListo())
        {
            if (evacuando)
                siguienteRecalculo = Time.time + 0.75f;
            return;
        }

        if (evacuando && destinoEnCurso == null && Time.time >= siguienteRecalculo)
        {
            siguienteRecalculo = Time.time + 0.75f;
            IntentarRutaEvacuacion();
            return;
        }

        bool llegoAlDestino = !agente.pathPending && agente.remainingDistance <= agente.stoppingDistance + 0.15f;
        bool revisarRuta = Time.time >= siguienteComprobacionRuta;
        if (revisarRuta)
            siguienteComprobacionRuta = Time.time + 1f;
        if (destinoEnCurso != null && !llegoAlDestino && (!agente.hasPath || (revisarRuta && RutaActualBloqueada())) && Time.time >= siguienteRecalculo)
        {
            siguienteRecalculo = Time.time + 0.35f;
            if (AgenteListo()) agente.ResetPath();
            IntentarIr(destinoEnCurso);
            return;
        }

        if (evacuando || esperaOrientacion)
        {
            if (evacuando && !evacuadoContabilizado && llegoAlDestino)
            {
                evacuadoContabilizado = true;
                EstadoSimulacro.Instancia?.RegistrarEvacuacionAutomatica();
                if (AgenteListo()) agente.isStopped = true;
            }
            return;
        }

        if (!agente.hasPath || agente.remainingDistance <= agente.stoppingDistance + 0.15f)
            IrAlSiguienteDestino();
    }

    public void Evacuar()
    {
        if (evacuando)
            return;

        evacuando = true;
        destinoEnCurso = null;
        if (!AgenteListo())
            return;
        agente.isStopped = false;
        siguienteRecalculo = Time.time;
        agente.ResetPath();
        IntentarRutaEvacuacion();
    }

    void IntentarRutaEvacuacion()
    {
        if (!AgenteListo())
            return;
        Transform destino = BuscarDestinoAlcanzable(destinosEvacuacion);
        if (destino == null)
            destino = puntoEncuentro != null && EsAlcanzable(puntoEncuentro) ? puntoEncuentro : null;
        if (destino != null)
            IntentarIr(destino);
    }

    void IrAlSiguienteDestino()
    {
        if (destinos == null || destinos.Length == 0 || !AgenteListo())
            return;

        Transform destino = BuscarDestinoAlcanzable(destinos);
        if (destino != null)
            IntentarIr(destino);
    }

    Transform BuscarDestinoAlcanzable(Transform[] candidatos)
    {
        if (candidatos == null || candidatos.Length == 0)
            return null;

        for (int intento = 0; intento < candidatos.Length; intento++)
        {
            Transform candidato = candidatos[destinoActual++ % candidatos.Length];
            if (candidato != null && EsAlcanzable(candidato))
                return candidato;
        }

        return null;
    }

    bool EsAlcanzable(Transform destino)
    {
        return AgenteListo() && agente.CalculatePath(destino.position, ruta) && ruta.status == NavMeshPathStatus.PathComplete && RutaLibreDeObstaculos(ruta);
    }

    bool IntentarIr(Transform destino)
    {
        if (destino == null || !AgenteListo())
            return false;

        if (!agente.CalculatePath(destino.position, ruta) || ruta.status != NavMeshPathStatus.PathComplete || !RutaLibreDeObstaculos(ruta))
            return false;

        destinoEnCurso = destino;
        agente.SetPath(ruta);
        return true;
    }

    bool AgenteListo()
    {
        return agente != null && agente.isActiveAndEnabled && agente.isOnNavMesh;
    }

    bool RutaActualBloqueada()
    {
        return AgenteListo() && destinoEnCurso != null && agente.CalculatePath(destinoEnCurso.position, ruta) &&
               ruta.status == NavMeshPathStatus.PathComplete && !RutaLibreDeObstaculos(ruta);
    }

    bool RutaLibreDeObstaculos(NavMeshPath ruta)
    {
        Vector3[] corners = ruta.corners;
        for (int index = 1; index < corners.Length; index++)
        {
            Vector3 start = corners[index - 1];
            Vector3 end = corners[index];
            // Los enlaces de escalera se validan en Editor; un CapsuleCast sobre sus peldaños daria falsos positivos.
            if (Mathf.Abs(end.y - start.y) > 0.25f)
                continue;
            if (SegmentoBloqueado(start, end))
                return false;
        }
        return true;
    }

    bool SegmentoBloqueado(Vector3 start, Vector3 end)
    {
        Vector3 direction = end - start;
        float distance = direction.magnitude;
        if (distance <= 0.02f)
            return false;

        float radius = agente.radius * 0.9f;
        Vector3 bottom = start + Vector3.up * radius;
        Vector3 top = start + Vector3.up * (agente.height - radius);
        int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction / distance, impactosRuta, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int index = 0; index < count; index++)
        {
            RaycastHit hit = impactosRuta[index];
            Collider obstacle = hit.collider;
            if (obstacle.transform.IsChildOf(transform) || obstacle.GetComponentInParent<NavMeshAgent>() != null ||
                obstacle.GetComponentInParent<PuertaInteractiva>() != null)
                continue;
            string name = obstacle.gameObject.name;
            if (obstacle.GetComponent<NavMeshObstacle>() != null || name.StartsWith("Muro") || name.StartsWith("Pared") ||
                name.StartsWith("Tabique") || name.StartsWith("Ventana") || name.StartsWith("PanelVidrio"))
                return true;
        }
        // Un buffer lleno no permite demostrar que el segmento este libre.
        return count == impactosRuta.Length;
    }
}
