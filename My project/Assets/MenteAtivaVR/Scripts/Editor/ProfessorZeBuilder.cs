using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MenteAtiva.EditorTools
{
    /// <summary>
    /// Cria o Professor Zé: modelo estilizado leve (primitivas, ~40 draw calls antes de batching,
    /// adequado ao Quest 2), clips de animação, Animator Controller e prefab.
    /// O modelo pode ser substituído por um personagem rigado: basta manter os parâmetros do
    /// Animator ("State" e "Walking") e ligar os campos do VirtualAssistantController.
    /// </summary>
    public static class ProfessorZeBuilder
    {
        public const string Root = "Assets/MenteAtivaVR";
        public const string MaterialsDir = Root + "/Materials";
        public const string AnimationDir = Root + "/Animation";
        public const string PrefabDir = Root + "/Prefabs";
        public const string PrefabPath = PrefabDir + "/ProfessorZe.prefab";

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        public static void EnsureFolders()
        {
            foreach (var d in new[] { MaterialsDir, AnimationDir, PrefabDir, Root + "/Scenes" })
            {
                if (AssetDatabase.IsValidFolder(d)) continue;
                var parent = Path.GetDirectoryName(d).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(d));
            }
        }

        public static Material Mat(string name, Color color, bool unlit = false, float smoothness = 0.25f)
        {
            if (Mats.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = $"{MaterialsDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        // ================================================================== modelo

        public static GameObject BuildCharacter()
        {
            EnsureFolders();
            var skin = Mat("Ze_Pele", new Color(0.96f, 0.78f, 0.66f));
            var jacket = Mat("Ze_Casaco", new Color(0.55f, 0.40f, 0.28f));
            var trousers = Mat("Ze_Calcas", new Color(0.28f, 0.30f, 0.36f));
            var shirt = Mat("Ze_Camisa", new Color(0.97f, 0.97f, 0.95f));
            var hair = Mat("Ze_Cabelo", new Color(0.93f, 0.93f, 0.92f));
            var dark = Mat("Ze_Escuro", new Color(0.12f, 0.12f, 0.14f), false, 0.6f);
            var mouthMat = Mat("Ze_Boca", new Color(0.55f, 0.18f, 0.18f));
            var bow = Mat("Ze_Laco", new Color(0.80f, 0.15f, 0.20f));
            var shoes = Mat("Ze_Sapatos", new Color(0.30f, 0.18f, 0.10f), false, 0.5f);
            var patch = Mat("Ze_Remendo", new Color(0.42f, 0.30f, 0.20f));

            var root = new GameObject("ProfessorZe");

            // ---- pernas
            foreach (var side in new[] { 1, -1 })
            {
                var leg = Pivot(side > 0 ? "PernaD" : "PernaE", root.transform, new Vector3(0.11f * side, 0.9f, 0));
                Prim(PrimitiveType.Capsule, "Perna", leg, new Vector3(0, -0.42f, 0), new Vector3(0.16f, 0.42f, 0.16f), trousers);
                Prim(PrimitiveType.Cube, "Sapato", leg, new Vector3(0, -0.86f, 0.05f), new Vector3(0.14f, 0.08f, 0.27f), shoes);
            }

            // ---- corpo
            var body = Pivot("Corpo", root.transform, new Vector3(0, 0.9f, 0));
            Prim(PrimitiveType.Capsule, "Tronco", body, new Vector3(0, 0.3f, 0), new Vector3(0.46f, 0.33f, 0.34f), jacket);
            Prim(PrimitiveType.Sphere, "Barriga", body, new Vector3(0, 0.14f, 0.03f), new Vector3(0.48f, 0.42f, 0.4f), jacket);
            Prim(PrimitiveType.Cube, "Camisa", body, new Vector3(0, 0.45f, 0.155f), new Vector3(0.13f, 0.2f, 0.02f), shirt);
            Prim(PrimitiveType.Cube, "LacoE", body, new Vector3(-0.035f, 0.535f, 0.17f), new Vector3(0.06f, 0.045f, 0.02f), bow, new Vector3(0, 0, 12));
            Prim(PrimitiveType.Cube, "LacoD", body, new Vector3(0.035f, 0.535f, 0.17f), new Vector3(0.06f, 0.045f, 0.02f), bow, new Vector3(0, 0, -12));
            Prim(PrimitiveType.Sphere, "LacoNo", body, new Vector3(0, 0.535f, 0.18f), Vector3.one * 0.03f, bow);
            Prim(PrimitiveType.Cube, "Bolso", body, new Vector3(-0.13f, 0.38f, 0.15f), new Vector3(0.08f, 0.06f, 0.015f), patch);
            Prim(PrimitiveType.Cylinder, "Caneta", body, new Vector3(-0.13f, 0.43f, 0.16f), new Vector3(0.012f, 0.03f, 0.012f), bow);

            // ---- cabeça
            var head = Pivot("Cabeca", body, new Vector3(0, 0.66f, 0));
            Prim(PrimitiveType.Sphere, "Cara", head, new Vector3(0, 0.13f, 0), new Vector3(0.29f, 0.31f, 0.29f), skin);
            Prim(PrimitiveType.Sphere, "Cabelo", head, new Vector3(0, 0.2f, -0.045f), new Vector3(0.3f, 0.2f, 0.27f), hair);
            Prim(PrimitiveType.Sphere, "TufoE", head, new Vector3(-0.14f, 0.15f, -0.02f), new Vector3(0.08f, 0.1f, 0.1f), hair);
            Prim(PrimitiveType.Sphere, "TufoD", head, new Vector3(0.14f, 0.15f, -0.02f), new Vector3(0.08f, 0.1f, 0.1f), hair);
            Prim(PrimitiveType.Sphere, "OrelhaE", head, new Vector3(-0.15f, 0.12f, 0), new Vector3(0.05f, 0.075f, 0.04f), skin);
            Prim(PrimitiveType.Sphere, "OrelhaD", head, new Vector3(0.15f, 0.12f, 0), new Vector3(0.05f, 0.075f, 0.04f), skin);
            Prim(PrimitiveType.Sphere, "Nariz", head, new Vector3(0, 0.105f, 0.15f), new Vector3(0.055f, 0.065f, 0.06f), skin);
            var eyeL = Prim(PrimitiveType.Sphere, "OlhoE", head, new Vector3(-0.055f, 0.155f, 0.13f), new Vector3(0.035f, 0.045f, 0.02f), dark);
            var eyeR = Prim(PrimitiveType.Sphere, "OlhoD", head, new Vector3(0.055f, 0.155f, 0.13f), new Vector3(0.035f, 0.045f, 0.02f), dark);
            Prim(PrimitiveType.Cube, "SobrancelhaE", head, new Vector3(-0.058f, 0.205f, 0.135f), new Vector3(0.06f, 0.014f, 0.015f), hair, new Vector3(0, 0, -6));
            Prim(PrimitiveType.Cube, "SobrancelhaD", head, new Vector3(0.058f, 0.205f, 0.135f), new Vector3(0.06f, 0.014f, 0.015f), hair, new Vector3(0, 0, 6));
            Prim(PrimitiveType.Capsule, "Bigode", head, new Vector3(0, 0.072f, 0.145f), new Vector3(0.045f, 0.075f, 0.035f), hair, new Vector3(0, 0, 90));
            var mouth = Prim(PrimitiveType.Sphere, "Boca", head, new Vector3(0, 0.035f, 0.13f), new Vector3(0.07f, 0.025f, 0.02f), mouthMat);

            // óculos quadrados (aros feitos de barras finas)
            foreach (var side in new[] { -1, 1 })
            {
                float cx = 0.058f * side;
                const float z = 0.152f, w = 0.075f, h = 0.06f, t = 0.008f;
                Prim(PrimitiveType.Cube, "AroCima", head, new Vector3(cx, 0.155f + h / 2, z), new Vector3(w, t, t), dark);
                Prim(PrimitiveType.Cube, "AroBaixo", head, new Vector3(cx, 0.155f - h / 2, z), new Vector3(w, t, t), dark);
                Prim(PrimitiveType.Cube, "AroLado1", head, new Vector3(cx - w / 2, 0.155f, z), new Vector3(t, h, t), dark);
                Prim(PrimitiveType.Cube, "AroLado2", head, new Vector3(cx + w / 2, 0.155f, z), new Vector3(t, h, t), dark);
                Prim(PrimitiveType.Cube, "Haste", head, new Vector3(0.135f * side, 0.16f, 0.075f), new Vector3(t, t, 0.15f), dark);
            }
            Prim(PrimitiveType.Cube, "Ponte", head, new Vector3(0, 0.162f, 0.152f), new Vector3(0.03f, 0.008f, 0.008f), dark);

            // ---- braços
            AssistantArmRig rightRig = null, leftRig = null;
            Transform rightHand = null;
            foreach (var side in new[] { 1, -1 })
            {
                var shoulder = Pivot(side > 0 ? "OmbroD" : "OmbroE", body, new Vector3(0.27f * side, 0.55f, 0));
                var arm = Prim(PrimitiveType.Capsule, "Braco", shoulder, new Vector3(0, -0.275f, 0), new Vector3(0.12f, 0.275f, 0.12f), jacket);
                var hand = Prim(PrimitiveType.Sphere, "Mao", shoulder, new Vector3(0, -0.56f, 0), Vector3.one * 0.105f, skin);
                var rig = shoulder.gameObject.AddComponent<AssistantArmRig>();
                rig.shoulder = shoulder;
                rig.armMesh = arm.transform;
                rig.hand = hand.transform;
                rig.restLength = 0.56f;
                rig.maxStretch = 2.0f;
                if (side > 0) { rightRig = rig; rightHand = hand.transform; }
                else leftRig = rig;
            }

            // ---- lápis na mão direita (alinhado com o braço, ponta para -Y)
            var pencilRoot = new GameObject("Lapis").transform;
            pencilRoot.SetParent(rightHand, false);
            // a mão tem escala 0.105; compensar para trabalhar em metros
            pencilRoot.localScale = Vector3.one / 0.105f;
            pencilRoot.localPosition = new Vector3(0, -0.2f, 0.15f);
            var pencilYellow = Mat("Lapis_Amarelo", new Color(1f, 0.78f, 0.15f));
            var pencilWood = Mat("Lapis_Madeira", new Color(0.93f, 0.80f, 0.6f));
            var eraser = Mat("Lapis_Borracha", new Color(0.95f, 0.55f, 0.6f));
            Prim(PrimitiveType.Cylinder, "Corpo", pencilRoot, new Vector3(0, -0.06f, 0), new Vector3(0.018f, 0.07f, 0.018f), pencilYellow);
            Prim(PrimitiveType.Capsule, "Madeira", pencilRoot, new Vector3(0, -0.135f, 0), new Vector3(0.016f, 0.018f, 0.016f), pencilWood);
            Prim(PrimitiveType.Sphere, "Grafite", pencilRoot, new Vector3(0, -0.152f, 0), Vector3.one * 0.007f, dark);
            Prim(PrimitiveType.Cylinder, "Borracha", pencilRoot, new Vector3(0, 0.017f, 0), new Vector3(0.019f, 0.01f, 0.019f), eraser);
            var tip = new GameObject("Ponta").transform;
            tip.SetParent(pencilRoot, false);
            tip.localPosition = new Vector3(0, -0.156f, 0);
            var pencil = pencilRoot.gameObject.AddComponent<VirtualPencil>();
            Set(pencil, "tip", tip);

            // ---- componentes
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = BuildAnimator();
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var personality = root.AddComponent<AssistantPersonality>();
            personality.LoadDefaults();
            var voice = root.AddComponent<AssistantVoiceController>();
            var controller = root.AddComponent<VirtualAssistantController>();
            Set(controller, "animator", animator);
            Set(controller, "voice", voice);
            Set(controller, "personality", personality);
            Set(controller, "pencil", pencil);
            Set(controller, "head", head);
            Set(controller, "eyeLeft", eyeL.transform);
            Set(controller, "eyeRight", eyeR.transform);
            Set(controller, "mouth", mouth.transform);
            Set(controller, "rightArm", rightRig);
            Set(controller, "leftArm", leftRig);
            return root;
        }

        public static GameObject BuildPrefab()
        {
            var go = BuildCharacter();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ================================================================== animações

        private const string Body = "Corpo", Head = "Corpo/Cabeca", ArmR = "Corpo/OmbroD", ArmL = "Corpo/OmbroE", LegR = "PernaD", LegL = "PernaE";

        private class ClipBuilder
        {
            public readonly AnimationClip clip;
            private readonly float _length;

            public ClipBuilder(string name, float length)
            {
                clip = new AnimationClip { name = name, frameRate = 30 };
                _length = length;
            }

            /// <summary>Rotação local (Euler) com chaves igualmente espaçadas; a última repete a primeira (loop).</summary>
            public ClipBuilder Rot(string path, params Vector3[] keys)
            {
                var all = new List<Vector3>(keys) { keys[0] };
                for (int axis = 0; axis < 3; axis++)
                {
                    var curve = new AnimationCurve();
                    for (int i = 0; i < all.Count; i++)
                        curve.AddKey(new Keyframe(_length * i / (all.Count - 1), all[i][axis]));
                    for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                    var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), "localEulerAnglesRaw." + "xyz"[axis]);
                    AnimationUtility.SetEditorCurve(clip, binding, curve);
                }
                return this;
            }

            public ClipBuilder PosY(string path, float baseX, float baseZ, params float[] ys)
            {
                var all = new List<float>(ys) { ys[0] };
                var cy = new AnimationCurve();
                for (int i = 0; i < all.Count; i++) cy.AddKey(new Keyframe(_length * i / (all.Count - 1), all[i]));
                for (int i = 0; i < cy.length; i++) cy.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.x"), AnimationCurve.Constant(0, _length, baseX));
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.y"), cy);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.z"), AnimationCurve.Constant(0, _length, baseZ));
                return this;
            }

            public AnimationClip Save()
            {
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                string path = $"{AnimationDir}/Ze_{clip.name}.anim";
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (existing != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static Dictionary<AssistantState, AnimationClip> BuildClips(out AnimationClip walk)
        {
            var clips = new Dictionary<AssistantState, AnimationClip>();
            // Notas: braço em repouso aponta para baixo; X negativo levanta o braço para a frente;
            // Z positivo afasta o braço direito do corpo (Z negativo no esquerdo).

            clips[AssistantState.Idle] = new ClipBuilder("Idle", 2.8f)
                .PosY(Body, 0, 0, 0.9f, 0.906f)
                .Rot(Head, V(0, 0, 0), V(2, 3, 2), V(0, 0, 0), V(1, -3, -2))
                .Rot(ArmR, V(0, 0, 7), V(-4, 0, 9))
                .Rot(ArmL, V(0, 0, -7), V(-4, 0, -9))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Talking] = new ClipBuilder("Falar", 1.8f)
                .PosY(Body, 0, 0, 0.9f, 0.905f)
                .Rot(Head, V(0, 0, 0), V(5, 4, 2), V(-2, -3, 0), V(4, 2, -2))
                .Rot(ArmR, V(-20, 0, 12), V(-30, -10, 16), V(-22, 5, 10))
                .Rot(ArmL, V(-40, 0, -15), V(-55, 20, -25), V(-35, 10, -10))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Listening] = new ClipBuilder("Ouvir", 2.6f)
                .PosY(Body, 0, 0, 0.9f, 0.904f)
                .Rot(Head, V(5, 0, 10), V(6, 3, 12))
                .Rot(ArmR, V(-5, 0, 8), V(-6, 0, 9))
                .Rot(ArmL, V(-25, 20, -10), V(-28, 22, -12))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Thinking] = new ClipBuilder("Pensar", 2.6f)
                .PosY(Body, 0, 0, 0.9f, 0.903f)
                .Rot(Head, V(-10, 8, 8), V(-12, 12, 10), V(-9, 5, 6))
                .Rot(ArmR, V(-10, 0, 10), V(-12, 0, 11))
                .Rot(ArmL, V(-118, 28, 0), V(-122, 30, 2))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Writing] = new ClipBuilder("Escrever", 1.2f)
                .PosY(Body, 0, 0, 0.9f, 0.902f)
                .Rot(Head, V(18, -10, 0), V(20, -6, 2))
                .Rot(ArmR, V(-55, -5, 0), V(-62, 5, 3), V(-58, 0, -2))
                .Rot(ArmL, V(-30, 15, -10), V(-32, 15, -12))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Helping] = new ClipBuilder("Apontar", 2.0f)
                .PosY(Body, 0, 0, 0.9f, 0.904f)
                .Rot(Head, V(6, -8, 0), V(8, -6, 2))
                .Rot(ArmR, V(-85, -10, 0), V(-88, -8, 2))
                .Rot(ArmL, V(-15, 0, -10), V(-16, 0, -11))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Celebrating] = new ClipBuilder("Rir", 0.9f)
                .PosY(Body, 0, 0, 0.9f, 0.95f)
                .Rot(Head, V(-14, 0, -4), V(-8, 0, 4))
                .Rot(ArmR, V(0, 0, 140), V(-10, 0, 155))
                .Rot(ArmL, V(0, 0, -140), V(-10, 0, -155))
                .Rot(LegR, V(0, 0, 0), V(-6, 0, 0)).Rot(LegL, V(-6, 0, 0), V(0, 0, 0)).Save();

            clips[AssistantState.Confused] = new ClipBuilder("Confuso", 2.0f)
                .PosY(Body, 0, 0, 0.9f, 0.91f)
                .Rot(Head, V(0, 0, 14), V(2, 6, 16), V(0, -4, 12))
                .Rot(ArmR, V(-25, 0, 42), V(-30, 0, 48))
                .Rot(ArmL, V(-25, 0, -42), V(-30, 0, -48))
                .Rot(LegR, V(0, 0, 0)).Rot(LegL, V(0, 0, 0)).Save();

            clips[AssistantState.Playful] = new ClipBuilder("Brincar", 1.2f)
                .PosY(Body, 0, 0, 0.9f, 0.93f, 0.9f, 0.93f)
                .Rot(Body, V(0, 14, 0), V(0, -14, 0))
                .Rot(Head, V(0, 0, 10), V(0, 0, -10))
                .Rot(ArmR, V(-40, 0, 25), V(30, 0, 20))
                .Rot(ArmL, V(30, 0, -20), V(-40, 0, -25))
                .Rot(LegR, V(-10, 0, 0), V(5, 0, 0)).Rot(LegL, V(5, 0, 0), V(-10, 0, 0)).Save();

            walk = new ClipBuilder("Andar", 0.9f)
                .PosY(Body, 0, 0, 0.9f, 0.925f, 0.9f, 0.925f)
                .Rot(Head, V(2, 0, 0))
                .Rot(ArmR, V(22, 0, 8), V(-22, 0, 8))
                .Rot(ArmL, V(-22, 0, -8), V(22, 0, -8))
                .Rot(LegR, V(-25, 0, 0), V(25, 0, 0))
                .Rot(LegL, V(25, 0, 0), V(-25, 0, 0)).Save();
            return clips;
        }

        public static AnimatorController BuildAnimator()
        {
            EnsureFolders();
            var clips = BuildClips(out var walk);
            string path = $"{AnimationDir}/ProfessorZe.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("State", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("Walking", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;

            var names = new Dictionary<AssistantState, string>
            {
                { AssistantState.Idle, "Idle" }, { AssistantState.Talking, "Falar" }, { AssistantState.Listening, "Ouvir" },
                { AssistantState.Thinking, "Pensar" }, { AssistantState.Writing, "Escrever" }, { AssistantState.Helping, "Apontar" },
                { AssistantState.Celebrating, "Rir" }, { AssistantState.Confused, "Confuso" }, { AssistantState.Playful, "Brincar" }
            };

            int i = 0;
            foreach (var kv in clips)
            {
                var st = sm.AddState(names[kv.Key], new Vector3(300 + (i % 3) * 220, (i / 3) * 80, 0));
                st.motion = kv.Value;
                if (kv.Key == AssistantState.Idle) sm.defaultState = st;
                var tr = sm.AddAnyStateTransition(st);
                tr.AddCondition(AnimatorConditionMode.Equals, (int)kv.Key, "State");
                tr.AddCondition(AnimatorConditionMode.IfNot, 0, "Walking");
                tr.hasExitTime = false;
                tr.duration = 0.25f;
                tr.canTransitionToSelf = false;
                i++;
            }
            var walkState = sm.AddState("Andar", new Vector3(300, 300, 0));
            walkState.motion = walk;
            var wt = sm.AddAnyStateTransition(walkState);
            wt.AddCondition(AnimatorConditionMode.If, 0, "Walking");
            wt.hasExitTime = false;
            wt.duration = 0.2f;
            wt.canTransitionToSelf = false;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        // ================================================================== util

        public static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[MenteAtiva] Campo '{field}' não existe em {target.GetType().Name}"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
