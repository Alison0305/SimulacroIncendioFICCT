using UnityEngine;
 
// Un foco de fuego. Está apagado hasta que empieza la emergencia.
// Encendido, quema al jugador que entra en su zona.
public class Fuego : MonoBehaviour
{
    [Header("Partes del fuego")]
    [SerializeField] ParticleSystem llamas;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;
    [SerializeField] bool esPequeno;
    [SerializeField] Collider obstaculoAsociado;
    [SerializeField] float escalaMaxima = 1.35f;
    [SerializeField] float segundosCrecimiento = 10f;
 
    [Header("Luz")]
    [SerializeField] float intensidadLuz = 3f;
    [SerializeField] float velocidadParpadeo = 8f;
 
    bool encendido;
    float tiempoEncendido;
    Vector3 escalaInicial;
    public bool EsPequeno => esPequeno;
    SaludJugador jugadorDentro;   // el jugador, mientras esté dentro de la zona del fuego
 
    void Awake()
    {
        luz.enabled = false;
        luz.shadows = LightShadows.None;
        escalaInicial = transform.localScale;
    }
 
    // La llama el evento "Al Iniciar Emergencia" del GestorEmergencia.
    public void Encender()
    {
        encendido = true;
        llamas.Play();
        humo.Play();
        luz.enabled = true;
        sonido.Play();
    }

    public bool IntentarApagar()
    {
        if (!encendido)
            return false;
        if (!esPequeno)
        {
            EstadoSimulacro.MostrarInteraccion("Incendio grande: el extintor portatil no es suficiente");
            return false;
        }

        encendido = false;
        llamas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        humo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        luz.enabled = false;
        sonido.Stop();
        jugadorDentro = null;
        if (obstaculoAsociado != null)
            obstaculoAsociado.enabled = false;
        EstadoSimulacro.MostrarInteraccion("Incendio pequeno apagado");
        return true;
    }
 
    void Update()
    {
        if (!encendido)
        {
            return;
        }
 
        // PerlinNoise da números entre 0 y 1 que cambian suave: la luz titila como una llama.
        float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, 0f);
        tiempoEncendido += Time.deltaTime;
        float crecimiento = Mathf.Lerp(1f, escalaMaxima, Mathf.Clamp01(tiempoEncendido / segundosCrecimiento));
        transform.localScale = escalaInicial * crecimiento;
        luz.intensity = intensidadLuz * (0.6f + 0.4f * ruido);
 
        // Mientras el jugador siga dentro, lo mantiene en llamas.
        if (jugadorDentro != null)
        {
            jugadorDentro.Prender();
        }
    }
 
    // Unity llama a estas dos funciones cuando algo entra o sale del Box Collider con Is Trigger.
    void OnTriggerEnter(Collider otro)
    {
        SaludJugador salud = otro.GetComponentInParent<SaludJugador>();
        if (salud != null)
        {
            jugadorDentro = salud;
        }
    }
 
    void OnTriggerExit(Collider otro)
    {
        SaludJugador salud = otro.GetComponentInParent<SaludJugador>();
        if (salud != null && salud == jugadorDentro)
        {
            jugadorDentro = null;
            salud.DejarDeArder();
        }
    }
}
