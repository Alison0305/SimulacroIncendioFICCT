using UnityEngine;

public class HumoAmbiente : MonoBehaviour
{

    [SerializeField] Color colorHumo = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] float densidadMaxima = 0.025f;
    [SerializeField] float segundosHastaMaximo = 75f;
    [SerializeField] SaludJugador jugador;
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] float danoPorSegundoDePie = 1.2f;
    [SerializeField] float danoPorSegundoAgachado = 0.25f;
    [SerializeField] float retrasoDano = 60f;
    [SerializeField] Collider zonaExteriorSegura;
    public static string EstadoHumo { get; private set; } = "Humo: despejado";

    bool activo;
    float tiempoActivo;

    public void Activar()
    {
        activo = true;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = 0f;
    }

    void Update()
    {
        if (!activo)
        {
            return;
        }

        float paso = densidadMaxima / segundosHastaMaximo * Time.deltaTime;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, densidadMaxima, paso);
        tiempoActivo += Time.deltaTime;
        float factor = densidadMaxima <= 0f ? 0f : RenderSettings.fogDensity / densidadMaxima;
        bool enZonaSegura = jugador != null && zonaExteriorSegura != null && zonaExteriorSegura.bounds.Contains(jugador.transform.position);
        if (jugador != null && tiempoActivo >= retrasoDano && !enZonaSegura)
            jugador.RecibirDanoHumo((controlador != null && controlador.EstaAgachado ? danoPorSegundoAgachado : danoPorSegundoDePie) * factor * Time.deltaTime);
        EstadoHumo = tiempoActivo < retrasoDano ? $"Humo: dano en {(retrasoDano - tiempoActivo):0}s" :
            (controlador != null && controlador.EstaAgachado ? "Humo: bajo (agachado)" : "Humo: alto (agachate con Ctrl)");
    }
}
