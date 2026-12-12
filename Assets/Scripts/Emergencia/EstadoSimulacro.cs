using UnityEngine;

// Estado ligero compartido por el HUD provisional y la futura pantalla de resultados.
public class EstadoSimulacro : MonoBehaviour
{
    public static EstadoSimulacro Instancia { get; private set; }
    public int PersonasRescatadas { get; private set; }
    public bool MisionAlarmaCompletada { get; private set; }
    public static string MensajeInteraccion { get; private set; }

    int frameMensaje = -1;

    void Awake()
    {
        Instancia = this;
    }

    void LateUpdate()
    {
        if (frameMensaje != Time.frameCount)
            MensajeInteraccion = string.Empty;
    }

    public void RegistrarRescate()
    {
        PersonasRescatadas = Mathf.Min(3, PersonasRescatadas + 1);
    }

    public void CompletarMisionAlarma()
    {
        MisionAlarmaCompletada = true;
    }

    public static void MostrarInteraccion(string mensaje)
    {
        MensajeInteraccion = mensaje;
        if (Instancia != null)
            Instancia.frameMensaje = Time.frameCount;
    }

    void OnGUI()
    {
        const float top = 130f;
        GUI.Box(new Rect(18f, top, 315f, 172f), "SIMULACRO FICCT");
        GUI.Label(new Rect(32f, top + 27f, 285f, 20f), $"Personas rescatadas: {PersonasRescatadas}/3");
        GUI.Label(new Rect(32f, top + 47f, 285f, 20f), $"Mision de alarma: {(MisionAlarmaCompletada ? "completada" : "pendiente")}");
        GUI.Label(new Rect(32f, top + 67f, 285f, 20f), ExtintorJugador.EstadoHud);
        MostrarDistancia("Punto de encuentro", GameObject.Find("PuntoEncuentroFicticio"), top + 92f);
        if (!MisionAlarmaCompletada)
            MostrarDistancia("Alarma", GameObject.Find("BotonAlarmaFICCT"), top + 112f);
        else if (!ExtintorJugador.Equipado)
            MostrarDistancia("Extintor", GameObject.Find("ExtintorFICCT"), top + 112f);
        ControladorPrimeraPersona controlador = FindAnyObjectByType<ControladorPrimeraPersona>();
        GUI.Label(new Rect(32f, top + 132f, 285f, 20f), $"Jugador: {(controlador != null && controlador.EstaAgachado ? "agachado" : "de pie")}");
        GUI.Label(new Rect(32f, top + 152f, 285f, 20f), HumoAmbiente.EstadoHumo);
        if (!string.IsNullOrEmpty(MensajeInteraccion))
            GUI.Box(new Rect(Screen.width * 0.5f - 170f, Screen.height - 110f, 340f, 28f), MensajeInteraccion);
    }

    void MostrarDistancia(string nombre, GameObject objetivo, float y)
    {
        Camera cameraPrincipal = Camera.main;
        if (cameraPrincipal == null || objetivo == null)
            return;
        float distancia = Vector3.Distance(cameraPrincipal.transform.position, objetivo.transform.position);
        GUI.Label(new Rect(32f, y, 285f, 20f), $"{nombre}: {distancia:0} m");
    }
}
