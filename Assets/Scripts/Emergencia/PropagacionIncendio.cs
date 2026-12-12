using System.Collections;
using UnityEngine;

public class PropagacionIncendio : MonoBehaviour
{
    [SerializeField] Fuego[] focos;
    [SerializeField] float intervalo = 12f;
    bool iniciada;
    void OnEnable() { GestorEmergencia.EmergenciaIniciada += Iniciar; }
    void OnDisable() { GestorEmergencia.EmergenciaIniciada -= Iniciar; }
    void Iniciar() { if (!iniciada) { iniciada = true; StartCoroutine(Propagar()); } }
    IEnumerator Propagar()
    {
        for (int index = 0; index < focos.Length; index++)
        {
            if (index > 0) yield return new WaitForSeconds(intervalo);
            if (focos[index] != null) focos[index].Encender();
        }
    }
}
