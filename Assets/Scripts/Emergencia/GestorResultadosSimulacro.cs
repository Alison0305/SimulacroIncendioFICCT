using UnityEngine;
using UnityEngine.SceneManagement;

public class GestorResultadosSimulacro : MonoBehaviour
{
    [SerializeField] Collider zonaEncuentro;
    [SerializeField] Transform jugador;
    float inicio;
    float duracion;
    bool iniciado;
    bool finalizado;
    bool victoria;

    public bool Finalizado => finalizado;

    void OnEnable() { GestorEmergencia.EmergenciaIniciada += Iniciar; }
    void OnDisable() { GestorEmergencia.EmergenciaIniciada -= Iniciar; }
    void Update()
    {
        if (!iniciado || finalizado) return;
        duracion = Time.time - inicio;
        EstadoSimulacro estado = EstadoSimulacro.Instancia;
        if (zonaEncuentro != null && jugador != null && zonaEncuentro.bounds.Contains(jugador.position) && estado != null && estado.PersonasRescatadas == 6 && estado.MisionAlarmaCompletada)
            Finalizar(true);
    }
    void Iniciar() { if (!iniciado) { iniciado = true; inicio = Time.time; } }
    public void Derrota() { Finalizar(false); }
    void Finalizar(bool exito)
    {
        if (finalizado) return;
        finalizado = true; victoria = exito; Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        ControladorPrimeraPersona controller = jugador != null ? jugador.GetComponent<ControladorPrimeraPersona>() : null;
        if (controller != null) controller.enabled = false;
    }
    void OnGUI()
    {
        if (!finalizado) return;
        EstadoSimulacro estado = EstadoSimulacro.Instancia;
        GUI.Box(new Rect(Screen.width * .5f - 220f, Screen.height * .5f - 175f, 440f, 350f), victoria ? "SIMULACRO COMPLETADO" : "SIMULACRO FALLIDO");
        int minutes = Mathf.FloorToInt(duracion / 60f); int seconds = Mathf.FloorToInt(duracion % 60f);
        GUI.Label(new Rect(Screen.width * .5f - 185f, Screen.height * .5f - 115f, 370f, 25f), $"Tiempo total: {minutes:00}:{seconds:00}");
        GUI.Label(new Rect(Screen.width * .5f - 185f, Screen.height * .5f - 90f, 370f, 25f), $"Personas rescatadas: {estado.PersonasRescatadas}/6");
        GUI.Label(new Rect(Screen.width * .5f - 185f, Screen.height * .5f - 65f, 370f, 25f), $"Estudiantes: {estado.EstudiantesRescatados}/3 | Docentes: {estado.DocentesRescatados}/2");
        GUI.Label(new Rect(Screen.width * .5f - 185f, Screen.height * .5f - 40f, 370f, 25f), $"Decano rescatado: {(estado.DecanoRescatado ? "SI" : "NO")}");
        GUI.Label(new Rect(Screen.width * .5f - 185f, Screen.height * .5f - 15f, 370f, 25f), $"Puntuacion: {estado.Puntuacion}/190");
        GUI.Label(new Rect(Screen.width * .5f - 185f, Screen.height * .5f + 10f, 370f, 25f), $"Mision de alarma: {(estado.MisionAlarmaCompletada ? "completada" : "pendiente")}");
        if (GUI.Button(new Rect(Screen.width * .5f - 110f, Screen.height * .5f + 65f, 220f, 38f), "Reiniciar simulacro")) { Time.timeScale = 1f; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }
    }
}
