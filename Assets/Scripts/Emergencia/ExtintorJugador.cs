using UnityEngine;
using UnityEngine.InputSystem;

public class ExtintorJugador : MonoBehaviour
{
    public static string EstadoHud { get; private set; } = "Extintor: no equipado";
    public static bool Equipado { get; private set; }

    [SerializeField] Transform camara;
    [SerializeField] GameObject modeloVista;
    [SerializeField] float capacidadMaxima = 100f;
    [SerializeField] float consumoPorSegundo = 7f;
    [SerializeField] float alcance = 7f;

    float capacidad;
    bool equipado;
    ParticleSystem descarga;

    void Awake()
    {
        capacidad = capacidadMaxima;
        if (modeloVista != null)
            modeloVista.SetActive(false);
        CrearParticulas();
    }

    void Update()
    {
        if (!equipado)
            return;
        bool descargando = Mouse.current != null && Mouse.current.leftButton.isPressed && capacidad > 0f;
        if (descargando)
        {
            capacidad = Mathf.Max(0f, capacidad - consumoPorSegundo * Time.deltaTime);
            if (!descarga.isPlaying)
                descarga.Play();
            foreach (RaycastHit hit in Physics.SphereCastAll(camara.position, 0.2f, camara.forward, alcance, ~0, QueryTriggerInteraction.Collide))
            {
                Fuego fuego = hit.collider.GetComponentInParent<Fuego>();
                if (fuego != null)
                {
                    fuego.IntentarApagar();
                    break;
                }
            }
        }
        else if (descarga.isPlaying)
            descarga.Stop();

        EstadoHud = $"Extintor: {Mathf.CeilToInt(capacidad / capacidadMaxima * 100f)}%";
    }

    public void Equipar()
    {
        equipado = true;
        Equipado = true;
        if (modeloVista != null)
            modeloVista.SetActive(true);
        EstadoHud = $"Extintor: {Mathf.CeilToInt(capacidad / capacidadMaxima * 100f)}%";
    }

    void CrearParticulas()
    {
        if (camara == null)
            return;
        GameObject particles = new GameObject("DescargaExtintor");
        particles.transform.SetParent(camara, false);
        particles.transform.localPosition = new Vector3(0.18f, -0.18f, 0.45f);
        descarga = particles.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = descarga.main;
        main.startLifetime = 0.35f;
        main.startSpeed = 7f;
        main.startSize = 0.08f;
        main.startColor = Color.white;
        main.maxParticles = 80;
        ParticleSystem.EmissionModule emission = descarga.emission;
        emission.rateOverTime = 70f;
        ParticleSystem.ShapeModule shape = descarga.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        ConfigurarMaterialPolvoBlanco(particles.GetComponent<ParticleSystemRenderer>());
        descarga.Stop();
    }

    void ConfigurarMaterialPolvoBlanco(ParticleSystemRenderer renderer)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null || renderer == null)
            return;

        Material material = new Material(shader) { name = "PolvoExtintorBlanco" };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        renderer.sharedMaterial = material;
    }
}
