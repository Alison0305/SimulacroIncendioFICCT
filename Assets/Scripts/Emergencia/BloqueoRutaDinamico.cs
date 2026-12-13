using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshObstacle), typeof(Collider), typeof(Renderer))]
public class BloqueoRutaDinamico : MonoBehaviour
{
    [SerializeField] float retraso = 45f;
    [SerializeField] SenalSalidaFICCT senalBloqueada;
    NavMeshObstacle obstacle;
    Collider cuerpo;
    Renderer visual;
    bool activado;

    void Awake()
    {
        obstacle = GetComponent<NavMeshObstacle>(); cuerpo = GetComponent<Collider>(); visual = GetComponent<Renderer>();
        obstacle.enabled = false; cuerpo.enabled = false; visual.enabled = false;
    }
    void OnEnable() { GestorEmergencia.EmergenciaIniciada += Iniciar; }
    void OnDisable() { GestorEmergencia.EmergenciaIniciada -= Iniciar; }
    void Iniciar() { StartCoroutine(ActivarLuego()); }
    IEnumerator ActivarLuego()
    {
        yield return new WaitForSeconds(retraso);
        if (activado) yield break;
        activado = true; obstacle.enabled = true; cuerpo.enabled = true; visual.enabled = true;
        if (senalBloqueada != null) senalBloqueada.EstablecerBloqueada(true);
        NavMeshAgent[] agents = FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude);
        for (int index = 0; index < agents.Length; index++)
        {
            NavMeshAgent agent = agents[index];
            if (agent.isActiveAndEnabled && agent.isOnNavMesh && agent.gameObject.GetComponent<PersonaRescatable>() == null)
                agent.ResetPath();
            if ((index + 1) % 4 == 0)
                yield return null;
        }
    }
}
