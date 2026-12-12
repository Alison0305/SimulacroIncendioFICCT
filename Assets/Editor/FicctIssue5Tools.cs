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
            for (int index = 0; index < 20; index++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("FICCT personajes", $"Creando agente {index + 1} de 20", index / 20f))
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
        EditorUtility.DisplayDialog("FICCT rescates", $"Configuracion completada. Personas rescatables: {configuredRescues}/3. Guarda la escena y prueba Play Mode.", "Aceptar");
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
        EditorUtility.DisplayDialog("FICCT indicadores", $"Indicadores configurados. Personas marcadas: {rescues}/3.", "Aceptar");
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
            smokeData.FindProperty("densidadMaxima").floatValue = 0.025f;
            smokeData.FindProperty("segundosHastaMaximo").floatValue = 75f;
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
