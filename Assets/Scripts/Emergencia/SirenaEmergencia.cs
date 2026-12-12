using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class SirenaEmergencia : MonoBehaviour
{
    AudioSource fuente;
    void Awake() { fuente = GetComponent<AudioSource>(); fuente.loop = true; }
    void OnEnable() { GestorEmergencia.EmergenciaIniciada += Activar; }
    void OnDisable() { GestorEmergencia.EmergenciaIniciada -= Activar; }
    void Start() { if (GestorEmergencia.EmergenciaActiva) Activar(); }
    void Activar() { if (fuente.clip != null && !fuente.isPlaying) fuente.Play(); }
}
