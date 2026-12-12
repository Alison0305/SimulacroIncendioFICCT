using UnityEngine;

// Indicador world-space ligero para orientar al jugador sin UI adicional.
public class IndicadorObjetivo : MonoBehaviour
{
    [SerializeField] string etiqueta = "OBJETIVO";
    [SerializeField] Transform objetivo;
    [SerializeField] float altura = 2.8f;
    [SerializeField] bool ocultarAlCompletar;
    [SerializeField] PersonaRescatable rescate;
    [SerializeField] BotonAlarmaInteractivo alarma;
    [SerializeField] ExtintorInteractuable extintor;

    TextMesh texto;

    void Awake()
    {
        texto = GetComponent<TextMesh>();
        if (objetivo == null)
            objetivo = transform.parent;
    }

    void Update()
    {
        if (objetivo != null)
            transform.position = objetivo.position + Vector3.up * (altura + Mathf.Sin(Time.time * 2f) * 0.12f);
        Camera cameraPrincipal = Camera.main;
        if (cameraPrincipal != null)
            transform.rotation = Quaternion.LookRotation(transform.position - cameraPrincipal.transform.position);

        bool completed = (rescate != null && rescate.Completada) || (alarma != null && alarma.Completada) ||
                         (extintor != null && extintor.Recogido);
        gameObject.SetActive(!ocultarAlCompletar || !completed);
        if (texto != null)
            texto.text = etiqueta;
    }
}
