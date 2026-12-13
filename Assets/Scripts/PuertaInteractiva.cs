using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// Puerta reutilizable para exploracion, misiones y futuros agentes de navegacion.
public class PuertaInteractiva : MonoBehaviour
{
    [SerializeField] float distanciaInteraccion = 2.2f;
    [SerializeField] float anguloApertura = 90f;
    [SerializeField] float distanciaAperturaNpc = 1.6f;
    [SerializeField] float esperaCierreAutomatico = 1.2f;
    [SerializeField] bool abrirAlIniciar = true;
    [SerializeField] bool mantenerAbiertaDuranteEmergencia = true;

    public bool EstaAbierta { get; private set; }
    public event Action<PuertaInteractiva, bool> CambioEstado;

    Quaternion rotacionCerrada;
    BoxCollider[] bloqueadores;
    BoxCollider[] bloqueadoresDelVano;
    bool[] estadoOriginalDelVano;
    float ultimoNpcCercano;
    float siguienteActualizacionNpc;

    void Awake()
    {
        rotacionCerrada = transform.localRotation;
        bloqueadores = GetComponentsInChildren<BoxCollider>(true);
        RecopilarBloqueadoresDelVano();
    }

    void Update()
    {
        if (mantenerAbiertaDuranteEmergencia && GestorEmergencia.EmergenciaActiva)
        {
            Abrir();
            return;
        }

        if (Time.time >= siguienteActualizacionNpc)
        {
            siguienteActualizacionNpc = Time.time + 0.25f;
            ActualizarPuertaNpc();
        }
        if (PuedeInteractuar() && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            CambiarEstado();
    }

    void Start()
    {
        if (abrirAlIniciar)
            Abrir();
    }

    void OnGUI()
    {
        if (!PuedeInteractuar())
            return;

        string accion = EstaAbierta ? "E - Cerrar puerta" : "E - Abrir puerta";
        GUI.Label(new Rect(Screen.width * 0.5f - 90f, Screen.height - 90f, 180f, 24f), accion);
    }

    public void Abrir()
    {
        if (EstaAbierta)
            return;

        EstaAbierta = true;
        transform.localRotation = rotacionCerrada * Quaternion.Euler(0f, anguloApertura, 0f);
        SetBloqueadores(false);
        CambioEstado?.Invoke(this, true);
    }

    public void Cerrar()
    {
        if (!EstaAbierta || VanoOcupado() || (mantenerAbiertaDuranteEmergencia && GestorEmergencia.EmergenciaActiva))
            return;

        EstaAbierta = false;
        transform.localRotation = rotacionCerrada;
        SetBloqueadores(true);
        CambioEstado?.Invoke(this, false);
    }

    public void CambiarEstado()
    {
        if (EstaAbierta)
            Cerrar();
        else
            Abrir();
    }

    bool PuedeInteractuar()
    {
        Camera camara = Camera.main;
        if (camara == null)
            return false;

        Vector3 haciaPuerta = transform.position - camara.transform.position;
        float distancia = haciaPuerta.magnitude;
        if (distancia > distanciaInteraccion || Vector3.Dot(camara.transform.forward, haciaPuerta / distancia) < 0.8f)
            return false;

        if (EstaAbierta)
            return true;

        Ray ray = new Ray(camara.transform.position, camara.transform.forward);
        return Physics.Raycast(ray, out RaycastHit hit, distanciaInteraccion, ~0, QueryTriggerInteraction.Ignore) &&
               hit.collider.GetComponentInParent<PuertaInteractiva>() == this;
    }

    void SetBloqueadores(bool activos)
    {
        foreach (BoxCollider bloqueador in bloqueadores)
            bloqueador.enabled = activos;

        for (int index = 0; index < bloqueadoresDelVano.Length; index++)
            bloqueadoresDelVano[index].enabled = activos ? estadoOriginalDelVano[index] : false;
    }

    void ActualizarPuertaNpc()
    {
        bool npcCercano = false;
        foreach (NavMeshAgent agente in FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude))
        {
            if (!agente.isOnNavMesh || Vector3.Distance(agente.transform.position, transform.position) > distanciaAperturaNpc)
                continue;
            npcCercano = true;
            ultimoNpcCercano = Time.time;
            if (!EstaAbierta)
                Abrir();
            break;
        }

        if (EstaAbierta && !abrirAlIniciar && !npcCercano && Time.time >= ultimoNpcCercano + esperaCierreAutomatico && !VanoOcupado())
            Cerrar();
    }

    bool VanoOcupado()
    {
        foreach (NavMeshAgent agente in FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude))
        {
            if (Vector3.Distance(agente.transform.position, transform.position) <= distanciaAperturaNpc)
                return true;
        }

        foreach (CharacterController jugador in FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude))
        {
            if (Vector3.Distance(jugador.transform.position, transform.position) <= distanciaAperturaNpc)
                return true;
        }

        return false;
    }

    void RecopilarBloqueadoresDelVano()
    {
        if (bloqueadores.Length == 0)
        {
            bloqueadoresDelVano = System.Array.Empty<BoxCollider>();
            estadoOriginalDelVano = System.Array.Empty<bool>();
            return;
        }

        Bounds abertura = bloqueadores[0].bounds;
        abertura.Expand(new Vector3(0.4f, 0.2f, 0.8f));
        var encontrados = new System.Collections.Generic.List<BoxCollider>();
        foreach (BoxCollider candidato in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
        {
            if (candidato.transform.IsChildOf(transform) || !candidato.bounds.Intersects(abertura))
                continue;

            string nombre = candidato.gameObject.name;
            bool bloqueaVano = nombre.StartsWith("MarcoPuerta") || nombre.StartsWith("PanelMuroPuerta") ||
                               nombre.StartsWith("PanelVidrioPuerta") || nombre.StartsWith("PuertaMadera") ||
                               nombre.StartsWith("EntradaVidrio") || nombre.StartsWith("Muro") ||
                               nombre.StartsWith("Pared") || nombre.StartsWith("Tabique");
            if (bloqueaVano)
                encontrados.Add(candidato);
        }

        bloqueadoresDelVano = encontrados.ToArray();
        estadoOriginalDelVano = new bool[bloqueadoresDelVano.Length];
        for (int index = 0; index < bloqueadoresDelVano.Length; index++)
            estadoOriginalDelVano[index] = bloqueadoresDelVano[index].enabled;
    }
}
