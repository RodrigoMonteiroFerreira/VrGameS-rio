using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MenteAtiva.EditorTools
{
    /// <summary>
    /// Menu «Mente Ativa» → cria a cena de demonstração completa do Professor Zé.
    /// A cena é recriada do zero: pode ser executada de novo sempre que quiser repor o estado original.
    /// </summary>
    public static class MenteAtivaSceneBuilder
    {
        public const string ScenePath = ProfessorZeBuilder.Root + "/Scenes/ProfessorZe_Demo.unity";

        // Layout do palco (metros, jogador sentado na origem a olhar para +Z, olhos a 1.2 m)
        private static readonly Vector3 PanelPos = new Vector3(-0.5f, 1.2f, 1.15f);
        private static readonly Vector3 ScreensPos = new Vector3(-0.48f, 1.22f, 1.1f);
        private static readonly Vector3 BoardPos = new Vector3(-0.38f, 1.05f, 1.08f);
        private static readonly Vector3 HudPos = new Vector3(-0.2f, 0.7f, 0.78f);
        private static readonly Vector3 ProPos = new Vector3(-0.15f, 1.18f, 1.0f);
        private static readonly Vector3 NotebookPos = new Vector3(0.62f, 1.0f, 1.0f);
        private static readonly Vector3 SpotNotebook = new Vector3(0.95f, 0f, 1.55f);
        private static readonly Vector3 SpotBoard = new Vector3(-0.3f, 0f, 1.68f);
        private const float ScreensScale = 0.85f;

        [MenuItem("Mente Ativa/1. Criar cena demonstrativa do Professor Zé", priority = 1)]
        public static void BuildDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ProfessorZeBuilder.EnsureFolders();
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
            {
                EditorUtility.DisplayDialog("Mente Ativa VR",
                    "Faltam os recursos do TextMeshPro.\nUse Window > TextMeshPro > Import TMP Essential Resources e volte a executar este menu.", "OK");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildEnvironment();

            // ---------------------------------------------------- palco
            var stage = new GameObject("Palco (acompanha o jogador)").transform;
            var uiRoot = new GameObject("Interface (altura dos olhos)").transform;
            uiRoot.SetParent(stage, false);
            Transform Anchor(string name, Vector3 pos, Vector3 euler, Transform parent = null)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent != null ? parent : stage, false);
                t.localPosition = pos;
                t.localEulerAngles = euler;
                return t;
            }
            float Yaw(Vector3 p) => Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;

            var panelAnchor = Anchor("Ancora_PainelPerguntas", PanelPos, new Vector3(0, Yaw(PanelPos), 0), uiRoot);
            panelAnchor.localScale = Vector3.one * 0.9f;
            var screensAnchor = Anchor("Ancora_Ecras", ScreensPos, new Vector3(0, Yaw(ScreensPos), 0), uiRoot);
            screensAnchor.localScale = Vector3.one * ScreensScale;
            var boardAnchor = Anchor("Ancora_TabuleiroMemoria", BoardPos, new Vector3(15, Yaw(BoardPos), 0), uiRoot);
            boardAnchor.localScale = Vector3.one * 0.9f;
            var hudAnchor = Anchor("Ancora_Controlos", HudPos, new Vector3(40, Yaw(HudPos), 0), uiRoot);
            var proAnchor = Anchor("Ancora_PainelProfissional", ProPos, new Vector3(0, Yaw(ProPos), 0), uiRoot);
            proAnchor.localScale = Vector3.one * 0.8f;
            var spotNotebook = Anchor("Ponto_Ze_Caderno", SpotNotebook, Vector3.zero);
            var spotBoard = Anchor("Ponto_Ze_Tabuleiro", SpotBoard, Vector3.zero);

            // secretária em frente ao jogador
            var wood = ProfessorZeBuilder.Mat("Amb_Madeira", new Color(0.55f, 0.38f, 0.24f), false, 0.35f);
            var desk = new GameObject("Secretaria").transform;
            desk.SetParent(stage, false);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Tampo", desk, new Vector3(-0.25f, 0.62f, 0.85f), new Vector3(1.1f, 0.04f, 0.5f), wood);
            foreach (var x in new[] { -0.75f, 0.25f })
                foreach (var z in new[] { 0.65f, 1.05f })
                    ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Perna", desk, new Vector3(x, 0.3f, z), new Vector3(0.05f, 0.6f, 0.05f), wood);

            // atril com o caderno
            var lectern = new GameObject("Atril").transform;
            lectern.SetParent(stage, false);
            var metal = ProfessorZeBuilder.Mat("Amb_Metal", new Color(0.3f, 0.3f, 0.32f), false, 0.7f);
            ProfessorZeBuilder.Prim(PrimitiveType.Cylinder, "Poste", lectern, new Vector3(NotebookPos.x, 0.47f, NotebookPos.z + 0.08f), new Vector3(0.05f, 0.47f, 0.05f), metal);
            ProfessorZeBuilder.Prim(PrimitiveType.Cylinder, "Base", lectern, new Vector3(NotebookPos.x, 0.01f, NotebookPos.z + 0.08f), new Vector3(0.35f, 0.01f, 0.35f), metal);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Prancha", lectern, NotebookPos + new Vector3(0, -0.03f, 0.03f), new Vector3(0.72f, 0.02f, 0.5f), wood,
                new Vector3(-55, Yaw(NotebookPos), 0));

            var notebookGo = new GameObject("CadernoVirtual");
            notebookGo.transform.SetParent(stage, false);
            notebookGo.transform.localPosition = NotebookPos;
            notebookGo.transform.localEulerAngles = new Vector3(35, Yaw(NotebookPos), 0);
            var notebook = notebookGo.AddComponent<VirtualNotebook>();
            ProfessorZeBuilder.Set(notebook, "coverMaterial", ProfessorZeBuilder.Mat("Caderno_Capa", new Color(0.62f, 0.2f, 0.16f), false, 0.3f));
            ProfessorZeBuilder.Set(notebook, "boardMaterial", ProfessorZeBuilder.Mat("Caderno_Contracapa", new Color(0.5f, 0.16f, 0.13f), false, 0.3f));
            ProfessorZeBuilder.Set(notebook, "lineMaterial", ProfessorZeBuilder.Mat("Caderno_Tinta", new Color(0.17f, 0.17f, 0.22f), true));

            // ---------------------------------------------------- Professor Zé
            var prefab = ProfessorZeBuilder.BuildPrefab();
            var ze = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            ze.transform.SetParent(stage, false);
            ze.transform.localPosition = SpotNotebook;
            ze.transform.localRotation = Quaternion.LookRotation(-new Vector3(SpotNotebook.x, 0, SpotNotebook.z));
            var controller = ze.GetComponent<VirtualAssistantController>();
            ProfessorZeBuilder.Set(controller, "notebook", notebook);
            ProfessorZeBuilder.Set(notebook, "pencil", ze.GetComponentInChildren<VirtualPencil>());

            // ---------------------------------------------------- sistemas
            var systems = new GameObject("MenteAtiva_Sistemas");
            systems.AddComponent<PlayerProfileManager>();
            systems.AddComponent<AccessibilityManager>();
            systems.AddComponent<CognitiveLevelManager>();
            systems.AddComponent<AdaptiveDifficultyManager>();
            systems.AddComponent<PlayerProgressManager>();
            var conversation = systems.AddComponent<AssistantConversationManager>();
            ProfessorZeBuilder.Set(conversation, "assistant", controller);

            var ui = new GameObject("MenteAtiva_Interface");
            var nameInput = ui.AddComponent<PlayerNameInput>();
            ProfessorZeBuilder.Set(nameInput, "panelAnchor", screensAnchor);
            ProfessorZeBuilder.Set(nameInput, "voice", ze.GetComponent<AssistantVoiceController>());
            var screens = ui.AddComponent<GameScreens>();
            ProfessorZeBuilder.Set(screens, "anchor", screensAnchor);
            var hud = ui.AddComponent<ActivityHUD>();
            ProfessorZeBuilder.Set(hud, "anchor", hudAnchor);
            var dashboard = ui.AddComponent<ProfessionalDashboard>();
            ProfessorZeBuilder.Set(dashboard, "anchor", proAnchor);

            var activities = new GameObject("MenteAtiva_Atividades");
            var distractions = activities.AddComponent<MemoryGameDistractionSystem>();
            var memory = activities.AddComponent<MemoryCardGame>();
            ProfessorZeBuilder.Set(memory, "boardAnchor", boardAnchor);
            ProfessorZeBuilder.Set(memory, "distractions", distractions);
            var questions = activities.AddComponent<QuestionActivity>();
            ProfessorZeBuilder.Set(questions, "panelAnchor", panelAnchor);

            var game = systems.AddComponent<MenteAtivaGame>();
            ProfessorZeBuilder.Set(game, "assistant", controller);
            ProfessorZeBuilder.Set(game, "conversation", conversation);
            ProfessorZeBuilder.Set(game, "notebook", notebook);
            ProfessorZeBuilder.Set(game, "nameInput", nameInput);
            ProfessorZeBuilder.Set(game, "screens", screens);
            ProfessorZeBuilder.Set(game, "hud", hud);
            ProfessorZeBuilder.Set(game, "dashboard", dashboard);
            ProfessorZeBuilder.Set(game, "memoryGame", memory);
            ProfessorZeBuilder.Set(game, "questionActivity", questions);
            ProfessorZeBuilder.Set(game, "stageRoot", stage);
            ProfessorZeBuilder.Set(game, "uiHeightRoot", uiRoot);
            ProfessorZeBuilder.Set(game, "spotNotebook", spotNotebook);
            ProfessorZeBuilder.Set(game, "spotBoard", spotBoard);

            // ---------------------------------------------------- câmara / XR
            var cam = CreatePlayerRig(out bool usedXrOrigin);
            var testRig = cam.gameObject.AddComponent<DesktopTestRig>();
            ProfessorZeBuilder.Set(testRig, "game", game);
            CreateEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild();
            Selection.activeGameObject = ze;
            Debug.Log($"[MenteAtiva] Cena criada em {ScenePath}. XR Origin do XRI: {(usedXrOrigin ? "sim" : "não (câmara simples)")}. Carregue em Play para testar com o rato.");
        }

        // ================================================================== ambiente

        private static void Static(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform c in go.transform) Static(c.gameObject);
        }

        private static void BuildEnvironment()
        {
            var env = new GameObject("Ambiente_SalaDeEstudo");
            var floor = ProfessorZeBuilder.Mat("Amb_Chao", new Color(0.62f, 0.47f, 0.33f), false, 0.3f);
            var wall = ProfessorZeBuilder.Mat("Amb_Parede", new Color(0.96f, 0.90f, 0.80f), false, 0.1f);
            var wall2 = ProfessorZeBuilder.Mat("Amb_ParedeVerde", new Color(0.62f, 0.76f, 0.66f), false, 0.1f);
            var ceiling = ProfessorZeBuilder.Mat("Amb_Teto", new Color(0.98f, 0.97f, 0.94f), false, 0.05f);
            var rug = ProfessorZeBuilder.Mat("Amb_Tapete", new Color(0.70f, 0.30f, 0.28f), false, 0.05f);
            var wood = ProfessorZeBuilder.Mat("Amb_Madeira", new Color(0.55f, 0.38f, 0.24f), false, 0.35f);
            var plant = ProfessorZeBuilder.Mat("Amb_Planta", new Color(0.30f, 0.60f, 0.32f), false, 0.2f);
            var pot = ProfessorZeBuilder.Mat("Amb_Vaso", new Color(0.78f, 0.45f, 0.30f), false, 0.2f);
            var board = ProfessorZeBuilder.Mat("Amb_Quadro", new Color(0.16f, 0.30f, 0.24f), false, 0.1f);
            var window = ProfessorZeBuilder.Mat("Amb_Janela", new Color(0.75f, 0.88f, 1f), true);
            var books = new[]
            {
                ProfessorZeBuilder.Mat("Amb_Livro1", new Color(0.75f, 0.25f, 0.2f)),
                ProfessorZeBuilder.Mat("Amb_Livro2", new Color(0.2f, 0.4f, 0.7f)),
                ProfessorZeBuilder.Mat("Amb_Livro3", new Color(0.85f, 0.7f, 0.25f))
            };
            var t = env.transform;
            var floorGo = ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Chao", t, new Vector3(0, -0.05f, 1f), new Vector3(8, 0.1f, 8), floor);
            floorGo.AddComponent<BoxCollider>(); // o XR Origin tem gravidade: precisa de chão físico
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Teto", t, new Vector3(0, 3.05f, 1f), new Vector3(8, 0.1f, 8), ceiling);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "ParedeFundo", t, new Vector3(0, 1.5f, 4.2f), new Vector3(8, 3, 0.1f), wall2);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "ParedeTras", t, new Vector3(0, 1.5f, -2.5f), new Vector3(8, 3, 0.1f), wall);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "ParedeEsq", t, new Vector3(-3.2f, 1.5f, 1f), new Vector3(0.1f, 3, 8), wall);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "ParedeDir", t, new Vector3(3.2f, 1.5f, 1f), new Vector3(0.1f, 3, 8), wall);
            ProfessorZeBuilder.Prim(PrimitiveType.Cylinder, "Tapete", t, new Vector3(0, 0.005f, 1.2f), new Vector3(3f, 0.005f, 2.4f), rug);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "QuadroVerde", t, new Vector3(0.2f, 1.75f, 4.13f), new Vector3(2.4f, 1.1f, 0.04f), board);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "MolduraQuadro", t, new Vector3(0.2f, 1.75f, 4.15f), new Vector3(2.55f, 1.25f, 0.03f), wood);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Janela", t, new Vector3(3.14f, 1.7f, 1.6f), new Vector3(0.02f, 1.1f, 1.4f), window);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "MolduraJanela", t, new Vector3(3.15f, 1.7f, 1.6f), new Vector3(0.03f, 1.2f, 1.5f), wood);

            // estante com livros
            var shelf = new GameObject("Estante").transform;
            shelf.SetParent(t, false);
            shelf.localPosition = new Vector3(-2.6f, 0, 2.8f);
            shelf.localEulerAngles = new Vector3(0, -50, 0);
            ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Corpo", shelf, new Vector3(0, 0.9f, 0), new Vector3(1.2f, 1.8f, 0.35f), wood);
            for (int row = 0; row < 3; row++)
                for (int b = 0; b < 7; b++)
                    ProfessorZeBuilder.Prim(PrimitiveType.Cube, "Livro", shelf, new Vector3(-0.45f + b * 0.15f, 0.35f + row * 0.55f, -0.12f),
                        new Vector3(0.1f, 0.38f, 0.22f), books[(row + b) % 3]);

            // plantas
            foreach (var p in new[] { new Vector3(1.9f, 0, 2.9f), new Vector3(-1.9f, 0, -1.2f) })
            {
                var pl = new GameObject("Planta").transform;
                pl.SetParent(t, false);
                pl.localPosition = p;
                ProfessorZeBuilder.Prim(PrimitiveType.Cylinder, "Vaso", pl, new Vector3(0, 0.2f, 0), new Vector3(0.35f, 0.2f, 0.35f), pot);
                ProfessorZeBuilder.Prim(PrimitiveType.Sphere, "Folhas", pl, new Vector3(0, 0.7f, 0), new Vector3(0.7f, 0.8f, 0.7f), plant);
            }
            Static(env);

            // luz quente, sem sombras em tempo real (desempenho no Quest)
            var lightGo = new GameObject("Luz_Sol");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(50, -30, 0);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.85f, 0.82f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.56f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.28f, 0.22f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
        }

        // ================================================================== jogador

        private static Camera CreatePlayerRig(out bool usedXrOrigin)
        {
            usedXrOrigin = false;
            var guid = AssetDatabase.FindAssets("XR Origin (XR Rig) t:Prefab")
                .FirstOrDefault(g => AssetDatabase.GUIDToAssetPath(g).Contains("Starter Assets"));
            if (guid != null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var origin = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                origin.transform.position = Vector3.zero;
                // conforto: sem deslocação contínua nem teletransporte (jogo sentado e tranquilo)
                foreach (var mb in origin.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    string n = mb.GetType().Name;
                    if (n.Contains("ContinuousMoveProvider") || n.Contains("TeleportationProvider") || n.Contains("ContinuousTurnProvider")
                        || n.Contains("GrabMoveProvider") || n.Contains("ClimbProvider"))
                        mb.enabled = false;
                }
                var cam = origin.GetComponentsInChildren<Camera>(true).FirstOrDefault();
                if (cam != null)
                {
                    cam.tag = "MainCamera";
                    cam.nearClipPlane = 0.05f;
                    usedXrOrigin = true;
                    return cam;
                }
                Object.DestroyImmediate(origin);
            }

            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.05f;
            go.AddComponent<AudioListener>();
            go.transform.position = new Vector3(0, 1.2f, 0);
            return c;
        }

        private static void CreateEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            var xrModule = Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule, Unity.XR.Interaction.Toolkit");
            if (xrModule != null) es.AddComponent(xrModule);
            else es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        private static void AddSceneToBuild()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== Quest

        [MenuItem("Mente Ativa/2. Configurar definições para Meta Quest 2", priority = 20)]
        public static void ConfigureForQuest()
        {
            PlayerSettings.companyName = "Mente Ativa";
            PlayerSettings.productName = "Mente Ativa VR";
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetApplicationIdentifier(android, "pt.menteativa.vr");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 4;

            // Pipeline móvel do URP para o Quest (o projeto inclui Mobile_RPAsset por omissão)
            var mobile = AssetDatabase.FindAssets("Mobile_RPAsset t:UniversalRenderPipelineAsset").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            string msg = "";
            if (mobile != null)
            {
                var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(mobile);
                int q = Array.IndexOf(QualitySettings.names, "Mobile");
                if (q >= 0)
                {
                    QualitySettings.SetQualityLevel(q, true);
                    QualitySettings.renderPipeline = asset;
                    msg += "Nível de qualidade «Mobile» ativo com Mobile_RPAsset.\n";
                }
            }

            bool androidInstalled = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            if (androidInstalled && EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                if (EditorUtility.DisplayDialog("Mente Ativa VR", "Mudar a plataforma para Android agora? (pode demorar alguns minutos)", "Mudar", "Depois"))
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }
            msg += androidInstalled
                ? "Definições Android aplicadas (IL2CPP, ARM64, API 32)."
                : "O módulo Android Build Support NÃO está instalado. Instale-o no Unity Hub (com OpenJDK e Android SDK/NDK).";
            msg += "\n\nFalta (manual, uma vez): Project Settings > XR Plug-in Management > separador Android > ativar OpenXR " +
                   "e o grupo de funcionalidades «Meta Quest»; em OpenXR adicionar o perfil «Oculus Touch Controller Profile».";
            EditorUtility.DisplayDialog("Mente Ativa VR", msg, "OK");
        }
    }
}
