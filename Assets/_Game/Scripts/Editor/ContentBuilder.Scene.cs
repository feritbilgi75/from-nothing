using System.Collections.Generic;
using System.IO;
using System.Linq;
using FromNothing.Game;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace FromNothing.EditorTools
{
    public static partial class ContentBuilder
    {
        public const string CharacterModel = "Assets/ThirdParty/Quaternius_AnimatedCharacters/FBX/Worker_Male.fbx";
        public const string ScenePath = Root + "/Scenes/Game.unity";

        // ------------------------------------------------------------------ character

        public static AnimatorController BuildCharacter()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(CharacterModel);
            if (imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || imp.clipAnimations.Length == 0)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                var clips = imp.defaultClipAnimations;
                foreach (var c in clips)
                    c.loopTime = c.name.EndsWith("Idle") || c.name.EndsWith("Walk") || c.name.EndsWith("Run");
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
            var all = AssetDatabase.LoadAllAssetsAtPath(CharacterModel).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            AnimationClip Clip(string suffix) => all.FirstOrDefault(c => c.name.EndsWith("|" + suffix));

            string path = Root + "/Art/Animations/AC_Survivor.controller";
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Swing", AnimatorControllerParameterType.Trigger);
            var sm = ac.layers[0].stateMachine;
            var loco = ac.CreateBlendTreeInController("Locomotion", out var tree);
            tree.blendParameter = "Speed";
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Walk"), 1.8f);
            tree.AddChild(Clip("Run"), 5.5f);
            sm.defaultState = loco;
            var swing = sm.AddState("Swing");
            swing.motion = Clip("SwordSlash");
            var toSwing = sm.AddAnyStateTransition(swing);
            toSwing.AddCondition(AnimatorConditionMode.If, 0, "Swing");
            toSwing.duration = 0.05f;
            var back = swing.AddTransition(loco);
            back.hasExitTime = true; back.exitTime = 0.85f; back.duration = 0.15f;
            EditorUtility.SetDirty(ac);
            return ac;
        }

        // ------------------------------------------------------------------ network prefabs

        public static void BuildNetworkPrefabs()
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "/Art/Animations/AC_Survivor.controller") ?? BuildCharacter();

            // WorldSync
            var ws = new GameObject("WorldSync");
            ws.AddComponent<NetworkObject>();
            ws.AddComponent<WorldSync>();
            ws.AddComponent<FactorySync>();
            var wsPrefab = PrefabUtility.SaveAsPrefabAsset(ws, Root + "/Prefabs/Network/WorldSync.prefab");
            Object.DestroyImmediate(ws);

            // Player
            var p = new GameObject("Player");
            p.AddComponent<NetworkObject>();
            var nt = p.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncRotAngleX = false; nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false; nt.SyncScaleY = false; nt.SyncScaleZ = false;
            nt.Interpolate = true;
            var cc = p.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.55f; cc.slopeLimit = 50f; cc.skinWidth = 0.04f;
            var motor = p.AddComponent<PlayerMotor>();
            var vitals = p.AddComponent<PlayerVitals>();
            var inter = p.AddComponent<PlayerInteractor>();
            var rig = p.AddComponent<FishingRig>();
            rig.LineMaterial = M("M_Fiber"); rig.BobberMaterial = M("M_Paint");
            var ctrl = p.AddComponent<PlayerController>();
            var builder = p.AddComponent<BuildController>();
            var net = p.AddComponent<PlayerNetwork>();
            net.Controller = ctrl;

            var camRoot = new GameObject("CameraRoot").transform;
            camRoot.SetParent(p.transform, false);
            camRoot.localPosition = new Vector3(0, 1.68f, 0);
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(camRoot, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 1600f; cam.fieldOfView = 75f; cam.enabled = false;
            var camData = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var listener = camGo.AddComponent<AudioListener>(); listener.enabled = false;
            var vmGo = new GameObject("ViewModel");
            vmGo.transform.SetParent(camGo.transform, false);
            var vm = vmGo.AddComponent<ViewModel>();

            var avatarGo = new GameObject("Avatar");
            avatarGo.transform.SetParent(p.transform, false);
            var avatar = avatarGo.AddComponent<RemoteAvatar>();
            var charModel = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModel);
            if (charModel != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(charModel);
                model.transform.SetParent(avatarGo.transform, false);
                var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
                float h = smr != null ? smr.bounds.size.y : 1.8f;
                model.transform.localScale = model.transform.localScale * (1.75f / Mathf.Max(0.1f, h));
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? null : m.name.StartsWith("Skin") ? Mat("M_Skin", "#B98464") : ConvertedCopy(m, 0f)).ToArray();
                var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                anim.runtimeAnimatorController = ac;
                anim.applyRootMotion = false;
                avatar.Animator = anim;
            }
            var tagGo = new GameObject("NameTag");
            tagGo.transform.SetParent(avatarGo.transform, false);
            tagGo.transform.localPosition = new Vector3(0, 2.1f, 0);
            var tm = tagGo.AddComponent<TextMesh>();
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tagGo.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.characterSize = 0.06f; tm.fontSize = 48; tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(1f, 0.97f, 0.9f);
            avatar.NameTag = tm;

            motor.CameraRoot = camRoot;
            ctrl.Motor = motor; ctrl.Vitals = vitals; ctrl.Interactor = inter; ctrl.CameraRoot = camRoot; ctrl.Camera = cam;
            ctrl.Listener = listener; ctrl.ViewModel = vm; ctrl.Avatar = avatar; ctrl.Builder = builder;

            var playerPrefab = PrefabUtility.SaveAsPrefabAsset(p, Root + "/Prefabs/Players/Player.prefab");
            Object.DestroyImmediate(p);

            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(Root + "/Prefabs/Network/NetworkPrefabs.asset");
            if (list == null) { list = ScriptableObject.CreateInstance<NetworkPrefabsList>(); AssetDatabase.CreateAsset(list, Root + "/Prefabs/Network/NetworkPrefabs.asset"); }
            foreach (var existing in list.PrefabList.ToList()) list.Remove(existing);
            list.Add(new NetworkPrefab { Prefab = wsPrefab });
            list.Add(new NetworkPrefab { Prefab = playerPrefab });
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ scene

        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataDir}/GameDatabase.asset");

            // Rendering settings
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) { urp.shadowDistance = 160f; urp.shadowCascadeCount = 4; EditorUtility.SetDirty(urp); }
            RenderSettings.skybox = M("M_Sky");

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF0D8");
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            if (sunGo.GetComponent<UniversalAdditionalLightData>() == null) sunGo.AddComponent<UniversalAdditionalLightData>();

            var envGo = new GameObject("Environment");
            var env = envGo.AddComponent<EnvironmentController>();
            env.Sun = sun;
            env.Water = M("M_Water");
            env.Apply();

            var volGo = new GameObject("PostProcess");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = BuildVolumeProfile();

            var ctxGo = new GameObject("GameContext");
            var ctx = ctxGo.AddComponent<GameContext>();
            ctx.Database = db;
            ctx.Streamer = ctxGo.AddComponent<WorldStreamer>();
            ctx.Environment = env;
            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(ctxGo.transform);
            ctx.Audio = audioGo.AddComponent<AudioService>();
            ctx.Audio.Library = db.Sfx;
            var fxGo = new GameObject("Effects");
            fxGo.transform.SetParent(ctxGo.transform);
            ctx.Effects = fxGo.AddComponent<ImpactEffects>();
            ctx.Effects.ParticleMaterial = M("M_Particles");

            ctxGo.AddComponent<FactoryView>();

            var oceanGo = new GameObject("Ocean");
            oceanGo.AddComponent<MeshFilter>();
            var oceanMr = oceanGo.AddComponent<MeshRenderer>();
            oceanMr.sharedMaterial = M("M_Water");
            var ocean = oceanGo.AddComponent<OceanView>();

            var menuCamGo = new GameObject("MenuCamera") { tag = "MenuCamera" };
            var menuCam = menuCamGo.AddComponent<Camera>();
            menuCam.fieldOfView = 55f; menuCam.nearClipPlane = 0.1f; menuCam.farClipPlane = 1600f;
            var mcd = menuCamGo.GetComponent<UniversalAdditionalCameraData>() ?? menuCamGo.AddComponent<UniversalAdditionalCameraData>();
            mcd.renderPostProcessing = true;
            mcd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            menuCamGo.AddComponent<AudioListener>();
            menuCamGo.transform.position = new Vector3(2048, 60, 2048);

            var netGo = new GameObject("NetworkManager");
            var nm = netGo.AddComponent<NetworkManager>();
            var utp = netGo.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Players/Player.prefab"),
                ConnectionApproval = true,
                TickRate = 30,
                EnableSceneManagement = true,
            };
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(Root + "/Prefabs/Network/NetworkPrefabs.asset") };
            var session = netGo.AddComponent<NetworkSession>();
            session.Net = nm;
            session.Context = ctx;
            session.WorldSyncPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Network/WorldSync.prefab").GetComponent<NetworkObject>();

            var backdrop = menuCamGo.AddComponent<MenuBackdrop>();
            backdrop.Session = session; backdrop.Context = ctx; backdrop.MenuCamera = menuCam; backdrop.Ocean = ocean;

            var uiGo = new GameObject("UI");
            var doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = BuildPanelSettings();
            var hud = uiGo.AddComponent<HudController>();
            hud.Session = session;
            hud.Context = ctx;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static VolumeProfile BuildVolumeProfile()
        {
            string path = Root + "/Art/VFX/PP_Stylized.asset";
            Directory.CreateDirectory(Root + "/Art/VFX");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            foreach (var c in profile.components.ToList()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            // ACES keeps highlight roll-off and mid-tone contrast (Neutral + +0.15 EV flattened the image).
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var col = profile.Add<ColorAdjustments>(true);
            // Rendering overhaul (RENDERING_OVERHAUL.md): exposure calibrated against the physically based sun/sky in
            // EnvironmentController; subtle bloom (HDR sun disc / glints only), slight warm white balance.
            col.postExposure.Override(-0.1f); col.contrast.Override(10f); col.saturation.Override(6f);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.12f); bloom.threshold.Override(1.2f); bloom.scatter.Override(0.55f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.12f); vig.smoothness.Override(0.5f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(2f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.98f, 1.0f, 1.04f, -0.02f)); smh.highlights.Override(new Vector4(1.02f, 1.0f, 0.97f, 0f));
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static PanelSettings BuildPanelSettings()
        {
            string path = Root + "/UI/PanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null) { ps = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(ps, path); }
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Root + "/UI/FromNothingTheme.tss");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        // ------------------------------------------------------------------ icons

        [MenuItem("From Nothing/Build/Render Item Icons")]
        public static void RenderIcons()
        {
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>($"{DataDir}/ItemDatabase.asset");
            if (db == null) return;
            Directory.CreateDirectory(IconDir);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;

            var rigRoot = new GameObject("IconRig") { hideFlags = HideFlags.DontSave };
            rigRoot.transform.position = new Vector3(0, -5000, 0);
            var camGo = new GameObject("IconCam") { hideFlags = HideFlags.DontSave };
            camGo.transform.SetParent(rigRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = 22f;
            cam.nearClipPlane = 0.01f; cam.farClipPlane = 50f;
            var data = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            var lightGo = new GameObject("IconLight") { hideFlags = HideFlags.DontSave };
            lightGo.transform.SetParent(rigRoot.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.4f; light.color = Hex("#FFF3E0");
            lightGo.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var jobs = new List<(UnityEngine.Object owner, GameObject model, string path)>();
            foreach (var item in db.Items) if (item != null && item.WorldModel != null) jobs.Add((item, item.WorldModel, $"{IconDir}/Icon_{item.Id}.png"));
            foreach (var b in db.Buildables) if (b != null && b.Prefab != null) jobs.Add((b, b.Prefab, $"{IconDir}/Icon_b_{b.Id}.png"));
            // Handbook "Nature" illustrations of gatherable nodes, rendered from the same prefabs the world spawns.
            var rc = AssetDatabase.LoadAssetAtPath<ResourceCatalog>($"{DataDir}/ResourceCatalog.asset");
            var vis = AssetDatabase.LoadAssetAtPath<FeatureVisualCatalog>($"{DataDir}/FeatureVisualCatalog.asset");
            if (rc != null && vis != null)
                foreach (var n in rc.Nodes)
                {
                    if (n == null || n.Kind == FeatureKind.WildAnimal) continue;
                    var e = vis.Find(n.Kind, n.Species) ?? vis.Entries.FirstOrDefault(x => x.Kind == n.Kind && x.Prefabs != null && x.Prefabs.Length > 0);
                    if (e != null && e.Prefabs != null && e.Prefabs.Length > 0 && e.Prefabs[0] != null) jobs.Add((n, e.Prefabs[0], $"{IconDir}/Icon_n_{n.Id}.png"));
                }
            foreach (var job in jobs)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(job.model);
                inst.hideFlags = HideFlags.DontSave;
                inst.transform.SetParent(rigRoot.transform, false);
                inst.transform.localRotation = Quaternion.Euler(0f, job.owner is BuildableDefinition ? 150f : -35f, 0f);
                foreach (var sl in inst.GetComponentsInChildren<Transform>()) if (sl.name == "StatusLight") sl.gameObject.SetActive(false);
                var rs = inst.GetComponentsInChildren<Renderer>();
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float radius = b.extents.magnitude;
                Vector3 dir = new Vector3(0.0f, 0.45f, -1f).normalized;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.72f;
                cam.transform.position = b.center + dir * dist;
                cam.transform.LookAt(b.center);

                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
                else cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                string path = job.path;
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(inst);

                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single; // Multiple mode yields no main Sprite asset
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) Debug.LogError($"[ContentBuilder] Icon sprite missing after import: {path}");
                if (job.owner is ItemDefinition idef) idef.Icon = sprite;
                else if (job.owner is BuildableDefinition bdef) bdef.Icon = sprite;
                else if (job.owner is ResourceNodeDefinition ndef) ndef.Illustration = sprite;
                EditorUtility.SetDirty(job.owner);
            }
            cam.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rigRoot);
            RenderSettings.fog = fog;
            AssetDatabase.SaveAssets();
        }
    }
}
