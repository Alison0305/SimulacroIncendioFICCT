using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class FicctIssue5Tools
{
    const string NavigationRootName = "NavMeshSectoresFICCT";
    const string PeopleRootName = "PersonajesFICCT";
    const string PointsRootName = "PuntosNavegacionFICCT";
    const string ExteriorNavigationRootName = "NavMeshExteriorFICCT";
    const string NavigationFolder = "Assets/Navigation/FICCT";
    const int AutonomousNpcTarget = 20;
    const int RescueNpcCount = 3;
    const int GeneratedNpcCount = AutonomousNpcTarget + RescueNpcCount;
    static readonly float[] Floors = { 0.33f, 3.93f, 7.53f, 11.13f, 14.73f };

    [MenuItem("Tools/FICCT/Generar NavMesh optimizado")]
    static void GenerateOptimizedNavMesh()
    {
        try
        {
            EnsureFolder("Assets/Navigation", "FICCT");
            DeleteSceneRoot(NavigationRootName);
            Transform root = new GameObject(NavigationRootName).transform;
            int completed = 0;

            for (int level = 0; level < Floors.Length; level++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("FICCT NavMesh", $"Horneando piso {level + 1} de {Floors.Length}", level / (float)Floors.Length))
                    break;

                BuildSector(root, level, Floors[level]);
                completed++;
            }

            if (completed == Floors.Length)
                CreateVerticalLinks(root);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log($"FICCT: NavMesh generado en {completed}/{Floors.Length} sectores.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    [MenuItem("Tools/FICCT/Generar personajes autonomos")]
    static void GenerateAutonomousPeople()
    {
        if (!NavMesh.SamplePosition(new Vector3(0f, Floors[0], -10f), out _, 20f, NavMesh.AllAreas))
        {
            EditorUtility.DisplayDialog("FICCT", "Primero ejecuta Tools > FICCT > Generar NavMesh optimizado.", "Aceptar");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Persona.prefab");
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro Assets/Prefabs/Persona.prefab.", "Aceptar");
            return;
        }

        DeleteSceneRoot(PeopleRootName);
        DeleteSceneRoot(PointsRootName);
        Transform pointsRoot = new GameObject(PointsRootName).transform;
        List<Transform> destinations = CreateDestinations(pointsRoot);
        Transform meetingPoint = CreateMeetingPoint(pointsRoot);
        Transform peopleRoot = new GameObject(PeopleRootName).transform;

        int created = 0;
        try
        {
            for (int index = 0; index < GeneratedNpcCount; index++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("FICCT personajes", $"Creando agente {index + 1} de {GeneratedNpcCount}", index / (float)GeneratedNpcCount))
                    break;

                Transform desired = destinations[index % destinations.Count];
                if (!NavMesh.SamplePosition(desired.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                    continue;

                GameObject person = (GameObject)PrefabUtility.InstantiatePrefab(prefab, peopleRoot);
                person.name = index == 0 ? "Persona_EsperaOrientacion" : $"Persona_Autonoma_{index:00}";
                person.transform.position = hit.position;

                NavMeshAgent agent = person.GetComponent<NavMeshAgent>();
                agent.speed = 1.25f + (index % 5) * 0.22f;
                agent.acceleration = 7f + (index % 4);
                agent.avoidancePriority = 20 + index * 3;
                agent.stoppingDistance = 0.35f;
                agent.autoTraverseOffMeshLink = true;

                PersonaEvacuando evacuation = person.GetComponent<PersonaEvacuando>();
                SerializedObject evacuationData = new SerializedObject(evacuation);
                evacuationData.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint;
                evacuationData.ApplyModifiedPropertiesWithoutUndo();

                AgenteAutonomo autonomous = person.GetComponent<AgenteAutonomo>();
                if (autonomous == null)
                    autonomous = person.AddComponent<AgenteAutonomo>();
                ConfigureAutonomousAgent(autonomous, destinations, meetingPoint, evacuation, index);
                created++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"FICCT: personajes autonomos creados={created}.");
    }

    [MenuItem("Tools/FICCT/Generar NavMesh exterior")]
    static void GenerateExteriorNavMesh()
    {
        Transform exterior = GameObject.Find("Exterior")?.transform;
        Transform pavement = exterior?.Find("Pavimento");
        if (pavement == null || pavement.GetComponent<Collider>() == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro el suelo exterior transitable Exterior/Pavimento con collider.", "Aceptar");
            return;
        }

        EnsureFolder("Assets/Navigation", "FICCT");
        DeleteSceneRoot(ExteriorNavigationRootName);
        AssetDatabase.DeleteAsset($"{NavigationFolder}/NavMesh_Exterior.asset");

        Transform root = new GameObject(ExteriorNavigationRootName).transform;
        NavMeshSurface surface = root.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~0;
        surface.center = new Vector3(0f, -0.2f, 0f);
        // El volumen alcanza Pavimento y PlataformaEntrada, pero queda bajo el suelo interior.
        surface.size = new Vector3(66f, 0.8f, 46f);
        surface.overrideVoxelSize = true;
        surface.voxelSize = 0.12f;
        surface.overrideTileSize = true;
        surface.tileSize = 64;
        surface.minRegionArea = 0.5f;
        surface.buildHeightMesh = false;
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
        {
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            throw new InvalidOperationException("No se pudo generar el NavMesh exterior.");
        }

        AssetDatabase.CreateAsset(surface.navMeshData, $"{NavigationFolder}/NavMesh_Exterior.asset");
        int validLinks = CreateExteriorLinks(root);
        Transform meetingPoint = EnsureExteriorMeetingPoint();
        bool completeRoute = meetingPoint != null && HasCompleteRouteFromGroundFloor(meetingPoint.position);

        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog(
            "FICCT NavMesh exterior",
            $"NavMesh exterior generado. Enlaces de salida validados: {validLinks}. Ruta completa al punto de encuentro: {(completeRoute ? "si" : "no")}.",
            "Aceptar");
    }

    [MenuItem("Tools/FICCT/Corregir colisiones NPCs")]
    static void CorrectNpcCollisions()
    {
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        if (peopleRoot == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro PersonajesFICCT.", "Aceptar");
            return;
        }

        int configured = 0;
        int misalignedVisuals = 0;
        foreach (NavMeshAgent agent in peopleRoot.GetComponentsInChildren<NavMeshAgent>(true))
        {
            Undo.RecordObject(agent, "Corregir colisiones NPCs");
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.baseOffset = 0f;
            agent.autoRepath = true;
            agent.autoTraverseOffMeshLink = true;
            agent.updatePosition = true;
            agent.updateRotation = true;
            agent.updateUpAxis = true;
            EditorUtility.SetDirty(agent);
            configured++;

            Transform visual = agent.transform.Find("AparienciaHumana");
            if (visual == null || visual.localPosition.sqrMagnitude > 0.0001f)
                misalignedVisuals++;
        }

        List<string> defectiveLinks = FindLinksCrossingSolidGeometry();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        string linkReport = defectiveLinks.Count == 0
            ? "Todos los enlaces revisados estan libres de muros y ventanas."
            : $"Enlaces que atraviesan geometria solida: {string.Join(", ", defectiveLinks)}. Sector a corregir manualmente: {NavigationRootName}.";
        EditorUtility.DisplayDialog("FICCT colisiones NPCs", $"Agentes configurados: {configured}. Visuales desalineados: {misalignedVisuals}. {linkReport}", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Simplificar puertas y corregir salida")]
    static void SimplifyDoorsAndRepairAlternativeExit()
    {
        int configuredDoors = 0;
        foreach (PuertaInteractiva door in UnityEngine.Object.FindObjectsByType<PuertaInteractiva>(FindObjectsInactive.Exclude))
        {
            Undo.RecordObject(door, "Simplificar puertas FICCT");
            SerializedObject data = new SerializedObject(door);
            data.FindProperty("abrirAlIniciar").boolValue = true;
            data.FindProperty("mantenerAbiertaDuranteEmergencia").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(door);
            configuredDoors++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT puertas", $"Puertas configuradas abiertas al iniciar: {configuredDoors}. Los enlaces NavMesh no se modificaron.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Restaurar conexion exterior")]
    static void RestoreExteriorConnection()
    {
        NavMeshLink exteriorLink = null;
        foreach (NavMeshLink link in UnityEngine.Object.FindObjectsByType<NavMeshLink>(FindObjectsInactive.Exclude))
        {
            if (link.transform.parent != null && link.transform.parent.name == "EnlacesSalidaExterior")
            {
                exteriorLink = link;
                break;
            }
        }

        if (exteriorLink == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro el enlace exterior existente. No se crearon enlaces nuevos.", "Aceptar");
            return;
        }

        Vector3 start = exteriorLink.transform.TransformPoint(exteriorLink.startPoint);
        Vector3 end = exteriorLink.transform.TransformPoint(exteriorLink.endPoint);
        if (LinkCrossesWallOrWindow(start, end))
        {
            EditorUtility.DisplayDialog("FICCT", "El enlace exterior existente cruza un muro o ventana. No se activo para evitar una ruta invalida.", "Aceptar");
            return;
        }

        Undo.RecordObject(exteriorLink, "Restaurar conexion exterior FICCT");
        exteriorLink.activated = true;
        exteriorLink.bidirectional = true;
        EditorUtility.SetDirty(exteriorLink);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT conexion exterior", "Conexion exterior existente restaurada. Ejecuta Validar y corregir evacuacion para confirmar las rutas de los 20 NPCs.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Configurar rescates, misiones y extintor")]
    static void ConfigureRescuesMissionsAndExtinguisher()
    {
        GameObject player = GameObject.Find("Jugador");
        GameObject meetingPoint = GameObject.Find("PuntoEncuentroFicticio");
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        GameObject cameraObject = GameObject.Find("Main Camera");
        if (player == null || meetingPoint == null || peopleRoot == null || cameraObject == null)
        {
            EditorUtility.DisplayDialog("FICCT", "Faltan Jugador, Main Camera, PersonajesFICCT o PuntoEncuentroFicticio.", "Aceptar");
            return;
        }

        GameObject system = GameObject.Find("SistemaMisionesFICCT") ?? new GameObject("SistemaMisionesFICCT");
        GetOrAdd<EstadoSimulacro>(system);
        GetOrAdd<SeguidorJugador>(player);
        ExtintorJugador extinguisher = GetOrAdd<ExtintorJugador>(player);

        GameObject viewModel = FindOrCreateExtinguisherView(cameraObject.transform);
        SerializedObject extinguisherData = new SerializedObject(extinguisher);
        extinguisherData.FindProperty("camara").objectReferenceValue = cameraObject.transform;
        extinguisherData.FindProperty("modeloVista").objectReferenceValue = viewModel;
        extinguisherData.ApplyModifiedPropertiesWithoutUndo();

        int configuredRescues = ConfigureRescuablePeople(peopleRoot, player.transform, meetingPoint.transform);
        ConfigureAlarmButton(player.transform);
        ConfigureWorldExtinguisher(player.transform);
        ConfigureSmallFire();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT rescates", $"Configuracion inicial completada: {configuredRescues} rescatables. Para el examen de seis, usa Configurar examen Decanato y puntuacion.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Configurar examen Decanato y puntuacion")]
    static void ConfigureDeanExamAndScoring()
    {
        GameObject player = GameObject.Find("Jugador");
        Transform meetingPoint = GameObject.Find("PuntoEncuentroFicticio")?.transform;
        Collider meetingZone = meetingPoint != null ? meetingPoint.Find("ZonaEncuentroFICCT")?.GetComponent<Collider>() : null;
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Persona.prefab");
        if (player == null || meetingPoint == null || meetingZone == null || peopleRoot == null || prefab == null)
        {
            EditorUtility.DisplayDialog("FICCT examen", "Faltan Jugador, PuntoEncuentroFicticio/ZonaEncuentroFICCT, PersonajesFICCT o Assets/Prefabs/Persona.prefab.", "Aceptar");
            return;
        }
        if (!ValidateExamMaterials())
        {
            EditorUtility.DisplayDialog("FICCT examen", "Falta un material requerido del examen. No se modifico la escena.", "Aceptar");
            return;
        }

        PersonaRescatable[] existing = UnityEngine.Object.FindObjectsByType<PersonaRescatable>(FindObjectsInactive.Include);
        Array.Sort(existing, (first, second) => string.CompareOrdinal(first.gameObject.name, second.gameObject.name));
        var baseRescues = new List<GameObject>();
        foreach (PersonaRescatable rescue in existing)
            if (!rescue.gameObject.name.StartsWith("RescatableExamen_", StringComparison.Ordinal) && baseRescues.Count < 3)
                baseRescues.Add(rescue.gameObject);
        if (baseRescues.Count < 3)
        {
            EditorUtility.DisplayDialog("FICCT examen", "Se requieren tres rescatables existentes para reutilizarlos. No se modifico la escena.", "Aceptar");
            return;
        }

        CreateDeanOffice();

        GameObject[] people =
        {
            baseRescues[0], baseRescues[1], baseRescues[2],
            GetOrCreateExamPerson("RescatableExamen_Docente1", prefab, peopleRoot.transform),
            GetOrCreateExamPerson("RescatableExamen_Docente2", prefab, peopleRoot.transform),
            GetOrCreateExamPerson("RescatableExamen_Decano", prefab, peopleRoot.transform)
        };
        PersonaRescatable.RolRescate[] roles =
        {
            PersonaRescatable.RolRescate.Estudiante, PersonaRescatable.RolRescate.Estudiante, PersonaRescatable.RolRescate.Estudiante,
            PersonaRescatable.RolRescate.Docente, PersonaRescatable.RolRescate.Docente, PersonaRescatable.RolRescate.Decano
        };
        int[] points = { 10, 10, 10, 30, 30, 100 };
        Vector3[] positions =
        {
            new Vector3(-10f, Floors[0], 6f), new Vector3(10f, Floors[0], 6f), new Vector3(-10f, Floors[1], 6f),
            new Vector3(10f, Floors[1], 6f), new Vector3(-10f, Floors[2], 6f), new Vector3(12f, Floors[2], 8f)
        };
        for (int index = 0; index < people.Length; index++)
            ConfigureExamRescue(people[index], roles[index], points[index], positions[index], player.transform, meetingPoint, meetingZone);

        GameObject system = GameObject.Find("SistemaMisionesFICCT") ?? new GameObject("SistemaMisionesFICCT");
        GetOrAdd<EstadoSimulacro>(system);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT examen", "Decanato y seis rescatables configurados. No se regeneraron NavMesh ni NPCs autonomos. Guarda la escena y valida en Play Mode.", "Aceptar");
    }

    static bool ValidateExamMaterials()
    {
        foreach (string path in new[]
        {
            "Assets/Materiales/FICCT/Mat_FICCT_Azul.mat",
            "Assets/Materiales/FICCT/Mat_FICCT_Aluminio.mat",
            "Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat",
            "Assets/Materiales/FICCT/Mat_FICCT_Blanco.mat",
            "Assets/Materiales/FICCT/Mat_FICCT_Madera.mat"
        })
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
            {
                Debug.LogError($"FICCT examen: material requerido no encontrado: {path}");
                return false;
            }
        }
        return true;
    }

    static GameObject GetOrCreateExamPerson(string name, GameObject prefab, Transform parent)
    {
        GameObject person = GameObject.Find(name);
        if (person != null)
            return person;
        person = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        person.name = name;
        return person;
    }

    static void ConfigureExamRescue(GameObject person, PersonaRescatable.RolRescate role, int points, Vector3 position, Transform player, Transform meetingPoint, Collider meetingZone)
    {
        person.transform.position = position;
        NavMeshAgent agent = person.GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        AgenteAutonomo autonomous = person.GetComponent<AgenteAutonomo>();
        if (autonomous != null) autonomous.enabled = false;
        PersonaEvacuando evacuation = person.GetComponent<PersonaEvacuando>();
        if (evacuation != null) evacuation.enabled = false;
        CharacterController controller = GetOrAdd<CharacterController>(person);
        controller.radius = 0.32f;
        controller.height = 1.8f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.stepOffset = 0.25f;

        Material clothes = role == PersonaRescatable.RolRescate.Estudiante
            ? LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Azul.mat")
            : role == PersonaRescatable.RolRescate.Docente
                ? LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Aluminio.mat")
                : LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat");
        BuildHuman(person, LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Blanco.mat"), LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Madera.mat"), LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat"), clothes);
        AparienciaHumanaNpc appearance = person.GetComponent<AparienciaHumanaNpc>();
        if (appearance != null) appearance.enabled = false;
        Transform visual = person.transform.Find("AparienciaHumana");
        TextMesh label = CreateExamLabel(person.transform);
        PersonaRescatable rescue = GetOrAdd<PersonaRescatable>(person);
        SerializedObject data = new SerializedObject(rescue);
        data.FindProperty("jugador").objectReferenceValue = player;
        data.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint;
        data.FindProperty("zonaEncuentro").objectReferenceValue = meetingZone;
        data.FindProperty("modeloVisual").objectReferenceValue = visual;
        data.FindProperty("identificacion").objectReferenceValue = label;
        data.FindProperty("rol").enumValueIndex = (int)role;
        data.FindProperty("puntos").intValue = points;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static TextMesh CreateExamLabel(Transform person)
    {
        Transform existing = person.Find("IdentificacionExamen");
        GameObject label = existing != null ? existing.gameObject : new GameObject("IdentificacionExamen");
        label.transform.SetParent(person, false);
        label.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        TextMesh text = GetOrAdd<TextMesh>(label);
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.055f;
        text.fontSize = 54;
        text.color = Color.white;
        MeshRenderer renderer = label.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.enabled = true;
        return text;
    }

    static void CreateDeanOffice()
    {
        DeleteSceneRoot("ExamenDecanatoFICCT");
        Transform root = new GameObject("ExamenDecanatoFICCT").transform;
        float floor = Floors[2];
        Material wall = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Aluminio.mat");
        Material furniture = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat");
        CreateOfficeCube(root, "MuroDecanatoPosterior", new Vector3(12f, floor + 1.4f, 10.5f), new Vector3(6f, 2.8f, 0.25f), wall, true);
        CreateOfficeCube(root, "MuroDecanatoIzquierdo", new Vector3(9f, floor + 1.4f, 8f), new Vector3(0.25f, 2.8f, 5f), wall, true);
        CreateOfficeCube(root, "MuroDecanatoDerecho", new Vector3(15f, floor + 1.4f, 8f), new Vector3(0.25f, 2.8f, 5f), wall, true);
        CreateOfficeCube(root, "FrenteDecanatoIzquierdo", new Vector3(10f, floor + 1.4f, 5.5f), new Vector3(2f, 2.8f, 0.25f), wall, true);
        CreateOfficeCube(root, "FrenteDecanatoDerecho", new Vector3(14f, floor + 1.4f, 5.5f), new Vector3(2f, 2.8f, 0.25f), wall, true);
        CreateOfficeCube(root, "EscritorioDecanato", new Vector3(12f, floor + 0.75f, 9.4f), new Vector3(2.3f, 0.75f, 0.8f), furniture, false);
        CreateOfficeCube(root, "SillaDecanato", new Vector3(12f, floor + 0.45f, 8.55f), new Vector3(0.7f, 0.9f, 0.7f), furniture, false);
        CreateOfficeCube(root, "ArchivadorDecanato", new Vector3(14.3f, floor + 0.7f, 9.6f), new Vector3(0.55f, 1.4f, 0.65f), furniture, false);
        GameObject sign = new GameObject("LetreroDecanato");
        sign.transform.SetParent(root, false);
        sign.transform.position = new Vector3(12f, floor + 2.8f, 5.3f);
        sign.transform.rotation = Quaternion.LookRotation(Vector3.back);
        TextMesh text = sign.AddComponent<TextMesh>();
        text.text = "DECANATO";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.11f;
        text.fontSize = 90;
        text.color = Color.white;
    }

    static void CreateOfficeCube(Transform parent, string name, Vector3 position, Vector3 scale, Material material, bool collider)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.position = position;
        item.transform.localScale = scale;
        item.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!collider)
            UnityEngine.Object.DestroyImmediate(item.GetComponent<Collider>());
    }

    [MenuItem("Tools/FICCT/Configurar indicadores de objetivos")]
    static void ConfigureObjectiveIndicators()
    {
        GameObject meetingPoint = GameObject.Find("PuntoEncuentroFicticio");
        GameObject alarm = GameObject.Find("BotonAlarmaFICCT");
        GameObject extinguisher = GameObject.Find("ExtintorFICCT");
        if (meetingPoint == null || alarm == null || extinguisher == null)
        {
            EditorUtility.DisplayDialog("FICCT", "Primero ejecuta Configurar rescates, misiones y extintor.", "Aceptar");
            return;
        }

        ConfigureObjectiveMarker(meetingPoint, "PUNTO DE ENCUENTRO", 3.6f, false, null, null, null, Color.green);
        CreateMeetingZone(meetingPoint.transform);

        BotonAlarmaInteractivo alarmComponent = alarm.GetComponent<BotonAlarmaInteractivo>();
        ExtintorInteractuable extinguisherComponent = extinguisher.GetComponent<ExtintorInteractuable>();
        ConfigureObjectiveMarker(alarm, "ALARMA", 2.2f, true, null, alarmComponent, null, Color.yellow);
        ConfigureObjectiveMarker(extinguisher, "EXTINTOR", 2.2f, true, null, null, extinguisherComponent, Color.yellow);

        int rescues = 0;
        foreach (PersonaRescatable person in UnityEngine.Object.FindObjectsByType<PersonaRescatable>(FindObjectsInactive.Exclude))
        {
            ConfigureObjectiveMarker(person.gameObject, "PERSONA EN RIESGO", 3.1f + rescues * 0.18f, true, person, null, null, Color.red);
            rescues++;
        }
        CreateExitSigns();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT indicadores", $"Indicadores configurados. Personas marcadas: {rescues}.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Corregir ubicacion de objetivos")]
    static void CorrectObjectiveLocations()
    {
        GameObject meetingPoint = GameObject.Find("PuntoEncuentroFicticio");
        GameObject alarm = GameObject.Find("BotonAlarmaFICCT");
        GameObject extinguisher = GameObject.Find("ExtintorFICCT");
        if (meetingPoint == null || alarm == null || extinguisher == null)
        {
            EditorUtility.DisplayDialog("FICCT", "Faltan objetivos configurados. Ejecuta primero Configurar rescates, misiones y extintor.", "Aceptar");
            return;
        }

        // Junto al extremo exterior del enlace UmbralSalida_00: suelo exterior continuo y sin ventana.
        meetingPoint.transform.position = new Vector3(-19f, -0.25f, -1.5f);
        Collider meetingZone = ConfigureMeetingZone(meetingPoint.transform);
        foreach (PersonaRescatable person in UnityEngine.Object.FindObjectsByType<PersonaRescatable>(FindObjectsInactive.Exclude))
        {
            SerializedObject rescueData = new SerializedObject(person);
            rescueData.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint.transform;
            rescueData.FindProperty("zonaEncuentro").objectReferenceValue = meetingZone;
            rescueData.ApplyModifiedPropertiesWithoutUndo();
        }

        alarm.transform.position = new Vector3(2f, 1.4f, -8f);
        alarm.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        extinguisher.SetActive(true);
        extinguisher.transform.position = new Vector3(1.3f, 0.93f, -8f);
        extinguisher.transform.rotation = Quaternion.identity;

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT objetivos", "Punto de encuentro, zona de rescate, alarma y extintor reubicados. Ejecuta Configurar indicadores de objetivos y guarda la escena.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Configurar incendio, humo y supervivencia")]
    static void ConfigureFireSmokeAndSurvival()
    {
        GameObject player = GameObject.Find("Jugador");
        GameObject system = GameObject.Find("SistemaMisionesFICCT") ?? new GameObject("SistemaMisionesFICCT");
        if (player == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro Jugador.", "Aceptar");
            return;
        }

        AudioClip sirenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Alarma.wav");
        AudioClip fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fuego.wav");
        AudioSource siren = GetOrAdd<AudioSource>(system);
        siren.clip = sirenClip;
        siren.loop = true;
        siren.playOnAwake = false;
        siren.spatialBlend = 0f;
        siren.volume = 0.55f;
        GetOrAdd<SirenaEmergencia>(system);

        Fuego[] fires = UnityEngine.Object.FindObjectsByType<Fuego>(FindObjectsInactive.Exclude);
        Array.Sort(fires, (first, second) => string.CompareOrdinal(first.gameObject.name, second.gameObject.name));
        for (int index = 0; index < fires.Length; index++)
        {
            SerializedObject fireData = new SerializedObject(fires[index]);
            fireData.FindProperty("esPequeno").boolValue = index == 0;
            fireData.FindProperty("obstaculoAsociado").objectReferenceValue = fires[index].GetComponent<Collider>();
            AudioSource fireAudio = fires[index].GetComponent<AudioSource>();
            if (fireAudio != null)
                fireAudio.clip = fireClip;
            Light fireLight = fires[index].GetComponentInChildren<Light>(true);
            if (fireLight != null)
                fireLight.shadows = LightShadows.None;
            foreach (ParticleSystem particles in fires[index].GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = particles.main;
                main.maxParticles = 40;
                ParticleSystem.EmissionModule emission = particles.emission;
                emission.rateOverTime = 12f;
            }
            fireData.ApplyModifiedPropertiesWithoutUndo();
            if (index == 0)
                ConfigureObjectiveMarker(fires[index].gameObject, "FUEGO PEQUENO - EXTINGUIBLE", 2.4f, true, null, null, null, Color.cyan);
        }

        PropagacionIncendio propagation = GetOrAdd<PropagacionIncendio>(system);
        SerializedObject propagationData = new SerializedObject(propagation);
        SerializedProperty focus = propagationData.FindProperty("focos");
        focus.arraySize = fires.Length;
        for (int index = 0; index < fires.Length; index++)
            focus.GetArrayElementAtIndex(index).objectReferenceValue = fires[index];
        propagationData.ApplyModifiedPropertiesWithoutUndo();

        HumoAmbiente smoke = UnityEngine.Object.FindAnyObjectByType<HumoAmbiente>();
        if (smoke != null)
        {
            SerializedObject smokeData = new SerializedObject(smoke);
            smokeData.FindProperty("jugador").objectReferenceValue = player.GetComponent<SaludJugador>();
            smokeData.FindProperty("controlador").objectReferenceValue = player.GetComponent<ControladorPrimeraPersona>();
            smokeData.FindProperty("colorHumo").colorValue = new Color(0.38f, 0.38f, 0.38f);
            smokeData.FindProperty("densidadMaxima").floatValue = 0.018f;
            smokeData.FindProperty("segundosHastaMaximo").floatValue = 90f;
            smokeData.FindProperty("danoPorSegundoDePie").floatValue = 0.5f;
            smokeData.FindProperty("danoPorSegundoAgachado").floatValue = 0.1f;
            smokeData.FindProperty("retrasoDano").floatValue = 60f;
            Transform safeZone = GameObject.Find("PuntoEncuentroFicticio")?.transform.Find("ZonaEncuentroFICCT");
            smokeData.FindProperty("zonaExteriorSegura").objectReferenceValue = safeZone != null ? safeZone.GetComponent<Collider>() : null;
            smokeData.ApplyModifiedPropertiesWithoutUndo();
        }

        SaludJugador health = player.GetComponent<SaludJugador>();
        if (health != null)
        {
            SerializedObject healthData = new SerializedObject(health);
            healthData.FindProperty("vidaMaxima").floatValue = 100f;
            healthData.FindProperty("danoPorSegundo").floatValue = 5f;
            healthData.FindProperty("segundosEnLlamas").floatValue = 0f;
            healthData.ApplyModifiedPropertiesWithoutUndo();
        }

        foreach (PuertaInteractiva door in UnityEngine.Object.FindObjectsByType<PuertaInteractiva>(FindObjectsInactive.Exclude))
        {
            SerializedObject doorData = new SerializedObject(door);
            doorData.FindProperty("abrirAlIniciar").boolValue = true;
            doorData.FindProperty("mantenerAbiertaDuranteEmergencia").boolValue = true;
            doorData.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT supervivencia", $"Sirena configurada y focos reutilizados: {fires.Length}. El primer foco es extinguible; los demas son grandes.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Corregir evacuacion y humo")]
    static void FixEvacuationAndSmoke()
    {
        Transform meetingPoint = GameObject.Find("PuntoEncuentroFicticio")?.transform;
        HumoAmbiente smoke = UnityEngine.Object.FindAnyObjectByType<HumoAmbiente>();
        GameObject player = GameObject.Find("Jugador");
        if (meetingPoint == null || smoke == null || player == null)
        {
            EditorUtility.DisplayDialog("FICCT evacuacion y humo", "Faltan PuntoEncuentroFicticio, HumoAmbiente o Jugador. No se modifico la escena.", "Aceptar");
            return;
        }

        Collider ramp = GameObject.Find("RampaEntrada")?.GetComponent<Collider>();
        bool rampLink = ramp != null && RefreshEntranceRampLink(ramp);
        int configured = 0;
        int complete = 0;
        int offNavMesh = 0;
        foreach (AgenteAutonomo autonomous in UnityEngine.Object.FindObjectsByType<AgenteAutonomo>(FindObjectsInactive.Exclude))
        {
            if (autonomous.GetComponent<PersonaRescatable>() != null)
                continue;
            NavMeshAgent agent = autonomous.GetComponent<NavMeshAgent>();
            if (agent == null)
                continue;

            Undo.RecordObject(agent, "Configurar evacuacion autonoma");
            agent.enabled = true;
            agent.autoRepath = true;
            if (IsAgentReady(agent)) agent.isStopped = false;
            SerializedObject data = new SerializedObject(autonomous);
            data.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint;
            data.FindProperty("esperaOrientacion").boolValue = false;
            SerializedProperty exits = data.FindProperty("destinosEvacuacion");
            exits.arraySize = 1;
            exits.GetArrayElementAtIndex(0).objectReferenceValue = meetingPoint;
            data.ApplyModifiedPropertiesWithoutUndo();
            configured++;

            if (NavMesh.SamplePosition(agent.transform.position, out _, 1f, NavMesh.AllAreas))
            {
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(agent.transform.position, meetingPoint.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                    complete++;
            }
            else
                offNavMesh++;
        }

        SerializedObject smokeData = new SerializedObject(smoke);
        smokeData.FindProperty("colorHumo").colorValue = new Color(0.38f, 0.38f, 0.38f);
        smokeData.FindProperty("densidadMaxima").floatValue = 0.018f;
        smokeData.FindProperty("segundosHastaMaximo").floatValue = 90f;
        smokeData.FindProperty("jugador").objectReferenceValue = player.GetComponent<SaludJugador>();
        smokeData.FindProperty("controlador").objectReferenceValue = player.GetComponent<ControladorPrimeraPersona>();
        smokeData.FindProperty("zonaExteriorSegura").objectReferenceValue = meetingPoint.Find("ZonaEncuentroFICCT")?.GetComponent<Collider>();
        smokeData.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT evacuacion y humo", $"Autonomos configurados: {configured}. Rutas PathComplete actuales: {complete}/{configured}. Fuera de NavMesh: {offNavMesh}. Enlace de RampaEntrada: {(rampLink ? "actualizado" : "no disponible")}. No se regenero el NavMesh.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Corregir extintor y evacuacion autonoma")]
    static void FixExtinguisherAndAutonomousEvacuation()
    {
        Transform meetingPoint = GameObject.Find("PuntoEncuentroFicticio")?.transform;
        Collider safeZone = meetingPoint != null ? meetingPoint.Find("ZonaEncuentroFICCT")?.GetComponent<Collider>() : null;
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Persona.prefab");
        if (meetingPoint == null || safeZone == null || peopleRoot == null || prefab == null)
        {
            EditorUtility.DisplayDialog("FICCT evacuacion", "Faltan punto de encuentro, zona segura, PersonajesFICCT o el prefab Persona. No se modifico la escena.", "Aceptar");
            return;
        }

        List<Vector3> targetPositions = GetSafeEvacuationPositions(safeZone.bounds, meetingPoint.position);
        if (targetPositions.Count < 3)
        {
            EditorUtility.DisplayDialog("FICCT evacuacion", "El NavMesh actual no cubre suficientes posiciones dentro de la zona segura. No se modificaron agentes.", "Aceptar");
            return;
        }

        var autonomous = new List<AgenteAutonomo>();
        foreach (AgenteAutonomo controller in UnityEngine.Object.FindObjectsByType<AgenteAutonomo>(FindObjectsInactive.Exclude))
        {
            NavMeshAgent agent = controller.GetComponent<NavMeshAgent>();
            if (controller.GetComponent<PersonaRescatable>() == null && agent != null && controller.isActiveAndEnabled)
                autonomous.Add(controller);
        }

        int missing = Mathf.Max(0, AutonomousNpcTarget - autonomous.Count);
        for (int index = 0; index < missing; index++)
        {
            Transform source = autonomous.Count > 0 ? autonomous[index % autonomous.Count].transform : peopleRoot.transform;
            Vector3 desired = source.position + new Vector3((index + 1) * 1.1f, 0f, (index % 2 == 0 ? 1f : -1f) * 1.1f);
            if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                continue;
            GameObject person = (GameObject)PrefabUtility.InstantiatePrefab(prefab, peopleRoot.transform);
            person.name = $"Persona_Autonoma_Extra_{index + 1:00}";
            person.transform.position = hit.position;
            AgenteAutonomo controller = GetOrAdd<AgenteAutonomo>(person);
            autonomous.Add(controller);
        }

        Transform targetsRoot = GameObject.Find("DestinosEvacuacionAutonomaFICCT")?.transform;
        if (targetsRoot != null)
            UnityEngine.Object.DestroyImmediate(targetsRoot.gameObject);
        targetsRoot = new GameObject("DestinosEvacuacionAutonomaFICCT").transform;
        var targets = new List<Transform>();
        for (int index = 0; index < targetPositions.Count; index++)
        {
            Transform target = new GameObject($"DestinoPatio_{index:00}").transform;
            target.SetParent(targetsRoot, false);
            target.position = targetPositions[index];
            targets.Add(target);
        }

        int complete = 0;
        for (int index = 0; index < autonomous.Count; index++)
        {
            AgenteAutonomo controller = autonomous[index];
            NavMeshAgent agent = controller.GetComponent<NavMeshAgent>();
            if (agent == null || controller.GetComponent<PersonaRescatable>() != null)
                continue;
            Undo.RecordObject(agent, "Configurar evacuacion autonoma");
            agent.enabled = true;
            if (IsAgentReady(agent)) agent.isStopped = false;
            agent.autoRepath = true;
            agent.speed = 3.4f + (index % 5) * 0.15f;
            agent.acceleration = 9f + (index % 3);
            ConfigureAutonomousEvacuationTargets(controller, agent.GetComponent<PersonaEvacuando>(), targets, index);
            var path = new NavMeshPath();
            Transform destination = targets[index % targets.Count];
            if (NavMesh.CalculatePath(agent.transform.position, destination.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                complete++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT extintor y evacuacion", $"Material del extintor: polvo blanco URP al iniciar Play Mode. Autonomos configurados: {autonomous.Count}/{AutonomousNpcTarget}. Rutas PathComplete: {complete}/{autonomous.Count}. No se regeneraron NavMesh ni personajes existentes.", "Aceptar");
    }

    static List<Vector3> GetSafeEvacuationPositions(Bounds zone, Vector3 fallback)
    {
        Vector2[] offsets = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero };
        var positions = new List<Vector3>();
        foreach (Vector2 offset in offsets)
        {
            Vector3 desired = new Vector3(zone.center.x + offset.x * zone.extents.x, fallback.y, zone.center.z + offset.y * zone.extents.z);
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 2f, NavMesh.AllAreas) && hit.position.x >= zone.min.x && hit.position.x <= zone.max.x && hit.position.z >= zone.min.z && hit.position.z <= zone.max.z)
                positions.Add(hit.position);
        }
        return positions;
    }

    static void ConfigureAutonomousEvacuationTargets(AgenteAutonomo controller, PersonaEvacuando evacuation, List<Transform> targets, int index)
    {
        SerializedObject data = new SerializedObject(controller);
        data.FindProperty("esperaOrientacion").boolValue = false;
        data.FindProperty("puntoEncuentro").objectReferenceValue = targets[index % targets.Count];
        SerializedProperty exits = data.FindProperty("destinosEvacuacion");
        exits.arraySize = targets.Count;
        for (int target = 0; target < targets.Count; target++)
            exits.GetArrayElementAtIndex(target).objectReferenceValue = targets[(index + target) % targets.Count];
        data.ApplyModifiedPropertiesWithoutUndo();

        if (evacuation != null)
        {
            SerializedObject evacuationData = new SerializedObject(evacuation);
            evacuationData.FindProperty("puntoEncuentro").objectReferenceValue = targets[index % targets.Count];
            evacuationData.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static bool IsAgentReady(NavMeshAgent agent)
    {
        return agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
    }

    [MenuItem("Tools/FICCT/Completar aulas humo y evacuacion")]
    static void CompleteClassroomsSmokeAndEvacuation()
    {
        Transform meetingPoint = GameObject.Find("PuntoEncuentroFicticio")?.transform;
        Collider safeZone = meetingPoint != null ? meetingPoint.Find("ZonaEncuentroFICCT")?.GetComponent<Collider>() : null;
        HumoAmbiente smoke = UnityEngine.Object.FindAnyObjectByType<HumoAmbiente>();
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Persona.prefab");
        Material wallMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_FICCT_Aluminio.mat");
        if (meetingPoint == null || safeZone == null || smoke == null || peopleRoot == null || prefab == null || wallMaterial == null)
        {
            EditorUtility.DisplayDialog("FICCT completar", "Faltan referencias requeridas (punto seguro, humo, personajes, prefab o material). No se modifico la escena.", "Aceptar");
            return;
        }

        int walls = CreateClassroomSeparators(wallMaterial);
        SerializedObject smokeData = new SerializedObject(smoke);
        smokeData.FindProperty("colorHumo").colorValue = new Color(0.38f, 0.38f, 0.38f);
        smokeData.FindProperty("densidadMaxima").floatValue = 0.018f;
        smokeData.FindProperty("segundosHastaMaximo").floatValue = 90f;
        smokeData.ApplyModifiedPropertiesWithoutUndo();

        List<Vector3> targetPositions = GetSafeEvacuationPositions(safeZone.bounds, meetingPoint.position);
        if (targetPositions.Count < 3)
        {
            EditorUtility.DisplayDialog("FICCT completar", "Las aulas fueron delimitadas, pero el NavMesh no cubre tres posiciones en la zona segura. No se modificaron agentes.", "Aceptar");
            return;
        }

        var autonomous = new List<AgenteAutonomo>();
        foreach (AgenteAutonomo controller in UnityEngine.Object.FindObjectsByType<AgenteAutonomo>(FindObjectsInactive.Exclude))
        {
            NavMeshAgent agent = controller.GetComponent<NavMeshAgent>();
            if (controller.GetComponent<PersonaRescatable>() == null && agent != null && controller.isActiveAndEnabled)
                autonomous.Add(controller);
        }

        int missing = Mathf.Max(0, AutonomousNpcTarget - autonomous.Count);
        for (int index = 0; index < missing; index++)
        {
            Vector3 desired = new Vector3(index % 2 == 0 ? -13f : 10f, Floors[index % 3], 6f);
            if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                continue;
            GameObject person = (GameObject)PrefabUtility.InstantiatePrefab(prefab, peopleRoot.transform);
            person.name = $"Persona_Autonoma_Aula_{index + 1:00}";
            person.transform.position = hit.position;
            autonomous.Add(GetOrAdd<AgenteAutonomo>(person));
        }

        Transform targetsRoot = GameObject.Find("DestinosEvacuacionAutonomaFICCT")?.transform;
        if (targetsRoot != null) UnityEngine.Object.DestroyImmediate(targetsRoot.gameObject);
        targetsRoot = new GameObject("DestinosEvacuacionAutonomaFICCT").transform;
        var targets = new List<Transform>();
        for (int index = 0; index < targetPositions.Count; index++)
        {
            Transform target = new GameObject($"DestinoPatio_{index:00}").transform;
            target.SetParent(targetsRoot, false);
            target.position = targetPositions[index];
            targets.Add(target);
        }

        int complete = 0;
        int offNavMesh = 0;
        for (int index = 0; index < autonomous.Count; index++)
        {
            AgenteAutonomo controller = autonomous[index];
            NavMeshAgent agent = controller.GetComponent<NavMeshAgent>();
            if (agent == null || controller.GetComponent<PersonaRescatable>() != null) continue;
            agent.enabled = true;
            if (IsAgentReady(agent)) agent.isStopped = false;
            agent.autoRepath = true;
            agent.speed = 3.4f + (index % 5) * 0.15f;
            agent.acceleration = 9f + (index % 3);
            foreach (Renderer renderer in controller.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
            ConfigureAutonomousEvacuationTargets(controller, agent.GetComponent<PersonaEvacuando>(), targets, index);
            if (!NavMesh.SamplePosition(agent.transform.position, out _, 1f, NavMesh.AllAreas)) { offNavMesh++; continue; }
            var path = new NavMeshPath();
            Transform destination = targets[index % targets.Count];
            if (NavMesh.CalculatePath(agent.transform.position, destination.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) complete++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT completar", $"Aulas delimitadas: 5. Paredes creadas: {walls}. Autonomos activos: {autonomous.Count}/{AutonomousNpcTarget}. Rutas completas: {complete}/{autonomous.Count}. Fuera de NavMesh: {offNavMesh}. Humo: niebla gris 0-90 s + superposicion visual gris. No se realizo rebake.", "Aceptar");
    }

    static int CreateClassroomSeparators(Material material)
    {
        DeleteSceneRoot("ParedesAulasFICCT");
        Transform root = new GameObject("ParedesAulasFICCT").transform;
        Vector3[] positions =
        {
            new Vector3(8f, 1.55f, 6.5f), new Vector3(8f, 5.15f, 6.5f),
            new Vector3(8f, 8.75f, 6.5f), new Vector3(8f, 15.95f, 6.5f)
        };
        for (int index = 0; index < positions.Length; index++)
            CreateOfficeCube(root, $"TabiqueAulaPiso{(index < 3 ? index : 4):00}", positions[index], new Vector3(0.28f, 3.1f, 10f), material, true);
        return positions.Length;
    }

    [MenuItem("Tools/FICCT/Configurar señalizacion y bloqueo dinamico")]
    static void ConfigureSignageAndDynamicBlock()
    {
        GameObject system = GameObject.Find("SistemaMisionesFICCT") ?? new GameObject("SistemaMisionesFICCT");
        Transform signsRoot = GameObject.Find("SenalesSalidaFICCT")?.transform;
        Material signalMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/FICCT/Mat_SenalizacionSalida.mat");
        SenalSalidaFICCT blockedSign = null;
        if (signsRoot != null)
        {
            foreach (Transform sign in signsRoot)
                EnsureSignalPlate(sign);
            foreach (Renderer renderer in signsRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is TextMesh) continue;
                if (signalMaterial != null) renderer.sharedMaterial = signalMaterial;
                SenalSalidaFICCT sign = GetOrAdd<SenalSalidaFICCT>(renderer.gameObject);
                if (renderer.gameObject.name.Contains("UmbralSalida_00")) blockedSign = sign;
            }
        }

        GameObject emergencyLights = GameObject.Find("LucesEmergenciaFICCT") ?? new GameObject("LucesEmergenciaFICCT");
        if (emergencyLights.transform.childCount == 0)
        {
            CreateEmergencyLight(emergencyLights.transform, new Vector3(0f, 3f, -8f));
            CreateEmergencyLight(emergencyLights.transform, new Vector3(-19f, 2.5f, 1.5f));
        }
        Light[] lights = emergencyLights.GetComponentsInChildren<Light>(true);
        IluminacionEmergencia lighting = GetOrAdd<IluminacionEmergencia>(system);
        SerializedObject lightingData = new SerializedObject(lighting);
        SerializedProperty emergency = lightingData.FindProperty("lucesEmergencia");
        emergency.arraySize = lights.Length;
        for (int index = 0; index < lights.Length; index++) emergency.GetArrayElementAtIndex(index).objectReferenceValue = lights[index];
        lightingData.ApplyModifiedPropertiesWithoutUndo();

        GameObject block = GameObject.Find("BloqueoRutaAlternativaFICCT");
        if (block == null)
        {
            block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "BloqueoRutaAlternativaFICCT";
            block.transform.position = new Vector3(-24f, 0.65f, 2.2f);
            block.transform.localScale = new Vector3(1.4f, 1.3f, 1.4f);
            block.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat");
            NavMeshObstacle obstacle = block.AddComponent<NavMeshObstacle>();
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
        }
        BloqueoRutaDinamico routeBlock = GetOrAdd<BloqueoRutaDinamico>(block);
        SerializedObject blockData = new SerializedObject(routeBlock);
        blockData.FindProperty("senalBloqueada").objectReferenceValue = blockedSign;
        blockData.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT señalizacion", signalMaterial == null ? "Señales configuradas. Crea y asigna manualmente Mat_SenalizacionSalida para usar Shader Graph." : "Señales, luces y bloqueo dinamico configurados.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Configurar pantalla de resultados")]
    static void ConfigureResultsScreen()
    {
        GameObject player = GameObject.Find("Jugador");
        Transform safeZone = GameObject.Find("PuntoEncuentroFicticio")?.transform.Find("ZonaEncuentroFICCT");
        if (player == null || safeZone == null)
        {
            EditorUtility.DisplayDialog("FICCT", "Faltan Jugador o ZonaEncuentroFICCT.", "Aceptar");
            return;
        }
        GameObject system = GameObject.Find("SistemaMisionesFICCT") ?? new GameObject("SistemaMisionesFICCT");
        GestorResultadosSimulacro results = GetOrAdd<GestorResultadosSimulacro>(system);
        SerializedObject data = new SerializedObject(results);
        data.FindProperty("zonaEncuentro").objectReferenceValue = safeZone.GetComponent<Collider>();
        data.FindProperty("jugador").objectReferenceValue = player.transform;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT resultados", "Pantalla de resultados configurada.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Integracion final del simulacro")]
    static void FinalSimulationIntegration()
    {
        GameObject meetingPoint = GameObject.Find("PuntoEncuentroFicticio");
        GameObject player = GameObject.Find("Jugador");
        Transform zone = meetingPoint != null ? meetingPoint.transform.Find("ZonaEncuentroFICCT") : null;
        if (meetingPoint == null || player == null || zone == null)
        {
            EditorUtility.DisplayDialog("FICCT", "Faltan PuntoEncuentroFicticio, Jugador o ZonaEncuentroFICCT.", "Aceptar");
            return;
        }

        // Patio frontal, mas alla de PlataformaEntrada y separado del edificio y de las escaleras laterales.
        meetingPoint.transform.position = new Vector3(0f, -0.25f, -20f);
        BoxCollider safeZone = GetOrAdd<BoxCollider>(zone.gameObject);
        safeZone.isTrigger = true;
        safeZone.center = new Vector3(0f, 0.35f, 0f);
        safeZone.size = new Vector3(5f, 1.5f, 5f);
        foreach (PersonaRescatable rescue in UnityEngine.Object.FindObjectsByType<PersonaRescatable>(FindObjectsInactive.Exclude))
        {
            SerializedObject rescueData = new SerializedObject(rescue);
            rescueData.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint.transform;
            rescueData.FindProperty("zonaEncuentro").objectReferenceValue = safeZone;
            rescueData.ApplyModifiedPropertiesWithoutUndo();
        }

        int routesComplete = 0;
        foreach (NavMeshAgent agent in UnityEngine.Object.FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude))
        {
            if (!agent.isActiveAndEnabled || agent.gameObject.GetComponent<PersonaRescatable>() != null)
                continue;
            AgenteAutonomo autonomous = agent.GetComponent<AgenteAutonomo>();
            PersonaEvacuando evacuation = agent.GetComponent<PersonaEvacuando>();
            if (autonomous != null)
            {
                SerializedObject data = new SerializedObject(autonomous);
                data.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint.transform;
                SerializedProperty exits = data.FindProperty("destinosEvacuacion");
                exits.arraySize = 1;
                exits.GetArrayElementAtIndex(0).objectReferenceValue = meetingPoint.transform;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            if (evacuation != null)
            {
                SerializedObject data = new SerializedObject(evacuation);
                data.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint.transform;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            if (agent.isOnNavMesh)
            {
                if (IsAgentReady(agent)) agent.isStopped = false;
                NavMeshPath path = new NavMeshPath();
                if (agent.CalculatePath(meetingPoint.transform.position, path) && path.status == NavMeshPathStatus.PathComplete)
                    routesComplete++;
            }
        }

        foreach (PuertaInteractiva door in UnityEngine.Object.FindObjectsByType<PuertaInteractiva>(FindObjectsInactive.Exclude))
        {
            SerializedObject doorData = new SerializedObject(door);
            doorData.FindProperty("abrirAlIniciar").boolValue = true;
            doorData.FindProperty("mantenerAbiertaDuranteEmergencia").boolValue = true;
            doorData.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (string thresholdName in new[] { "UmbralEntrada_00", "UmbralSalida_00" })
        {
            GameObject threshold = GameObject.Find(thresholdName);
            if (threshold != null)
                foreach (Collider collider in threshold.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        GameObject system = GameObject.Find("SistemaMisionesFICCT") ?? new GameObject("SistemaMisionesFICCT");
        GestorResultadosSimulacro results = GetOrAdd<GestorResultadosSimulacro>(system);
        SerializedObject resultsData = new SerializedObject(results);
        resultsData.FindProperty("zonaEncuentro").objectReferenceValue = safeZone;
        resultsData.FindProperty("jugador").objectReferenceValue = player.transform;
        resultsData.ApplyModifiedPropertiesWithoutUndo();

        HumoAmbiente smoke = UnityEngine.Object.FindAnyObjectByType<HumoAmbiente>();
        if (smoke != null)
        {
            SerializedObject smokeData = new SerializedObject(smoke);
            smokeData.FindProperty("zonaExteriorSegura").objectReferenceValue = safeZone;
            smokeData.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("FICCT integracion final", $"Zona segura trasladada al patio exterior. Rutas autonomas PathComplete: {routesComplete}. Guarda la escena y valida el resultado en Play Mode.", "Aceptar");
    }

    [MenuItem("Tools/FICCT/Reparar escaleras y salidas abiertas")]
    static void RepairStairsAndOpenExits()
    {
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Reparar escaleras y salidas abiertas FICCT");

        RemoveObsoleteExitMarkers();
        int ramps = RestoreStairRamps();
        int frontExit = RemoveFrontGlassDoor();
        int emergencyExit = CreateOpenEmergencyExit();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog(
            "Reparar escaleras y salidas abiertas",
            $"Rampas restauradas: {ramps}/8. Abertura frontal: {(frontExit == 1 ? "creada" : "no localizada")}. " +
            $"Abertura de emergencia lateral: {(emergencyExit == 1 ? "creada" : "no localizada")}. " +
            "No se modificaron losas, descansos, NavMesh, iluminacion ni bloqueo dinamico. Verifica el recorrido del jugador en Play Mode antes de confirmar la reparacion.",
            "Aceptar");
    }

    [MenuItem("Tools/FICCT/Actualizar y diagnosticar navegacion")]
    static void UpdateAndDiagnoseNavigation()
    {
        GameObject entranceRamp = GameObject.Find("RampaEntrada");
        Collider rampCollider = entranceRamp != null ? entranceRamp.GetComponent<Collider>() : null;
        if (entranceRamp == null || rampCollider == null || !entranceRamp.activeInHierarchy || !rampCollider.enabled)
        {
            EditorUtility.DisplayDialog("FICCT navegacion", "No se encontro RampaEntrada activa con collider. No se modifico el NavMesh.", "Aceptar");
            return;
        }

        int rebuilt = 0;
        int failed = 0;
        foreach (NavMeshSurface surface in UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude))
        {
            try
            {
                surface.BuildNavMesh();
                if (surface.navMeshData != null)
                    rebuilt++;
                else
                    failed++;
            }
            catch (Exception exception)
            {
                failed++;
                Debug.LogWarning($"FICCT: no se pudo actualizar {surface.gameObject.name}: {exception.Message}", surface);
            }
        }

        bool entranceLink = RefreshEntranceRampLink(rampCollider);
        Transform meetingPoint = GameObject.Find("PuntoEncuentroFicticio")?.transform;
        CountAutonomousRoutes(meetingPoint, out int autonomous, out int complete, out int offMesh);
        List<string> headObstacles = FindStairHeadObstacles();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string headReport = headObstacles.Count == 0
            ? "Sin collider superior detectado sobre las rampas."
            : $"Posibles obstaculos superiores: {string.Join(", ", headObstacles)}.";
        string report = $"Superficies actualizadas: {rebuilt}; fallidas: {failed}. Enlace RampaEntrada: {(entranceLink ? "actualizado" : "no creado")}. " +
            $"NPCs autonomos activos: {autonomous}/{AutonomousNpcTarget}; rutas PathComplete al punto de encuentro: {complete}; fuera de NavMesh: {offMesh}. {headReport}";
        Debug.Log($"FICCT navegacion: {report}");
        EditorUtility.DisplayDialog("FICCT navegacion", report + " Revisa la consola para el detalle y valida en Play Mode.", "Aceptar");
    }

    static bool RefreshEntranceRampLink(Collider rampCollider)
    {
        if (!TryGetRampLinkEndpoints(rampCollider, out Vector3 first, out Vector3 second))
            return false;

        GameObject existing = GameObject.Find("EnlaceRampaEntradaFICCT");
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing);

        GameObject linkObject = new GameObject("EnlaceRampaEntradaFICCT");
        NavMeshLink link = linkObject.AddComponent<NavMeshLink>();
        link.startPoint = first;
        link.endPoint = second;
        link.width = Mathf.Max(1.2f, rampCollider.bounds.size.x - 0.2f);
        link.bidirectional = true;
        link.area = 0;
        link.activated = true;
        return true;
    }

    static bool TryGetRampLinkEndpoints(Collider rampCollider, out Vector3 first, out Vector3 second)
    {
        first = default;
        second = default;
        Transform ramp = rampCollider.transform;
        Bounds bounds = rampCollider.bounds;
        Vector3 axis = Vector3.ProjectOnPlane(ramp.forward, Vector3.up).normalized;
        if (axis.sqrMagnitude < 0.01f)
            axis = Vector3.forward;

        float halfLength = Mathf.Max(bounds.extents.x, bounds.extents.z);
        if (rampCollider is BoxCollider box)
            halfLength = Vector3.Scale(box.size, ramp.lossyScale).z * 0.5f;
        halfLength += 0.8f;
        Vector3 firstDesired = bounds.center - axis * halfLength;
        Vector3 secondDesired = bounds.center + axis * halfLength;
        firstDesired.y = bounds.center.y;
        secondDesired.y = bounds.center.y;
        if (!TryGetNavMeshPoint(firstDesired, 2f, out first) || !TryGetNavMeshPoint(secondDesired, 2f, out second))
            return false;
        return Vector3.Distance(first, second) > 1f;
    }

    static void CountAutonomousRoutes(Transform meetingPoint, out int autonomous, out int complete, out int offMesh)
    {
        autonomous = 0;
        complete = 0;
        offMesh = 0;
        foreach (AgenteAutonomo controller in UnityEngine.Object.FindObjectsByType<AgenteAutonomo>(FindObjectsInactive.Exclude))
        {
            NavMeshAgent agent = controller.GetComponent<NavMeshAgent>();
            if (!controller.isActiveAndEnabled || agent == null || !agent.isActiveAndEnabled || controller.GetComponent<PersonaRescatable>() != null)
                continue;

            autonomous++;
            if (!agent.isOnNavMesh)
            {
                offMesh++;
                continue;
            }
            if (meetingPoint != null && HasCompletePath(agent.transform.position, meetingPoint.position))
                complete++;
        }
    }

    static List<string> FindStairHeadObstacles()
    {
        var obstacles = new HashSet<string>();
        foreach (Collider ramp in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (!ramp.gameObject.name.StartsWith("RampaEscalera", StringComparison.Ordinal))
                continue;

            Bounds bounds = ramp.bounds;
            Vector3 bottom = bounds.center + Vector3.up * (bounds.extents.y + 0.1f);
            Vector3 top = bottom + Vector3.up * 1.65f;
            foreach (Collider candidate in Physics.OverlapCapsule(bottom, top, 0.28f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (candidate == ramp || candidate.gameObject.name.StartsWith("RampaEscalera", StringComparison.Ordinal))
                    continue;
                obstacles.Add(candidate.gameObject.name);
            }
        }
        return new List<string>(obstacles);
    }

    [MenuItem("Tools/FICCT/Mejorar apariencia NPCs")]
    static void ImproveNpcAppearance()
    {
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        if (peopleRoot == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro PersonajesFICCT.", "Aceptar");
            return;
        }

        Material skin = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Blanco.mat");
        Material hair = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Madera.mat");
        Material shoes = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat");
        Material[] clothes =
        {
            LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Azul.mat"),
            LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_AzulMarino.mat"),
            LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Rojo.mat"),
            LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Aluminio.mat")
        };

        NavMeshAgent[] agents = peopleRoot.GetComponentsInChildren<NavMeshAgent>(true);
        try
        {
            for (int index = 0; index < agents.Length; index++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("FICCT apariencia", $"Mejorando NPC {index + 1} de {agents.Length}", index / (float)agents.Length))
                    break;
                BuildHuman(agents[index].gameObject, skin, hair, shoes, clothes[index % clothes.Length]);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"FICCT: apariencia low-poly aplicada a {agents.Length} NPCs existentes.");
    }

    [MenuItem("Tools/FICCT/Validar y corregir evacuacion")]
    static void ValidateAndRepairEvacuation()
    {
        GameObject peopleRoot = GameObject.Find(PeopleRootName);
        if (peopleRoot == null)
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro PersonajesFICCT.", "Aceptar");
            return;
        }

        if (!TryGetActiveExteriorMeetingPoint(out Transform meetingPoint))
        {
            EditorUtility.DisplayDialog("FICCT", "No se encontro un NavMeshExteriorFICCT activo con NavMeshData registrado y PuntoEncuentroFicticio sobre su superficie.", "Aceptar");
            return;
        }

        int validAgents = 0;
        int invalidAgents = 0;
        foreach (NavMeshAgent agent in peopleRoot.GetComponentsInChildren<NavMeshAgent>(true))
        {
            List<Transform> reachable = ReachableExits(agent, new List<Transform> { meetingPoint });
            if (reachable.Count == 0)
            {
                invalidAgents++;
                continue;
            }

            AgenteAutonomo autonomous = agent.GetComponent<AgenteAutonomo>();
            PersonaEvacuando evacuation = agent.GetComponent<PersonaEvacuando>();
            if (autonomous == null || evacuation == null)
            {
                invalidAgents++;
                continue;
            }
            ConfigureEvacuationTargets(autonomous, evacuation, reachable);
            validAgents++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("FICCT evacuacion", $"NPCs con ruta completa a PuntoEncuentroFicticio: {validAgents}. NPCs sin ruta completa: {invalidAgents}.", "Aceptar");
    }

    static void BuildSector(Transform root, int level, float floor)
    {
        string assetPath = $"{NavigationFolder}/NavMesh_Piso{level:00}.asset";
        AssetDatabase.DeleteAsset(assetPath);

        GameObject sector = new GameObject($"NavMesh_Piso{level:00}");
        sector.transform.SetParent(root, false);
        NavMeshSurface surface = sector.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        bool groundFloor = level == 0;
        surface.center = new Vector3(0f, floor + 1.5f, groundFloor ? -4f : 0f);
        surface.size = new Vector3(46f, 3.4f, groundFloor ? 36f : 26f);
        surface.layerMask = ~0;
        surface.overrideVoxelSize = true;
        surface.voxelSize = 0.12f;
        surface.overrideTileSize = true;
        surface.tileSize = 64;
        surface.minRegionArea = 0.5f;
        surface.buildHeightMesh = false;
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
            throw new InvalidOperationException($"No se pudo hornear NavMesh_Piso{level:00}.");
        if (!AssetDatabase.Contains(surface.navMeshData))
            AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        EditorUtility.SetDirty(surface);
    }

    static void CreateVerticalLinks(Transform root)
    {
        for (int level = 0; level < Floors.Length - 1; level++)
        {
            GameObject linkObject = new GameObject($"EnlaceEscalera_{level:00}_{level + 1:00}");
            linkObject.transform.SetParent(root, false);
            NavMeshLink link = linkObject.AddComponent<NavMeshLink>();
            link.startPoint = new Vector3(-19f, Floors[level] + 0.05f, -2.2f);
            link.endPoint = new Vector3(-19f, Floors[level + 1] + 0.05f, 2.2f);
            link.width = 2.4f;
            link.bidirectional = true;
            link.area = 0;
        }
    }

    static List<string> FindLinksCrossingSolidGeometry()
    {
        var defectiveLinks = new List<string>();
        foreach (NavMeshLink link in UnityEngine.Object.FindObjectsByType<NavMeshLink>(FindObjectsInactive.Exclude))
        {
            Vector3 start = link.transform.TransformPoint(link.startPoint);
            Vector3 end = link.transform.TransformPoint(link.endPoint);
            if (LinkCrossesWallOrWindow(start, end))
                defectiveLinks.Add(link.gameObject.name);
        }
        return defectiveLinks;
    }

    static bool LinkCrossesWallOrWindow(Vector3 start, Vector3 end)
    {
        Vector3 direction = end - start;
        float distance = direction.magnitude;
        if (distance <= 0.01f)
            return true;

        Vector3 origin = start + Vector3.up * 0.9f;
        foreach (RaycastHit hit in Physics.SphereCastAll(origin, 0.28f, direction / distance, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            Collider collider = hit.collider;
            if (collider.GetComponentInParent<PuertaInteractiva>() != null)
                continue;
            string name = collider.gameObject.name;
            if (name.StartsWith("Muro") || name.StartsWith("Pared") || name.StartsWith("Tabique") ||
                name.StartsWith("PanelVidrio") || name.StartsWith("Ventana"))
                return true;
        }
        return false;
    }

    static int CreateExteriorLinks(Transform root)
    {
        Transform linksRoot = new GameObject("EnlacesSalidaExterior").transform;
        linksRoot.SetParent(root, false);
        int validLinks = 0;
        foreach (string name in new[] { "UmbralEntrada_00", "UmbralSalida_00" })
        {
            GameObject thresholdObject = GameObject.Find(name);
            if (thresholdObject == null)
                continue;

            Transform threshold = thresholdObject.transform;
            Vector3 forward = threshold.forward;
            Vector3 first = threshold.position - forward * 1.25f;
            Vector3 second = threshold.position + forward * 1.25f;
            if (TryCreateExteriorLink(linksRoot, name, threshold, first, second))
                validLinks++;
            if (TryCreateExteriorLink(linksRoot, name, threshold, second, first))
                validLinks++;
        }
        return validLinks;
    }

    static bool TryCreateExteriorLink(Transform parent, string name, Transform threshold, Vector3 interiorCandidate, Vector3 exteriorCandidate)
    {
        interiorCandidate.y = Floors[0];
        exteriorCandidate.y = -0.4f;
        if (!TryGetNavMeshPoint(interiorCandidate, 0.35f, out Vector3 start) ||
            !TryGetNavMeshPoint(exteriorCandidate, 0.35f, out Vector3 end) ||
            !ClearOfWallsAndWindows(threshold, start, end))
            return false;

        GameObject linkObject = new GameObject($"EnlaceExterior_{name}");
        linkObject.transform.SetParent(parent, false);
        NavMeshLink link = linkObject.AddComponent<NavMeshLink>();
        link.startPoint = start;
        link.endPoint = end;
        link.width = Mathf.Max(1f, threshold.lossyScale.x - 0.4f);
        link.bidirectional = true;
        link.area = 0;
        if (HasCompletePath(start, end) && HasCompletePath(end, start))
            return true;

        UnityEngine.Object.DestroyImmediate(linkObject);
        return false;
    }

    static bool TryGetNavMeshPoint(Vector3 desired, out Vector3 point)
    {
        return TryGetNavMeshPoint(desired, 2f, out point);
    }

    static bool TryGetNavMeshPoint(Vector3 desired, float maxDistance, out Vector3 point)
    {
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, maxDistance, NavMesh.AllAreas))
        {
            point = hit.position;
            return true;
        }

        point = default;
        return false;
    }

    static bool ClearOfWallsAndWindows(Transform threshold, Vector3 start, Vector3 end)
    {
        Vector3 origin = start + Vector3.up * 0.9f;
        Vector3 direction = end - start;
        float distance = direction.magnitude;
        if (distance <= 0.01f)
            return false;

        foreach (RaycastHit hit in Physics.SphereCastAll(origin, 0.18f, direction / distance, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            Collider collider = hit.collider;
            if (collider.transform.IsChildOf(threshold) || collider.GetComponentInParent<PuertaInteractiva>() != null)
                continue;
            return false;
        }
        return true;
    }

    static Transform EnsureExteriorMeetingPoint()
    {
        GameObject point = GameObject.Find("PuntoEncuentroFicticio");
        if (point == null)
        {
            GameObject pointsRoot = GameObject.Find(PointsRootName) ?? new GameObject(PointsRootName);
            point = new GameObject("PuntoEncuentroFicticio");
            point.transform.SetParent(pointsRoot.transform, false);
        }

        Vector3 desired = new Vector3(0f, -0.2f, -18f);
        if (!TryGetNavMeshPoint(desired, out Vector3 exteriorPoint))
            return null;
        point.transform.position = exteriorPoint;
        return point.transform;
    }

    static bool TryGetActiveExteriorMeetingPoint(out Transform meetingPoint)
    {
        meetingPoint = null;
        GameObject exteriorRoot = GameObject.Find(ExteriorNavigationRootName);
        NavMeshSurface exteriorSurface = exteriorRoot != null ? exteriorRoot.GetComponent<NavMeshSurface>() : null;
        if (exteriorSurface == null || !exteriorSurface.isActiveAndEnabled || exteriorSurface.navMeshData == null)
            return false;

        GameObject point = GameObject.Find("PuntoEncuentroFicticio");
        if (point == null || !point.activeInHierarchy)
            return false;

        // El punto fue creado por Generar NavMesh exterior sobre esta malla a baja altura.
        if (!TryGetNavMeshPoint(point.transform.position, 0.35f, out Vector3 sampledPoint))
            return false;
        if (Vector3.Distance(sampledPoint, point.transform.position) > 0.35f)
            return false;

        meetingPoint = point.transform;
        return true;
    }

    static bool HasCompleteRouteFromGroundFloor(Vector3 destination)
    {
        foreach (Vector3 origin in new[] { new Vector3(-18f, Floors[0], -2.5f), new Vector3(-18f, Floors[0], 2.5f) })
        {
            if (TryGetNavMeshPoint(origin, out Vector3 start) && HasCompletePath(start, destination))
                return true;
        }
        return false;
    }

    static bool HasCompletePath(Vector3 start, Vector3 end)
    {
        var path = new NavMeshPath();
        return NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    static List<Transform> CreateDestinations(Transform parent)
    {
        var destinations = new List<Transform>();
        Vector2[] layout =
        {
            new Vector2(-13f, 4f), new Vector2(-9f, 9f),
            new Vector2(9f, 4f), new Vector2(13f, 9f)
        };

        for (int level = 0; level < Floors.Length; level++)
        foreach (Vector2 point in layout)
        {
            if (!NavMesh.SamplePosition(new Vector3(point.x, Floors[level], point.y), out NavMeshHit hit, 4f, NavMesh.AllAreas))
                continue;
            Transform target = new GameObject($"Destino_Piso{level:00}").transform;
            target.SetParent(parent, false);
            target.position = hit.position;
            destinations.Add(target);
        }

        if (destinations.Count < 5)
            throw new InvalidOperationException("El NavMesh no cubre suficientes ambientes para los personajes.");
        return destinations;
    }

    static Transform CreateMeetingPoint(Transform parent)
    {
        Vector3 desired = new Vector3(0f, Floors[0], -18f);
        if (!NavMesh.SamplePosition(desired, out NavMeshHit hit, 18f, NavMesh.AllAreas))
            throw new InvalidOperationException("No se encontro NavMesh para el punto de encuentro exterior.");

        Transform point = new GameObject("PuntoEncuentroFicticio").transform;
        point.SetParent(parent, false);
        point.position = hit.position;
        return point;
    }

    static void ConfigureAutonomousAgent(AgenteAutonomo agent, List<Transform> destinations, Transform meeting, PersonaEvacuando evacuation, int index)
    {
        SerializedObject data = new SerializedObject(agent);
        SerializedProperty targets = data.FindProperty("destinos");
        targets.arraySize = 3;
        for (int target = 0; target < 3; target++)
            targets.GetArrayElementAtIndex(target).objectReferenceValue = destinations[(index + target * 5) % destinations.Count];
        data.FindProperty("puntoEncuentro").objectReferenceValue = meeting;
        data.FindProperty("evacuacion").objectReferenceValue = evacuation;
        data.FindProperty("esperaOrientacion").boolValue = index == 0;
        data.FindProperty("rolRescate").stringValue = index == 0 ? "EsperaOrientacion" : "Evacuado";
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildHuman(GameObject person, Material skin, Material hair, Material shoes, Material clothes)
    {
        Transform oldVisual = person.transform.Find("AparienciaHumana");
        if (oldVisual != null)
            UnityEngine.Object.DestroyImmediate(oldVisual.gameObject);
        foreach (MeshRenderer renderer in person.GetComponentsInChildren<MeshRenderer>(true))
            renderer.enabled = false;

        Transform root = new GameObject("AparienciaHumana").transform;
        root.SetParent(person.transform, false);
        Transform torso = Part("Torso", PrimitiveType.Cube, root, new Vector3(0f, 1.05f, 0f), new Vector3(0.55f, 0.8f, 0.3f), clothes);
        Part("Cabeza", PrimitiveType.Sphere, root, new Vector3(0f, 1.75f, 0f), new Vector3(0.42f, 0.42f, 0.42f), skin);
        Part("Cabello", PrimitiveType.Sphere, root, new Vector3(0f, 1.93f, 0f), new Vector3(0.44f, 0.2f, 0.44f), hair);
        Transform leftArm = Limb("BrazoIzquierdo", torso, new Vector3(-0.4f, 0.35f, 0f), new Vector3(0.16f, 0.7f, 0.16f), skin);
        Transform rightArm = Limb("BrazoDerecho", torso, new Vector3(0.4f, 0.35f, 0f), new Vector3(0.16f, 0.7f, 0.16f), skin);
        Transform leftLeg = Limb("PiernaIzquierda", root, new Vector3(-0.18f, 0.7f, 0f), new Vector3(0.18f, 0.7f, 0.18f), clothes);
        Transform rightLeg = Limb("PiernaDerecha", root, new Vector3(0.18f, 0.7f, 0f), new Vector3(0.18f, 0.7f, 0.18f), clothes);
        Part("CalzadoIzquierdo", PrimitiveType.Cube, root, new Vector3(-0.18f, 0.04f, 0.08f), new Vector3(0.22f, 0.12f, 0.35f), shoes);
        Part("CalzadoDerecho", PrimitiveType.Cube, root, new Vector3(0.18f, 0.04f, 0.08f), new Vector3(0.22f, 0.12f, 0.35f), shoes);

        AparienciaHumanaNpc appearance = person.GetComponent<AparienciaHumanaNpc>();
        if (appearance == null)
            appearance = person.AddComponent<AparienciaHumanaNpc>();
        SerializedObject data = new SerializedObject(appearance);
        data.FindProperty("brazoIzquierdo").objectReferenceValue = leftArm;
        data.FindProperty("brazoDerecho").objectReferenceValue = rightArm;
        data.FindProperty("piernaIzquierda").objectReferenceValue = leftLeg;
        data.FindProperty("piernaDerecha").objectReferenceValue = rightLeg;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static Transform Part(string name, PrimitiveType primitive, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(primitive);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        return part.transform;
    }

    static Transform Limb(string name, Transform parent, Vector3 pivotPosition, Vector3 scale, Material material)
    {
        Transform pivot = new GameObject($"Pivote{name}").transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = pivotPosition;
        Part(name, PrimitiveType.Cube, pivot, new Vector3(0f, -scale.y * 0.5f, 0f), scale, material);
        return pivot;
    }

    static List<Transform> CreateExteriorExitTargets()
    {
        DeleteSceneRoot("DestinosEvacuacionFICCT");
        Transform root = new GameObject("DestinosEvacuacionFICCT").transform;
        Vector3[] desired =
        {
            new Vector3(-4f, Floors[0], -18f), new Vector3(0f, Floors[0], -19f), new Vector3(4f, Floors[0], -18f)
        };
        var exits = new List<Transform>();
        foreach (Vector3 position in desired)
        {
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas) || Vector3.Distance(hit.position, position) > 3f)
                continue;
            Transform exit = new GameObject($"SalidaExterior_{exits.Count:00}").transform;
            exit.SetParent(root, false);
            exit.position = hit.position;
            exits.Add(exit);
        }
        return exits;
    }

    static List<Transform> ReachableExits(NavMeshAgent agent, List<Transform> exits)
    {
        var reachable = new List<Transform>();
        if (!NavMesh.SamplePosition(agent.transform.position, out _, 1f, NavMesh.AllAreas))
            return reachable;
        foreach (Transform exit in exits)
        {
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(agent.transform.position, exit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                reachable.Add(exit);
        }
        return reachable;
    }

    static void ConfigureEvacuationTargets(AgenteAutonomo agent, PersonaEvacuando evacuation, List<Transform> exits)
    {
        SerializedObject autonomousData = new SerializedObject(agent);
        SerializedProperty targets = autonomousData.FindProperty("destinosEvacuacion");
        targets.arraySize = exits.Count;
        for (int index = 0; index < exits.Count; index++)
            targets.GetArrayElementAtIndex(index).objectReferenceValue = exits[index];
        autonomousData.FindProperty("puntoEncuentro").objectReferenceValue = exits[0];
        autonomousData.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject evacuationData = new SerializedObject(evacuation);
        evacuationData.FindProperty("puntoEncuentro").objectReferenceValue = exits[0];
        evacuationData.ApplyModifiedPropertiesWithoutUndo();
    }

    static void CreateDoorLinks()
    {
        DeleteSceneRoot("EnlacesPuertasFICCT");
        Transform root = new GameObject("EnlacesPuertasFICCT").transform;
        foreach (PuertaInteractiva door in UnityEngine.Object.FindObjectsByType<PuertaInteractiva>(FindObjectsInactive.Exclude))
        {
            GameObject linkObject = new GameObject("EnlacePuerta");
            linkObject.transform.SetParent(root, false);
            NavMeshLink link = linkObject.AddComponent<NavMeshLink>();
            Vector3 forward = door.transform.forward;
            link.startPoint = door.transform.position - forward * 0.9f;
            link.endPoint = door.transform.position + forward * 0.9f;
            link.width = 1f;
            link.bidirectional = true;
            link.area = 0;
        }
    }

    static Material LoadMaterial(string path)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
            throw new InvalidOperationException($"No se encontro el material: {path}");
        return material;
    }

    static int ConfigureRescuablePeople(GameObject peopleRoot, Transform player, Transform meetingPoint)
    {
        NavMeshAgent[] agents = peopleRoot.GetComponentsInChildren<NavMeshAgent>(true);
        Array.Sort(agents, (first, second) => string.CompareOrdinal(first.gameObject.name, second.gameObject.name));
        int configured = 0;
        for (int index = 0; index < agents.Length && configured < 3; index++)
        {
            GameObject person = agents[index].gameObject;
            CharacterController controller = GetOrAdd<CharacterController>(person);
            controller.radius = 0.32f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.25f;

            NavMeshAgent agent = person.GetComponent<NavMeshAgent>();
            if (agent != null)
                agent.enabled = false;
            AgenteAutonomo autonomous = person.GetComponent<AgenteAutonomo>();
            if (autonomous != null)
                autonomous.enabled = false;
            PersonaEvacuando evacuation = person.GetComponent<PersonaEvacuando>();
            if (evacuation != null)
                evacuation.enabled = false;

            PersonaRescatable rescue = GetOrAdd<PersonaRescatable>(person);
            GameObject marker = FindOrCreateRescueMarker(person.transform);
            SerializedObject rescueData = new SerializedObject(rescue);
            rescueData.FindProperty("jugador").objectReferenceValue = player;
            rescueData.FindProperty("puntoEncuentro").objectReferenceValue = meetingPoint;
            rescueData.FindProperty("indicadorRescate").objectReferenceValue = marker;
            rescueData.ApplyModifiedPropertiesWithoutUndo();
            configured++;
        }
        return configured;
    }

    static void ConfigureAlarmButton(Transform player)
    {
        GameObject button = GameObject.Find("BotonAlarmaFICCT");
        if (button == null)
        {
            button = GameObject.CreatePrimitive(PrimitiveType.Cube);
            button.name = "BotonAlarmaFICCT";
            button.transform.position = player.position + player.right * 1.5f;
            button.transform.localScale = new Vector3(0.45f, 1.1f, 0.3f);
            button.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Rojo.mat");
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "PulsadorAlarma";
            cap.transform.SetParent(button.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.45f, -0.18f);
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cap.transform.localScale = new Vector3(0.32f, 0.12f, 0.32f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Emisivo.mat");
            UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
        }
        GetOrAdd<BotonAlarmaInteractivo>(button);
    }

    static void ConfigureWorldExtinguisher(Transform player)
    {
        GameObject extinguisher = GameObject.Find("ExtintorFICCT");
        if (extinguisher == null)
        {
            extinguisher = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            extinguisher.name = "ExtintorFICCT";
            extinguisher.transform.position = player.position - player.right * 1.5f + Vector3.up * 0.5f;
            extinguisher.transform.localScale = new Vector3(0.28f, 0.6f, 0.28f);
            extinguisher.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Rojo.mat");
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "AsaExtintor";
            handle.transform.SetParent(extinguisher.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            handle.transform.localScale = new Vector3(0.45f, 0.08f, 0.12f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_GrisOscuro.mat");
            UnityEngine.Object.DestroyImmediate(handle.GetComponent<Collider>());
        }
        ExtintorInteractuable pickup = GetOrAdd<ExtintorInteractuable>(extinguisher);
        SerializedObject pickupData = new SerializedObject(pickup);
        pickupData.FindProperty("jugador").objectReferenceValue = player;
        pickupData.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject FindOrCreateExtinguisherView(Transform camera)
    {
        Transform current = camera.Find("ExtintorVista");
        if (current != null)
            return current.gameObject;

        GameObject view = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        view.name = "ExtintorVista";
        view.transform.SetParent(camera, false);
        view.transform.localPosition = new Vector3(0.34f, -0.32f, 0.7f);
        view.transform.localRotation = Quaternion.Euler(72f, 0f, -12f);
        view.transform.localScale = new Vector3(0.12f, 0.35f, 0.12f);
        view.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Rojo.mat");
        UnityEngine.Object.DestroyImmediate(view.GetComponent<Collider>());
        view.SetActive(false);
        return view;
    }

    static GameObject FindOrCreateRescueMarker(Transform person)
    {
        Transform current = person.Find("IndicadorRescate");
        if (current != null)
            return current.gameObject;

        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "IndicadorRescate";
        marker.transform.SetParent(person, false);
        marker.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        marker.transform.localScale = Vector3.one * 0.22f;
        marker.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Emisivo.mat");
        UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
        return marker;
    }

    static void ConfigureSmallFire()
    {
        Fuego[] fires = UnityEngine.Object.FindObjectsByType<Fuego>(FindObjectsInactive.Exclude);
        Array.Sort(fires, (first, second) => string.CompareOrdinal(first.gameObject.name, second.gameObject.name));
        for (int index = 0; index < fires.Length; index++)
        {
            SerializedObject fireData = new SerializedObject(fires[index]);
            fireData.FindProperty("esPequeno").boolValue = index == 0;
            fireData.FindProperty("obstaculoAsociado").objectReferenceValue = fires[index].GetComponent<Collider>();
            fireData.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void ConfigureObjectiveMarker(GameObject target, string label, float height, bool hideWhenComplete,
        PersonaRescatable rescue, BotonAlarmaInteractivo alarm, ExtintorInteractuable extinguisher, Color color)
    {
        Transform markerTransform = target.transform.Find("IndicadorObjetivo");
        GameObject marker;
        if (markerTransform == null)
        {
            marker = new GameObject("IndicadorObjetivo");
            marker.transform.SetParent(target.transform, false);
            TextMesh text = marker.AddComponent<TextMesh>();
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.055f;
            text.fontSize = 54;
            text.color = color;
        }
        else
        {
            marker = markerTransform.gameObject;
            marker.SetActive(true);
            marker.GetComponent<TextMesh>().color = color;
        }

        IndicadorObjetivo indicator = GetOrAdd<IndicadorObjetivo>(marker);
        SerializedObject data = new SerializedObject(indicator);
        data.FindProperty("etiqueta").stringValue = label;
        data.FindProperty("objetivo").objectReferenceValue = target.transform;
        data.FindProperty("altura").floatValue = height;
        data.FindProperty("ocultarAlCompletar").boolValue = hideWhenComplete;
        data.FindProperty("rescate").objectReferenceValue = rescue;
        data.FindProperty("alarma").objectReferenceValue = alarm;
        data.FindProperty("extintor").objectReferenceValue = extinguisher;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    static void CreateEmergencyLight(Transform parent, Vector3 position)
    {
        GameObject lightObject = new GameObject("LuzEmergencia");
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.position = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Color.white;
        light.intensity = 0.35f;
        light.range = 6f;
        light.shadows = LightShadows.None;
    }

    static int RestoreStairRamps()
    {
        int restored = 0;
        foreach (Collider collider in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include))
        {
            if (!collider.gameObject.name.StartsWith("RampaEscaleraA_", StringComparison.Ordinal) &&
                !collider.gameObject.name.StartsWith("RampaEscaleraB_", StringComparison.Ordinal))
                continue;

            Undo.RecordObject(collider, "Reactivar rampa de escalera");
            collider.enabled = true;
            EditorUtility.SetDirty(collider);
            restored++;
        }
        return restored;
    }

    static int RemoveFrontGlassDoor()
    {
        GameObject glass = GameObject.Find("EntradaVidrio");
        PuertaInteractiva door = glass != null ? glass.GetComponentInParent<PuertaInteractiva>() : null;
        if (door == null)
            return 0;

        Undo.DestroyObjectImmediate(door.gameObject);
        CreateExitSign("SalidaFrontal", new Vector3(-2.75f, 3.4f, -14.18f), Vector3.back);
        return 1;
    }

    static int CreateOpenEmergencyExit()
    {
        Transform wall = FindGroundFloorLeftWall();
        if (wall == null)
            return 0;

        const float openingCenterZ = 8f;
        const float openingWidth = 3.4f;
        float wallLength = wall.localScale.z;
        float localOpeningCenter = openingCenterZ - wall.position.z;
        float openingStart = localOpeningCenter - openingWidth * 0.5f;
        float openingEnd = localOpeningCenter + openingWidth * 0.5f;
        if (wallLength <= 0f || openingStart <= -wallLength * 0.5f || openingEnd >= wallLength * 0.5f)
            return 0;

        Material material = wall.GetComponent<Renderer>()?.sharedMaterial;
        Transform parent = wall.parent;
        Vector3 position = wall.position;
        Quaternion rotation = wall.rotation;
        Vector3 scale = wall.localScale;

        Undo.DestroyObjectImmediate(wall.gameObject);
        CreateWallSegment(parent, "MuroLateralIzq_TramoSur", position, rotation, scale, -wallLength * 0.5f, openingStart, material);
        CreateWallSegment(parent, "MuroLateralIzq_TramoNorte", position, rotation, scale, openingEnd, wallLength * 0.5f, material);
        CreateExitSign("SalidaEmergenciaLateral", new Vector3(-24.05f, 3.35f, openingCenterZ), Vector3.left);
        return 1;
    }

    static Transform FindGroundFloorLeftWall()
    {
        foreach (Transform candidate in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (candidate.name == "MuroLateralIzq" && candidate.position.x < -22f && candidate.position.y > 0f && candidate.position.y < 3f)
                return candidate;
        }
        return null;
    }

    static void CreateWallSegment(Transform parent, string name, Vector3 wallPosition, Quaternion wallRotation, Vector3 wallScale, float startZ, float endZ, Material material)
    {
        float length = endZ - startZ;
        GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(segment, "Abrir salida de emergencia lateral");
        segment.name = name;
        segment.transform.SetParent(parent, false);
        segment.transform.position = wallPosition + wallRotation * new Vector3(0f, 0f, (startZ + endZ) * 0.5f);
        segment.transform.rotation = wallRotation;
        segment.transform.localScale = new Vector3(wallScale.x, wallScale.y, length);
        if (material != null)
            segment.GetComponent<Renderer>().sharedMaterial = material;
    }

    static void CreateExitSign(string name, Vector3 position, Vector3 facing)
    {
        Transform root = GameObject.Find("SenalesSalidaAbiertaFICCT")?.transform;
        if (root == null)
        {
            root = new GameObject("SenalesSalidaAbiertaFICCT").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Crear senales de salida");
        }

        GameObject sign = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(sign, "Crear senal de salida");
        sign.transform.SetParent(root, false);
        sign.transform.position = position;
        sign.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
        TextMesh text = sign.AddComponent<TextMesh>();
        text.text = "SALIDA";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.06f;
        text.fontSize = 60;
        text.color = Color.green;
    }

    static void RemoveObsoleteExitMarkers()
    {
        foreach (string name in new[] { "AccesosExterioresFICCT", "CarrilesSalidaExteriorFICCT", "SenalesSalidaAbiertaFICCT", "SalidaAlternativaFicticia" })
        {
            GameObject marker = GameObject.Find(name);
            if (marker != null)
                Undo.DestroyObjectImmediate(marker);
        }
    }

    static void EnsureSignalPlate(Transform sign)
    {
        if (sign.Find("PlacaSenal") != null)
            return;
        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "PlacaSenal";
        plate.transform.SetParent(sign, false);
        plate.transform.localPosition = new Vector3(0f, 0f, 0.05f);
        plate.transform.localScale = new Vector3(1.15f, 0.36f, 0.04f);
        plate.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Emisivo.mat");
        UnityEngine.Object.DestroyImmediate(plate.GetComponent<Collider>());
    }

    static void CreateMeetingZone(Transform meetingPoint)
    {
        Transform zone = meetingPoint.Find("ZonaEncuentroFICCT");
        if (zone == null)
        {
            zone = new GameObject("ZonaEncuentroFICCT").transform;
            zone.SetParent(meetingPoint, false);
            Material green = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Vegetacion.mat");
            Vector3[] positions = { new Vector3(0f, 0.05f, 2.1f), new Vector3(0f, 0.05f, -2.1f), new Vector3(2.1f, 0.05f, 0f), new Vector3(-2.1f, 0.05f, 0f) };
            Vector3[] scales = { new Vector3(4.4f, 0.08f, 0.12f), new Vector3(4.4f, 0.08f, 0.12f), new Vector3(0.12f, 0.08f, 4.4f), new Vector3(0.12f, 0.08f, 4.4f) };
            for (int index = 0; index < positions.Length; index++)
            {
                GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = $"LimiteEncuentro_{index}";
                line.transform.SetParent(zone, false);
                line.transform.localPosition = positions[index];
                line.transform.localScale = scales[index];
                line.GetComponent<MeshRenderer>().sharedMaterial = green;
                UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
            }
        }
    }

    static Collider ConfigureMeetingZone(Transform meetingPoint)
    {
        CreateMeetingZone(meetingPoint);
        Transform zone = meetingPoint.Find("ZonaEncuentroFICCT");
        BoxCollider collider = GetOrAdd<BoxCollider>(zone.gameObject);
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0.3f, 0f);
        collider.size = new Vector3(5f, 1.2f, 5f);
        return collider;
    }

    static void CreateExitSigns()
    {
        GameObject root = GameObject.Find("SenalesSalidaFICCT") ?? new GameObject("SenalesSalidaFICCT");
        foreach (string thresholdName in new[] { "UmbralEntrada_00", "UmbralSalida_00" })
        {
            Transform threshold = GameObject.Find(thresholdName)?.transform;
            if (threshold == null || root.transform.Find($"Salida_{thresholdName}") != null)
                continue;
            GameObject sign = new GameObject($"Salida_{thresholdName}");
            sign.transform.SetParent(root.transform, false);
            sign.transform.position = threshold.position + Vector3.up * 2.1f;
            TextMesh text = sign.AddComponent<TextMesh>();
            text.text = "SALIDA";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.06f;
            text.fontSize = 60;
            text.color = Color.green;
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "PlacaSenal";
            plate.transform.SetParent(sign.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            plate.transform.localScale = new Vector3(2.4f, 0.7f, 0.06f);
            plate.GetComponent<MeshRenderer>().sharedMaterial = LoadMaterial("Assets/Materiales/FICCT/Mat_FICCT_Emisivo.mat");
            UnityEngine.Object.DestroyImmediate(plate.GetComponent<Collider>());
        }
    }

    static T GetOrAdd<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : Undo.AddComponent<T>(target);
    }

    static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{child}"))
            AssetDatabase.CreateFolder(parent, child);
    }

    static void DeleteSceneRoot(string name)
    {
        GameObject root = GameObject.Find(name);
        if (root != null)
            UnityEngine.Object.DestroyImmediate(root);
    }
}
