using System.Collections.Generic;
using SB.Core;
using SB.Scripts.Boss.Kraken;
using SB.Scripts.Projectiles;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SB.Scripts.Commander
{
    [DisallowMultipleComponent]
    public sealed class CommanderSkillFocusPresentation : MonoBehaviour
    {
        private const string FocusLayerName = "CommanderFocus";
        private static readonly int DrySurfaceId = Shader.PropertyToID("_CommanderFocusDry");
        private static readonly int SeaDesaturationId = Shader.PropertyToID("_CommanderFocusSeaDesaturation");

        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Light2D[] sceneLights = System.Array.Empty<Light2D>();
        [SerializeField, Tooltip("Sea tiles for all battle backgrounds kept visible by the Sea focus option.")]
        private Renderer[] seaRenderers = System.Array.Empty<Renderer>();
        [SerializeField, Min(0f), Tooltip("Seconds to keep the black background after the skill visual ends.")]
        private float endHoldSeconds = 0.2f;
        [SerializeField, Min(0f), Tooltip("Seconds for the black background to fade back into the game.")]
        private float fadeOutSeconds = 0.25f;

        private readonly HashSet<GameObject> focusObjects = new HashSet<GameObject>();
        private readonly List<GameObject> skillVisuals = new List<GameObject>();
        private readonly List<(GameObject Owner, CommanderFocusEnvironment Environment)> visibleEnvironmentCues = new();
        private readonly List<(GameObject Object, int Layer)> changedLayers = new();
        private readonly List<(Renderer Renderer, int Order)> changedSorting = new();
        private CommanderFocusEnvironment castEnvironment;
        private CommanderFocusEnvironment renderedEnvironment;
        private float castSeaDesaturation;
        private int focusLayer;
        private bool presenting;
        private bool awaitingActivation;
        private bool rendering;
        private int originalMask;
        private CameraClearFlags originalClearFlags;
        private Color originalBackground;
        private float originalDrySurface;
        private float originalSeaDesaturation;
        private Vector3 zoomAnchor;
        private float zoomAmount;
        private bool zoomApplied;
        private Vector3 originalCameraPosition;
        private float originalCameraSize;
        private float timedCueEndTime = -1f;
        private float firstBlackFrameTime = -1f;
        private float holdEndTime = -1f;
        private SpriteRenderer backgroundFade;
        private Sprite fadeSprite;
        private bool fading;
        private float fadeElapsed;

        internal Camera GameplayCamera => gameplayCamera;
        internal IReadOnlyList<Renderer> SeaRenderers => seaRenderers;
        internal bool IsPresenting => presenting;
        internal event System.Action PresentationChanged;
        internal event System.Action<float> BackgroundVisibilityChanged;
        internal float BackgroundVisibility => presenting ? (fading ? 1f - FadeOpacity : 0f) : 1f;

        internal void BeginCast(BattleSpawnData battle, CommanderFocusEnvironment environment, float seaDesaturation)
        {
            if (!EnsureFocus(battle, battle.EnemySpawnData.Enemies))
                return;

            awaitingActivation = true;
            castEnvironment = environment;
            castSeaDesaturation = environment == CommanderFocusEnvironment.Sea ? seaDesaturation : 0f;
            firstBlackFrameTime = -1f;
        }

        internal void FinishCast()
        {
            // Release the pending cast while active skill cues keep their own lifetimes.
            awaitingActivation = false;
            castEnvironment = CommanderFocusEnvironment.None;
            castSeaDesaturation = 0f;
        }

        internal void Begin(BattleSpawnData battle, GameObject skillVisual, IEnumerable<Enemy> struckEnemies)
        {
            if (skillVisual == null || !EnsureFocus(battle, struckEnemies))
                return;

            skillVisuals.Add(skillVisual);
            KeepCastEnvironment(skillVisual);
            foreach (Renderer renderer in skillVisual.GetComponentsInChildren<Renderer>(true))
                IncludeCombatantEffect(renderer);
        }

        internal void BeginTimed(BattleSpawnData battle, float duration, GameObject environmentOwner = null)
        {
            if (!EnsureFocus(battle, battle.EnemySpawnData.Enemies))
                return;

            timedCueEndTime = Mathf.Max(timedCueEndTime, Time.time + duration);
            KeepCastEnvironment(environmentOwner);
        }

        internal void SetCameraZoom(Vector3 anchor, float amount)
        {
            zoomAnchor = anchor;
            zoomAmount = amount;
        }

        private void KeepCastEnvironment(GameObject owner)
        {
            if (owner != null && castEnvironment != CommanderFocusEnvironment.None)
                visibleEnvironmentCues.Add((owner, castEnvironment));
        }

        private bool EnsureFocus(BattleSpawnData battle, IEnumerable<Enemy> enemies)
        {
            if (!isActiveAndEnabled || gameplayCamera == null || !gameplayCamera.isActiveAndEnabled)
                return false;

            if (!presenting)
            {
                focusLayer = LayerMask.NameToLayer(FocusLayerName);
                if (focusLayer < 0)
                    return false;

                StartFocus();
            }

            if (fading)
            {
                fading = false;
                backgroundFade.enabled = false;
                BackgroundVisibilityChanged?.Invoke(0f);
            }

            holdEndTime = -1f;
            focusObjects.RemoveWhere(static target => target == null);
            PruneEnvironmentCues();
            AddCombatantVisual(battle.MainShip);
            foreach (Ship escort in battle.EscortShips)
                AddCombatantVisual(escort);
            foreach (Enemy enemy in enemies)
                AddCombatantVisual(enemy);
            return true;
        }

        private void StartFocus()
        {
            presenting = true;
            BackgroundVisibilityChanged?.Invoke(0f);
            PresentationChanged?.Invoke();
            foreach (Light2D light in sceneLights)
                if (light != null) focusObjects.Add(light.gameObject);

            if (GraphicsSettings.currentRenderPipeline == null)
            {
                Camera.onPreCull += BeforeCameraRender;
                Camera.onPostRender += AfterCameraRender;
            }
            else
            {
                RenderPipelineManager.beginCameraRendering += BeforeScriptableCameraRender;
                RenderPipelineManager.endCameraRendering += AfterScriptableCameraRender;
            }
        }

        private void LateUpdate()
        {
            if (!presenting)
                return;
            if (gameplayCamera == null || !gameplayCamera.isActiveAndEnabled)
            {
                Cancel();
                return;
            }

            if (!fading && !CanContinuePresentation())
                BeginFadeOut();
            else if (fading)
            {
                fadeElapsed += Time.deltaTime;
                if (fadeElapsed >= fadeOutSeconds)
                    EndFocus();
                else
                {
                    backgroundFade.color = new Color(0f, 0f, 0f, FadeOpacity);
                    BackgroundVisibilityChanged?.Invoke(BackgroundVisibility);
                }
            }

            if (fading)
                FitBackgroundFade();
        }

        private void OnDisable() => Cancel();

        private void OnDestroy()
        {
            if (backgroundFade != null) Destroy(backgroundFade.gameObject);
            if (fadeSprite != null) Destroy(fadeSprite);
        }

        internal void Cancel()
        {
            visibleEnvironmentCues.Clear();
            EndFocus();
        }

        private void EndFocus()
        {
            bool wasPresenting = presenting;
            presenting = false;
            awaitingActivation = false;
            fading = false;
            fadeElapsed = 0f;
            if (backgroundFade != null) backgroundFade.enabled = false;
            Camera.onPreCull -= BeforeCameraRender;
            Camera.onPostRender -= AfterCameraRender;
            RenderPipelineManager.beginCameraRendering -= BeforeScriptableCameraRender;
            RenderPipelineManager.endCameraRendering -= AfterScriptableCameraRender;
            RestoreCamera();

            focusObjects.Clear();
            skillVisuals.Clear();
            PruneEnvironmentCues();
            castEnvironment = CommanderFocusEnvironment.None;
            castSeaDesaturation = 0f;
            zoomAmount = 0f;
            renderedEnvironment = CommanderFocusEnvironment.None;
            timedCueEndTime = -1f;
            firstBlackFrameTime = -1f;
            holdEndTime = -1f;
            if (wasPresenting)
            {
                BackgroundVisibilityChanged?.Invoke(1f);
                PresentationChanged?.Invoke();
            }
        }

        private float FadeOpacity => 1f - Mathf.SmoothStep(0f, 1f, fadeElapsed / fadeOutSeconds);

        private void BeginFadeOut()
        {
            if (fadeOutSeconds <= 0f || gameplayCamera == null)
            {
                EndFocus();
                return;
            }

            if (backgroundFade == null)
            {
                var backdrop = new GameObject("Commander Background Fade");
                backdrop.transform.SetParent(gameplayCamera.transform, false);
                backdrop.layer = gameplayCamera.gameObject.layer;
                backgroundFade = backdrop.AddComponent<SpriteRenderer>();
                fadeSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 2f, 2f),
                    new Vector2(0.5f, 0.5f), 1f);
                backgroundFade.sprite = fadeSprite;
                // Cover the environment while leaving ships, projectiles and overlay UI visible.
                backgroundFade.sortingLayerName = "BackGround";
                backgroundFade.sortingOrder = short.MaxValue;
            }

            fading = true;
            fadeElapsed = 0f;
            backgroundFade.color = Color.black;
            backgroundFade.enabled = true;
            FitBackgroundFade();
        }

        private void FitBackgroundFade()
        {
            float distance = gameplayCamera.nearClipPlane + 0.1f;
            float halfHeight = gameplayCamera.orthographic ? gameplayCamera.orthographicSize
                : Mathf.Tan(gameplayCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * distance;
            backgroundFade.transform.localPosition = new Vector3(0f, 0f, distance);
            backgroundFade.transform.localScale = new Vector3(halfHeight * gameplayCamera.aspect, halfHeight, 1f);
        }

        private bool CanContinuePresentation()
        {
            if (awaitingActivation || Time.time < timedCueEndTime)
                return true;

            skillVisuals.RemoveAll(static visual => visual == null || !visual.activeInHierarchy);
            if (skillVisuals.Count > 0)
                return true;

            if (holdEndTime < 0f)
                holdEndTime = Time.time + endHoldSeconds;
            return Time.time < holdEndTime;
        }

        internal void IncludeCombatantEffect(Renderer renderer)
        {
            if (presenting && renderer != null)
                focusObjects.Add(renderer.gameObject);
        }

        internal bool CanRevealAfterBlackout(float delay)
        {
            return !awaitingActivation || gameplayCamera == null || !gameplayCamera.isActiveAndEnabled ||
                (firstBlackFrameTime >= 0f && Time.time >= firstBlackFrameTime + delay);
        }

        private void AddCombatantVisual(Ship ship)
        {
            if (ship == null || !ship.isActiveAndEnabled)
                return;

            if (ship is KrakenPartEnemy kraken)
            {
                SpriteRenderer body = kraken.Presentation?.BodyRenderer;
                if (body != null) focusObjects.Add(body.gameObject);
                return;
            }

            Transform visual = ship is SeaCreatureEnemy creature
                ? creature.VisualRoot
                : ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.transform;
            if (visual == null)
                return;

            foreach (SpriteRenderer sprite in visual.GetComponentsInChildren<SpriteRenderer>(true))
                focusObjects.Add(sprite.gameObject);

            foreach (CaptainFruitAura aura in visual.GetComponentsInChildren<CaptainFruitAura>(true))
                IncludeCombatantEffect(aura.DetachedRenderer);

            var shield = ship.GetComponentInChildren<FleetIroncladShield>();
            if (shield != null)
            {
                IncludeCombatantEffect(shield.Renderer);
                IncludeCombatantEffect(shield.MoteRenderer);
            }
        }

        private void BeforeScriptableCameraRender(ScriptableRenderContext context, Camera camera) =>
            BeforeCameraRender(camera);

        private void AfterScriptableCameraRender(ScriptableRenderContext context, Camera camera) =>
            AfterCameraRender(camera);

        private void BeforeCameraRender(Camera camera)
        {
            if (camera != gameplayCamera)
                return;

            if (!presenting)
                return;

            if (!fading && !CanContinuePresentation())
            {
                BeginFadeOut();
                if (!presenting) return;
            }

            rendering = true;
            originalMask = camera.cullingMask;
            originalClearFlags = camera.clearFlags;
            originalBackground = camera.backgroundColor;
            originalDrySurface = Shader.GetGlobalFloat(DrySurfaceId);
            originalSeaDesaturation = Shader.GetGlobalFloat(SeaDesaturationId);
            PruneEnvironmentCues();
            if (!fading)
            {
                renderedEnvironment = castEnvironment;
                foreach (var cue in visibleEnvironmentCues)
                    if (cue.Environment == CommanderFocusEnvironment.Sea)
                        renderedEnvironment = cue.Environment;
            }

            bool showSea = renderedEnvironment == CommanderFocusEnvironment.Sea;
            if (!showSea)
                Shader.SetGlobalFloat(DrySurfaceId, fading ? Mathf.Lerp(originalDrySurface, 1f, FadeOpacity) : 1f);
            else
            {
                IncludeSeaInRender();
                if (castSeaDesaturation > 0f)
                    Shader.SetGlobalFloat(SeaDesaturationId, castSeaDesaturation);
            }
            if (fading)
                return;
            ApplyCameraZoom(camera);

            // Apply the layer only while rendering so simulation and pooled objects keep their layers.
            foreach (GameObject target in focusObjects)
                MoveToFocusLayer(target);

            foreach (Renderer[] projectile in PlayerProjectileVisuals.Active)
                foreach (Renderer renderer in projectile)
                    if (renderer != null) MoveToFocusLayer(renderer.gameObject);

            camera.cullingMask = 1 << focusLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
        }

        private void ApplyCameraZoom(Camera camera)
        {
            if (zoomAmount <= 0f || !camera.orthographic)
                return;

            zoomApplied = true;
            Transform view = camera.transform;
            originalCameraPosition = view.position;
            originalCameraSize = camera.orthographicSize;
            float scale = 1f / (1f + zoomAmount);
            Vector3 offset = Vector3.ProjectOnPlane(zoomAnchor - originalCameraPosition, view.forward);
            view.position += offset * (1f - scale);
            camera.orthographicSize = originalCameraSize * scale;
        }

        private void PruneEnvironmentCues() =>
            visibleEnvironmentCues.RemoveAll(static cue => cue.Owner == null || !cue.Owner.activeInHierarchy);

        private void IncludeSeaInRender()
        {
            foreach (Renderer renderer in seaRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;

                if (!fading)
                {
                    MoveToFocusLayer(renderer.gameObject);
                    continue;
                }

                // The sea tiles share the BackGround sorting layer with the return fade.
                changedSorting.Add((renderer, renderer.sortingOrder));
                renderer.sortingOrder = short.MaxValue;
            }
            if (fading)
                backgroundFade.sortingOrder = short.MaxValue - 1;
        }

        private void MoveToFocusLayer(GameObject target)
        {
            if (target == null || target.layer == focusLayer || (originalMask & (1 << target.layer)) == 0)
                return;

            changedLayers.Add((target, target.layer));
            target.layer = focusLayer;
        }

        private void AfterCameraRender(Camera camera)
        {
            if (camera != gameplayCamera)
                return;

            if (rendering && !fading && firstBlackFrameTime < 0f)
                firstBlackFrameTime = Time.time;
            RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (!rendering)
                return;

            rendering = false;
            Shader.SetGlobalFloat(DrySurfaceId, originalDrySurface);
            Shader.SetGlobalFloat(SeaDesaturationId, originalSeaDesaturation);
            foreach (var entry in changedLayers)
                if (entry.Object != null) entry.Object.layer = entry.Layer;
            changedLayers.Clear();
            foreach (var entry in changedSorting)
                if (entry.Renderer != null) entry.Renderer.sortingOrder = entry.Order;
            changedSorting.Clear();
            if (backgroundFade != null)
                backgroundFade.sortingOrder = short.MaxValue;

            if (gameplayCamera == null)
            {
                zoomApplied = false;
                return;
            }

            if (zoomApplied)
            {
                zoomApplied = false;
                gameplayCamera.transform.position = originalCameraPosition;
                gameplayCamera.orthographicSize = originalCameraSize;
            }
            gameplayCamera.cullingMask = originalMask;
            gameplayCamera.clearFlags = originalClearFlags;
            gameplayCamera.backgroundColor = originalBackground;
        }
    }
}
