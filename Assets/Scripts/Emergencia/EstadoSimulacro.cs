using UnityEngine;

public class EstadoSimulacro : MonoBehaviour
{
    public static EstadoSimulacro Instancia { get; private set; }
    public int PersonasRescatadas { get; private set; }
    public int EstudiantesRescatados { get; private set; }
    public int DocentesRescatados { get; private set; }
    public bool DecanoRescatado { get; private set; }
    public int Puntuacion { get; private set; }
    public bool MisionAlarmaCompletada { get; private set; }
    public int PersonasEvacuadasAutomaticamente { get; private set; }
    public static string MensajeInteraccion { get; private set; }

    int frameMensaje = -1;
    float hastaMensajePuntos;
    string mensajePuntos;
    GestorResultadosSimulacro results;
    GameObject meetingPoint;
    GameObject alarm;
    GameObject extinguisher;
    float nextHudUpdate;
    string distanceMeeting;
    string distanceObjective;

    void Awake()
    {
        Instancia = this;
        results = FindAnyObjectByType<GestorResultadosSimulacro>();
        meetingPoint = GameObject.Find("PuntoEncuentroFicticio");
        alarm = GameObject.Find("BotonAlarmaFICCT");
        extinguisher = GameObject.Find("ExtintorFICCT");
    }

    void Update()
    {
        if (Time.unscaledTime < nextHudUpdate) return;
        nextHudUpdate = Time.unscaledTime + 0.25f;
        distanceMeeting = DistanceText("Punto de encuentro", meetingPoint);
        distanceObjective = !MisionAlarmaCompletada ? DistanceText("Alarma", alarm) : (!ExtintorJugador.Equipado ? DistanceText("Extintor", extinguisher) : string.Empty);
    }

    void LateUpdate()
    {
        if (frameMensaje != Time.frameCount)
            MensajeInteraccion = string.Empty;
    }

    public void RegistrarRescate(PersonaRescatable persona)
    {
        if (persona == null) return;
        PersonasRescatadas = Mathf.Min(6, PersonasRescatadas + 1);
        Puntuacion = Mathf.Min(190, Puntuacion + persona.Puntos);
        if (persona.Rol == PersonaRescatable.RolRescate.Estudiante) EstudiantesRescatados++;
        else if (persona.Rol == PersonaRescatable.RolRescate.Docente) DocentesRescatados++;
        else DecanoRescatado = true;
        mensajePuntos = $"+{persona.Puntos} puntos: {persona.Rol}";
        hastaMensajePuntos = Time.unscaledTime + 2.5f;
    }

    public void CompletarMisionAlarma() { MisionAlarmaCompletada = true; }
    public void RegistrarEvacuacionAutomatica() { PersonasEvacuadasAutomaticamente++; }
    public static void MostrarInteraccion(string mensaje) { MensajeInteraccion = mensaje; if (Instancia != null) Instancia.frameMensaje = Time.frameCount; }

    void OnGUI()
    {
        if (results != null && results.Finalizado) return;
        const float top = 130f;
        GUI.Box(new Rect(18f, top, 315f, 232f), "SIMULACRO FICCT");
        GUI.Label(new Rect(32f, top + 27f, 285f, 20f), $"Rescatados: {PersonasRescatadas}/6");
        GUI.Label(new Rect(32f, top + 47f, 285f, 20f), $"Estudiantes: {EstudiantesRescatados}/3");
        GUI.Label(new Rect(32f, top + 67f, 285f, 20f), $"Docentes: {DocentesRescatados}/2");
        GUI.Label(new Rect(32f, top + 87f, 285f, 20f), $"Decano: {(DecanoRescatado ? "RESCATADO" : "NO RESCATADO")}");
        GUI.Label(new Rect(32f, top + 107f, 285f, 20f), $"Puntuacion: {Puntuacion}/190");
        GUI.Label(new Rect(32f, top + 127f, 285f, 20f), $"Alarma: {(MisionAlarmaCompletada ? "completada" : "pendiente")}");
        GUI.Label(new Rect(32f, top + 147f, 285f, 20f), ExtintorJugador.EstadoHud);
        GUI.Label(new Rect(32f, top + 167f, 285f, 20f), distanceMeeting);
        GUI.Label(new Rect(32f, top + 187f, 285f, 20f), distanceObjective);
        GUI.Label(new Rect(32f, top + 207f, 285f, 20f), HumoAmbiente.EstadoHumo);
        if (!string.IsNullOrEmpty(MensajeInteraccion)) GUI.Box(new Rect(Screen.width * 0.5f - 170f, Screen.height - 110f, 340f, 28f), MensajeInteraccion);
        if (Time.unscaledTime < hastaMensajePuntos) GUI.Box(new Rect(Screen.width * 0.5f - 130f, 70f, 260f, 28f), mensajePuntos);
    }

    string DistanceText(string nombre, GameObject objetivo)
    {
        Camera cameraPrincipal = Camera.main;
        return cameraPrincipal == null || objetivo == null ? string.Empty : $"{nombre}: {Vector3.Distance(cameraPrincipal.transform.position, objetivo.transform.position):0} m";
    }
}
