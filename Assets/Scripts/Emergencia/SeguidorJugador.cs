using System.Collections.Generic;
using UnityEngine;

// Conserva una traza reciente para que los rescatados sigan el recorrido real del jugador.
public class SeguidorJugador : MonoBehaviour
{
    [SerializeField] float intervaloMuestra = 0.25f;
    [SerializeField] int maximoPuntos = 80;

    readonly List<Vector3> recorrido = new List<Vector3>();
    float siguienteMuestra;

    void Awake()
    {
        recorrido.Add(transform.position);
    }

    void Update()
    {
        if (Time.time < siguienteMuestra)
            return;
        siguienteMuestra = Time.time + intervaloMuestra;
        if (recorrido.Count == 0 || Vector3.Distance(recorrido[recorrido.Count - 1], transform.position) > 0.35f)
            recorrido.Add(transform.position);
        if (recorrido.Count > maximoPuntos)
            recorrido.RemoveAt(0);
    }

    public Vector3 PuntoDetras(float distancia)
    {
        if (recorrido.Count == 0)
            return transform.position;
        float acumulado = 0f;
        for (int index = recorrido.Count - 1; index > 0; index--)
        {
            acumulado += Vector3.Distance(recorrido[index], recorrido[index - 1]);
            if (acumulado >= distancia)
                return recorrido[index - 1];
        }
        return recorrido[0];
    }
}
