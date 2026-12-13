using UnityEngine;

public class SenalSalidaFICCT : MonoBehaviour
{
    [SerializeField] Renderer objetivo;
    [SerializeField] Color verdeNormal = new Color(0.05f, 0.8f, 0.2f);
    [SerializeField] Color rojoBloqueado = new Color(1f, 0.05f, 0.05f);

    MaterialPropertyBlock propiedades;
    bool emergencia;
    bool bloqueada;

    void Awake()
    {
        if (objetivo == null) objetivo = GetComponent<Renderer>();
        propiedades = new MaterialPropertyBlock();
    }
    void OnEnable() { GestorEmergencia.EmergenciaIniciada += ActivarEmergencia; }
    void OnDisable() { GestorEmergencia.EmergenciaIniciada -= ActivarEmergencia; }
    void Update()
    {
        if (objetivo == null) return;
        float pulse = emergencia ? 0.65f + Mathf.PingPong(Time.time * (bloqueada ? 3f : 1.5f), 0.35f) : 1f;
        objetivo.GetPropertyBlock(propiedades);
        propiedades.SetColor("_BaseColor", bloqueada ? rojoBloqueado * pulse : verdeNormal * pulse);
        propiedades.SetColor("_EmissionColor", bloqueada ? rojoBloqueado * pulse : verdeNormal * pulse);
        propiedades.SetFloat("_Emergency", emergencia ? 1f : 0f);
        propiedades.SetFloat("_Blocked", bloqueada ? 1f : 0f);
        objetivo.SetPropertyBlock(propiedades);
    }
    public void ActivarEmergencia() { emergencia = true; }
    public void EstablecerBloqueada(bool value) { bloqueada = value; }
}
