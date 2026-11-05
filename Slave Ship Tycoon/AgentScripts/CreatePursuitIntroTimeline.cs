using System;
using System.Linq;
using SB.Scripts;
using SB.Scripts.Bounty;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

public static class CreatePursuitIntroTimeline
{
    private const string AssetFolder = "Assets/SB/Content/Bounty/Timeline";
    private const string TimelinePath = AssetFolder + "/PursuitIntro.playable";
    private const string RigName = "PursuitIntroTimeline";
    private const double IntroDuration = 4.6d;

    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/SB/Animations/Scenes/SampleScene.unity")
            throw new InvalidOperationException("Unexpected scene: " + scene.path);

        BountyPursuitController controller = FindSingle<BountyPursuitController>(scene);
        StageEncounterDirector encounter = FindSingle<StageEncounterDirector>(scene);
        SeaVoyageMotor voyage = FindSingle<SeaVoyageMotor>(scene);
        var encounterData = new SerializedObject(encounter);
        var voyageData = new SerializedObject(voyage);
        Transform enemyRoot = GetReference<Transform>(encounterData, "enemyFleetRoot");
        Transform destination = GetReference<Transform>(encounterData, "enemyFleetRootDestination");
        Transform playerRoot = GetReference<Transform>(voyageData, "fleetSpawnRoot");
        Transform cameraRoot = GetReference<Transform>(voyageData, "followingCamera");
        Transform cameraChild = cameraRoot.Find("Main Camera");
        Camera gameplayCamera = cameraChild != null ? cameraChild.GetComponent<Camera>() : null;
        if (gameplayCamera == null) throw new InvalidOperationException("Voyage camera rig needs its Main Camera child.");

        EnsureFolder(AssetFolder);
        TimelineAsset timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
        if (timeline == null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(TimelinePath) != null)
                throw new InvalidOperationException("An unrelated asset occupies " + TimelinePath);
            timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            timeline.name = "PursuitIntro";
            timeline.editorSettings.frameRate = 60d;
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = IntroDuration;
            AssetDatabase.CreateAsset(timeline, TimelinePath);
        }

        Transform rig = controller.transform.Find(RigName);
        if (rig == null)
        {
            var rigObject = new GameObject(RigName);
            Undo.RegisterCreatedObjectUndo(rigObject, "Create pursuit intro rig");
            rig = rigObject.transform;
            rig.SetParent(controller.transform, false);
        }
        PlayableDirector director = rig.GetComponent<PlayableDirector>();
        if (director == null) director = Undo.AddComponent<PlayableDirector>(rig.gameObject);
        BountyPursuitIntro intro = rig.GetComponent<BountyPursuitIntro>();
        if (intro == null) intro = Undo.AddComponent<BountyPursuitIntro>(rig.gameObject);
        Animator enemyProxy = EnsureProxy(rig, "EnemyOffset");
        Animator playerProxy = EnsureProxy(rig, "PlayerOffset");
        Animator cameraProxy = EnsureProxy(rig, "CameraOffset");

        AnimationClip enemyClip = EnsureClip("EnemyArrival", new[] {
            new Keyframe(0f, -12f, 4.1f, 4.1f),
            new Keyframe(2.7f, -1f, 4.1f, 4f),
            new Keyframe(3.2f, 0f, 0f, 0f), new Keyframe(4.6f, 0f, 0f, 0f)
        }, true);
        AnimationClip playerClip = EnsureClip("PlayerPursuit", new[] {
            new Keyframe(0f, -9f), new Keyframe(1.95f, -9f),
            new Keyframe(2.25f, -8.25f), new Keyframe(3.95f, -.6f),
            new Keyframe(4.25f, 0f), new Keyframe(4.6f, 0f)
        });
        AnimationClip cameraClip = EnsureClip("CameraFollow", new[] {
            new Keyframe(0f, 0f), new Keyframe(2f, 0f),
            new Keyframe(2.25f, -10.25f), new Keyframe(3.95f, -.6f),
            new Keyframe(4.25f, 0f), new Keyframe(4.6f, 0f)
        });

        Undo.RecordObject(director, "Bind pursuit intro Timeline");
        director.playableAsset = timeline;
        director.playOnAwake = false;
        director.timeUpdateMode = DirectorUpdateMode.GameTime;
        director.extrapolationMode = DirectorWrapMode.Hold;
        BindTrack(timeline, director, "Enemy arrival", enemyClip, enemyProxy);
        BindTrack(timeline, director, "Player pursuit", playerClip, playerProxy);
        BindTrack(timeline, director, "Camera follow", cameraClip, cameraProxy);

        var introData = new SerializedObject(intro);
        SetReference(introData, "director", director);
        SetReference(introData, "enemyOffsetProxy", enemyProxy.transform);
        SetReference(introData, "playerOffsetProxy", playerProxy.transform);
        SetReference(introData, "cameraOffsetProxy", cameraProxy.transform);
        SetReference(introData, "playerFleetRoot", playerRoot);
        SetReference(introData, "enemyFleetRoot", enemyRoot);
        SetReference(introData, "gameplayCamera", gameplayCamera);
        introData.ApplyModifiedProperties();
        EditorUtility.SetDirty(director);
        AssetDatabase.SaveAssetIfDirty(enemyClip);
        AssetDatabase.SaveAssetIfDirty(playerClip);
        AssetDatabase.SaveAssetIfDirty(cameraClip);
        AssetDatabase.SaveAssetIfDirty(timeline);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return new {
            timeline = TimelinePath,
            rig = controller.name + "/" + RigName,
            duration = timeline.duration,
            intro = intro.GetInstanceID(),
            playerOrigin = playerRoot.position,
            enemyCombatPosition = destination.position,
            cameraPosition = gameplayCamera.transform.position,
            cameraSize = gameplayCamera.orthographicSize,
            tracks = timeline.GetOutputTracks().Select(track => track.name).ToArray()
        };
    }

    private static void BindTrack(TimelineAsset timeline, PlayableDirector director, string name,
        AnimationClip clip, Animator proxy)
    {
        TrackAsset existing = timeline.GetOutputTracks().SingleOrDefault(track => track.name == name);
        AnimationTrack track = existing as AnimationTrack;
        if (existing != null && track == null)
            throw new InvalidOperationException("Expected AnimationTrack: " + name);
        if (track == null)
        {
            track = timeline.CreateTrack<AnimationTrack>(null, name);
            track.trackOffset = TrackOffset.ApplyTransformOffsets;
            track.position = Vector3.zero;
            track.eulerAngles = Vector3.zero;
            track.matchTargetFields = (MatchTargetFields)0;
        }
        if (!track.GetClips().Any())
        {
            TimelineClip timelineClip = track.CreateClip<AnimationPlayableAsset>();
            timelineClip.displayName = clip.name;
            timelineClip.start = 0d;
            timelineClip.duration = IntroDuration;
            timelineClip.clipIn = 0d;
            timelineClip.timeScale = 1d;
            timelineClip.easeInDuration = 0d;
            timelineClip.easeOutDuration = 0d;
            var animationAsset = (AnimationPlayableAsset)timelineClip.asset;
            animationAsset.clip = clip;
            animationAsset.removeStartOffset = false;
            animationAsset.position = Vector3.zero;
            animationAsset.eulerAngles = Vector3.zero;
            animationAsset.applyFootIK = false;
            animationAsset.loop = AnimationPlayableAsset.LoopMode.Off;
            animationAsset.matchTargetFields = (MatchTargetFields)0;
            EditorUtility.SetDirty(animationAsset);
        }
        director.SetGenericBinding(track, proxy);
        EditorUtility.SetDirty(track);
        EditorUtility.SetDirty(timeline);
    }

    private static AnimationClip EnsureClip(string name, Keyframe[] xKeys, bool preserveTangents = false)
    {
        string path = AssetFolder + "/" + name + ".anim";
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) return existing;
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            throw new InvalidOperationException("An unrelated asset occupies " + path);
        var clip = new AnimationClip { name = name, frameRate = 60f, wrapMode = WrapMode.Once };
        var curve = new AnimationCurve(xKeys);
        for (int index = 0; index < curve.length; index++)
        {
            if (preserveTangents) AnimationUtility.SetKeyBroken(curve, index, true);
            var mode = preserveTangents ? AnimationUtility.TangentMode.Free : AnimationUtility.TangentMode.ClampedAuto;
            AnimationUtility.SetKeyLeftTangentMode(curve, index, mode);
            AnimationUtility.SetKeyRightTangentMode(curve, index, mode);
        }
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.x"), curve);
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.y"), AnimationCurve.Constant(0f, (float)IntroDuration, 0f));
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.z"), AnimationCurve.Constant(0f, (float)IntroDuration, 0f));
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static Animator EnsureProxy(Transform rig, string name)
    {
        Transform child = rig.Find(name);
        if (child == null)
        {
            var proxyObject = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(proxyObject, "Create pursuit intro offset");
            child = proxyObject.transform;
            child.SetParent(rig, false);
        }
        Animator animator = child.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(child.gameObject);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        EditorUtility.SetDirty(animator);
        return animator;
    }

    private static T FindSingle<T>(Scene scene) where T : Component
    {
        T[] components = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
        if (components.Length != 1)
            throw new InvalidOperationException("Expected one " + typeof(T).Name + ", found " + components.Length);
        return components[0];
    }

    private static T GetReference<T>(SerializedObject data, string field) where T : UnityEngine.Object
    {
        var result = data.FindProperty(field).objectReferenceValue as T;
        if (result == null) throw new InvalidOperationException(data.targetObject.name + "." + field + " is missing.");
        return result;
    }

    private static void SetReference(SerializedObject data, string field, UnityEngine.Object value)
        => data.FindProperty(field).objectReferenceValue = value;

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
