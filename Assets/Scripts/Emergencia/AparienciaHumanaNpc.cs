using UnityEngine;
using UnityEngine.AI;

// Animacion procedural barata para los modelos low-poly construidos por la herramienta de Editor.
[RequireComponent(typeof(NavMeshAgent))]
public class AparienciaHumanaNpc : MonoBehaviour
{
    [SerializeField] Transform brazoIzquierdo;
    [SerializeField] Transform brazoDerecho;
    [SerializeField] Transform piernaIzquierda;
    [SerializeField] Transform piernaDerecha;
    [SerializeField] float amplitud = 28f;
    [SerializeField] float pasosPorSegundo = 4f;

    NavMeshAgent agente;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
    }

    void Update()
    {
        float velocidad = agente.speed > 0f ? agente.velocity.magnitude / agente.speed : 0f;
        float angulo = Mathf.Sin(Time.time * pasosPorSegundo * Mathf.PI) * amplitud * velocidad;
        SetRotation(brazoIzquierdo, angulo);
        SetRotation(piernaDerecha, angulo);
        SetRotation(brazoDerecho, -angulo);
        SetRotation(piernaIzquierda, -angulo);
    }

    void SetRotation(Transform extremidad, float angle)
    {
        if (extremidad != null)
            extremidad.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }
}
