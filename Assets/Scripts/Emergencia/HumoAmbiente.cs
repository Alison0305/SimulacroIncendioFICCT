using UnityEngine;

public class HumoAmbiente : MonoBehaviour
{
    [SerializeField] Color colorHumo = new Color(0.38f, 0.38f, 0.38f);
    [SerializeField] float densidadMaxima = 0.018f;
    [SerializeField] float segundosHastaMaximo = 90f;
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
        if (!activo) return;

        tiempoActivo += Time.deltaTime;
        bool enZonaSegura = jugador != null && zonaExteriorSegura != null && zonaExteriorSegura.bounds.Contains(jugador.transform.position);
        float objetivo = enZonaSegura ? 0f : DensidadObjetivo(tiempoActivo);
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, objetivo, 0.004f * Time.deltaTime);
        float factor = densidadMaxima <= 0f ? 0f : RenderSettings.fogDensity / densidadMaxima;
        if (jugador != null && tiempoActivo >= retrasoDano && !enZonaSegura)
            jugador.RecibirDanoHumo((controlador != null && controlador.EstaAgachado ? danoPorSegundoAgachado : danoPorSegundoDePie) * factor * Time.deltaTime);
        EstadoHumo = enZonaSegura ? "Humo: despejado (exterior)" : EstadoActual();
    }

    void OnGUI()
    {
        if (!activo || (jugador != null && zonaExteriorSegura != null && zonaExteriorSegura.bounds.Contains(jugador.transform.position)))
            return;

        float alpha = OpacidadVisual(tiempoActivo);
        if (alpha <= 0f)
            return;
        Color previous = GUI.color;
        GUI.color = new Color(0.55f, 0.55f, 0.55f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    float DensidadObjetivo(float segundos)
    {
        if (segundos <= 15f) return Interpolar(0f, 0f, 15f, 0.002f, segundos);
        if (segundos <= 30f) return Interpolar(15f, 0.002f, 30f, 0.006f, segundos);
        if (segundos <= 60f) return Interpolar(30f, 0.006f, 60f, 0.012f, segundos);
        return Interpolar(60f, 0.012f, segundosHastaMaximo, densidadMaxima, segundos);
    }

    static float Interpolar(float desdeTiempo, float desdeValor, float hastaTiempo, float hastaValor, float tiempo)
    {
        return Mathf.Lerp(desdeValor, hastaValor, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(desdeTiempo, hastaTiempo, tiempo)));
    }

    static float OpacidadVisual(float segundos)
    {
        if (segundos <= 15f) return Interpolar(0f, 0f, 15f, 0.035f, segundos);
        if (segundos <= 30f) return Interpolar(15f, 0.035f, 30f, 0.1f, segundos);
        if (segundos <= 60f) return Interpolar(30f, 0.1f, 60f, 0.22f, segundos);
        return Interpolar(60f, 0.22f, 90f, 0.34f, segundos);
    }

    string EstadoActual()
    {
        string nivel = tiempoActivo < 15f ? "despejado" : tiempoActivo < 30f ? "ligero" : tiempoActivo < 60f ? "moderado" : tiempoActivo < 90f ? "considerable" : "denso";
        return tiempoActivo < retrasoDano ? $"Humo: {nivel}; dano en {(retrasoDano - tiempoActivo):0}s" :
            (controlador != null && controlador.EstaAgachado ? $"Humo: {nivel}; bajo (agachado)" : $"Humo: {nivel}; alto (agachate con Ctrl)");
    }
}
