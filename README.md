# Simulacro de Incendio FICCT

Proyecto universitario de simulacion de emergencia en un edificio de la Facultad de Ciencias y Tecnologia. El jugador recorre el edificio en primera persona, activa la alarma, controla riesgos de incendio, rescata personas y llega al punto de encuentro exterior.

## Objetivos

- Practicar la toma de decisiones ante una emergencia por incendio.
- Identificar rutas de salida y el punto de encuentro exterior.
- Simular el uso de alarma, extintor, salud del jugador y humo progresivo.
- Rescatar a seis personas con roles y puntajes distintos.
- Mostrar evacuacion autonoma mediante agentes de navegacion.

## Tecnologias

| Tecnologia | Uso en el proyecto |
| --- | --- |
| Unity 6.4 (`6000.4.9f1`) | Motor y Editor del proyecto. |
| C# | Logica de jugador, emergencia, rescate, UI y herramientas de Editor. |
| Universal Render Pipeline (URP) | Renderizado del escenario. |
| AI Navigation 2.0.16 | NavMesh, `NavMeshAgent`, enlaces y obstaculos de navegacion. |
| Shader Graph | Material de senalizacion de salida (`Assets/Materiales/FICCT/SG_SenalizacionSalida.shadergraph`). |
| Input System 1.19.0 | Acciones de movimiento, mirada y carrera. |

## Requisitos

- Unity Hub con Unity `6000.4.9f1` / Unity 6.4.
- Windows 10 u 11 de 64 bits para ejecutar una compilacion de Windows.
- Teclado y mouse.
- Se recomienda una GPU compatible con DirectX 11 o superior para URP.

## Abrir y ejecutar en Unity

1. Clone o descargue el repositorio.
2. En Unity Hub, seleccione **Add** y elija la carpeta raiz `SimulacroIncendioFICCT`.
3. Abra el proyecto con Unity `6000.4.9f1`.
4. Espere a que Unity importe los paquetes y activos.
5. Abra la escena `Assets/Scenes/Escenario.unity`.
6. Presione **Play** en el Editor.

Las herramientas manuales del proyecto se encuentran en el menu `Tools > FICCT`. No se ejecutan automaticamente.

## Ejecutar la version de Windows

Cuando el ejecutable este publicado, descargue el archivo de la seccion **GitHub Releases**, extraiga todo su contenido en una misma carpeta y ejecute el archivo `.exe` incluido. No mueva ni elimine la carpeta `*_Data` asociada al ejecutable.

## Controles

| Control | Accion |
| --- | --- |
| `W`, `A`, `S`, `D` o flechas | Movimiento. |
| Mouse | Mirar alrededor. |
| `Shift izquierdo` | Correr. |
| `Ctrl izquierdo` o `Ctrl derecho` | Agacharse mientras se mantiene pulsado. |
| `E` | Interactuar: abrir/cerrar puertas, activar alarma, recoger extintor o rescatar una persona cuando aparezca el aviso. |
| Boton izquierdo del mouse | Descargar el extintor cuando esta equipado. |
| `R` | Reiniciar la escena despues de una derrota por salud agotada. |

## Emergencia y supervivencia

La emergencia comienza mediante `GestorEmergencia`, que activa los eventos configurados de alarma. El sistema incluye:

- **Incendio:** existen focos de fuego; el foco pequeno puede apagarse con el extintor y los focos grandes informan que un extintor portatil no es suficiente.
- **Humo progresivo:** `HumoAmbiente` incrementa gradualmente la niebla gris y una superposicion visual, con etapas aproximadas a los 15, 30, 60 y 90 segundos. La zona segura exterior reduce el efecto visual y evita el dano de humo.
- **Salud:** el fuego y el humo pueden reducir la vida. Estar agachado reduce el dano de humo frente a permanecer de pie.
- **Alarma:** se activa al interactuar con el boton de alarma; es un requisito de victoria.
- **Extintor:** se recoge con `E` y usa una descarga de polvo blanco. Tiene capacidad limitada, alcance de 7 m y puede apagar el foco pequeno.
- **Evacuacion autonoma:** los NPC no rescatables usan `NavMeshAgent`, destinos exteriores y recalcado de ruta ante bloqueos dinamicos.

## Rescate y puntuacion

Cada persona rescatable inicia en el suelo. Al acercarse y mirar al personaje aparece `E - Rescatar`; el modelo visual se incorpora suavemente y luego sigue el recorrido del jugador. Los puntos se registran una sola vez cuando la persona llega fisicamente a la zona segura exterior.

| Rol | Cantidad | Puntaje individual | Puntaje total |
| --- | ---: | ---: | ---: |
| Estudiante | 3 | 10 | 30 |
| Docente | 2 | 30 | 60 |
| Decano | 1 | 100 | 100 |
| **Total** | **6** | - | **190** |

Distribucion configurada por la herramienta de examen:

| Planta | Personas |
| --- | --- |
| Planta baja | Estudiante 1 y Estudiante 2. |
| Primer piso | Estudiante 3 y Docente 1. |
| Segundo piso | Docente 2 y Decano. |

### Oficina del Decanato

El segundo piso incorpora el **Decanato**, identificado con un letrero, escritorio, silla y archivador. El Decano es el rescatable de 100 puntos y se ubica dentro de esta oficina.

## Victoria y derrota

La victoria requiere simultaneamente:

1. Rescatar a las seis personas.
2. Activar la alarma.
3. Llegar con el jugador al punto de encuentro exterior.

La derrota ocurre cuando la salud del jugador llega a cero. La pantalla final muestra tiempo total, rescates por rol, estado del Decano, puntuacion y estado de la alarma. Desde ella se puede reiniciar el simulacro.

## Estructura del proyecto

```text
Assets/
  Editor/                 Herramientas manuales de configuracion FICCT.
  InputSystem_Actions.inputactions
  Materiales/FICCT/       Materiales y Shader Graph de senalizacion.
  Prefabs/                Prefabs de personajes.
  Scenes/Escenario.unity  Escena principal.
  Scripts/                Control del jugador, puertas y logica de emergencia.
    Emergencia/           Incendio, humo, rescate, resultados y evacuacion.
Packages/                 Dependencias UPM, incluyendo URP y AI Navigation.
ProjectSettings/          Ajustes de Unity y del proyecto.
```

## Responsabilidades de scripts

| Archivo | Responsabilidad principal |
| --- | --- |
| `Assets/Scripts/ControladorPrimeraPersona.cs` | Movimiento, mirada, carrera y agacharse. |
| `Assets/Scripts/PuertaInteractiva.cs` | Interaccion y bloqueo fisico de puertas. |
| `Assets/Scripts/Emergencia/GestorEmergencia.cs` | Inicio y evento global de emergencia. |
| `Assets/Scripts/Emergencia/Fuego.cs` | Focos de incendio, crecimiento y extincion del foco pequeno. |
| `Assets/Scripts/Emergencia/HumoAmbiente.cs` | Niebla, superposicion visual y dano progresivo por humo. |
| `Assets/Scripts/Emergencia/SaludJugador.cs` | Vida, dano por fuego/humo y derrota. |
| `Assets/Scripts/Emergencia/ExtintorJugador.cs` | Capacidad, particulas y uso del extintor. |
| `Assets/Scripts/Emergencia/ExtintorInteractuable.cs` | Recogida del extintor. |
| `Assets/Scripts/Emergencia/BotonAlarmaInteractivo.cs` | Activacion de alarma por el jugador. |
| `Assets/Scripts/Emergencia/PersonaRescatable.cs` | Rescate, incorporacion, seguimiento y registro fisico en zona segura. |
| `Assets/Scripts/Emergencia/SeguidorJugador.cs` | Registro del recorrido que siguen los rescatados. |
| `Assets/Scripts/Emergencia/EstadoSimulacro.cs` | Estado, HUD, puntaje y contadores del simulacro. |
| `Assets/Scripts/Emergencia/GestorResultadosSimulacro.cs` | Validacion de victoria/derrota y pantalla final. |
| `Assets/Scripts/Emergencia/AgenteAutonomo.cs` | Patrulla, evacuacion, reintentos de ruta y validacion fisica. |
| `Assets/Scripts/Emergencia/BloqueoRutaDinamico.cs` | Obstaculo dinamico y recalcado de rutas. |
| `Assets/Editor/FicctIssue5Tools.cs` | Herramientas manuales de escena, rescates y diagnostico. |

## Limitaciones conocidas

- Las aulas estan parcialmente delimitadas; debe revisarse visualmente la separacion final entre aulas, pasillos y puertas antes de una entrega de produccion.
- La evacuacion autonoma requiere validacion completa durante la ejecucion. El diagnostico de configuracion registro `20/20` rutas `PathComplete`, pero ese resultado no sustituye una prueba en Play Mode de movimiento, evitacion y salida al patio.
- No se declaran pruebas de ejecucion, compilaciones finales de Windows ni videos como realizadas en esta documentacion.

## Descargas y demostracion

El ejecutable de Windows y el video de demostracion estaran disponibles en **GitHub Releases** cuando se publiquen. Esta seccion no incluye enlaces hasta que esos recursos existan.
