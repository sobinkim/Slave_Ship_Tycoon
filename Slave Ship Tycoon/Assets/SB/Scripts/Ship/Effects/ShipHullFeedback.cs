using System.Collections;
using SB.Core;
using SB.Core.EventBus;
using UnityEngine;
using UnityEngine.Rendering;

namespace SB.Scripts
{
    [DisallowMultipleComponent, DefaultExecutionOrder(350)]
    public sealed class ShipHullFeedback : MonoBehaviour
    {
        [Header("Explicit ship references")]
        [SerializeField] private EntityHealth health;
        [SerializeField] private SpriteRenderer hull;
        [SerializeField] private SpriteRenderer healthFill;
        [SerializeField] private GameObject healthBar;
        [SerializeField] private SortingGroup healthBarSorting;
        [Header("Hit and hull condition")]
        [SerializeField] private Color hitColor = new Color(1f, .91f, .68f);
        [SerializeField] private Color healthyColor = new Color(.22f, .78f, .62f);
        [SerializeField] private Color warningColor = new Color(1f, .65f, .15f);
        [SerializeField] private Color dangerColor = new Color(.91f, .39f, .21f);
        [SerializeField, Range(0f, 1f)] private float warningThreshold = .6f;
        [SerializeField, Range(0f, 1f)] private float dangerThreshold = .3f;
        [SerializeField, Min(.01f)] private float hitSeconds = .16f;
        [SerializeField, Min(.01f), Tooltip("피격 후 체력바가 목표 체력까지 따라가는 시간")]
        private float healthDrainSeconds = .12f;
        [SerializeField, Min(.01f)] private float barWidth = .7f;
        [SerializeField, Min(.01f)] private float barHeight = .045f;
        [SerializeField, Tooltip("전투 상태와 관계없이 체력바를 계속 표시합니다.")]
        private bool alwaysShowHealth = true;
        [SerializeField, Tooltip("체력바를 표시합니다. 연출 전용 운송선은 해제합니다.")]
        private bool showHealthBar = true;
        private Color hullColor;
        private SortingGroup hullSorting;
        private Transform healthBarTransform;
        private SpriteRenderer healthBarTrack;
        private Vector3 healthBarBaseLocalPosition;
        private float healthBarBaseHeight;
        private float healthBarBorderHeight;
        private float renderedFillHeight;
        private Camera healthBarCamera;
        private Vector3 healthFillBaseLocalPosition;
        private float displayedHealthRatio;
        private float previousHealth;
        private bool isBattleActive;
        private Coroutine hitRoutine;
        private Coroutine healthBarRoutine;
        private bool hasPressure;
        private float pressureAge, pressureSeconds, pressureDepth, pressureRoll;
        private Vector3 pressureBasePosition;
        private Quaternion pressureBaseRotation;

        public void PlayHeavyPress(float depth,float seconds,float roll)
        {
            if(!isActiveAndEnabled || hull==null || hull.transform==health.transform) return;
            RestorePressure();
            pressureBasePosition=hull.transform.localPosition;
            pressureBaseRotation=hull.transform.localRotation;
            pressureAge=0;pressureSeconds=Mathf.Max(.05f,seconds);
            pressureDepth=depth;pressureRoll=roll;hasPressure=true;
        }
        private void LateUpdate()
        {
            if (healthBarSorting != null && healthBarSorting.isActiveAndEnabled)
            {
                SyncHealthBarScale();
                SyncHealthBarSorting();
            }

            if(!hasPressure || hull==null) return;
            pressureAge+=Time.deltaTime;
            float t=Mathf.Clamp01(pressureAge/pressureSeconds);
            float weight=t<.25f?Mathf.SmoothStep(0,1,t/.25f):1-Mathf.SmoothStep(0,1,(t-.25f)/.75f);
            hull.transform.localPosition=pressureBasePosition+Vector3.down*pressureDepth*weight;
            hull.transform.localRotation=pressureBaseRotation*Quaternion.Euler(0,0,pressureRoll*weight);
            if(t>=1) RestorePressure();
        }
        private void RestorePressure()
        {
            if(hasPressure && hull!=null)
            {hull.transform.localPosition=pressureBasePosition;hull.transform.localRotation=pressureBaseRotation;}
            hasPressure=false;
        }

        private void Awake()
        {
            if (health == null || hull == null)
            {
                Debug.LogError("ShipHullFeedback requires health and hull references.", this);
                enabled = false;
                return;
            }
            hullColor = hull.color;
            renderedFillHeight = barHeight;

            if (healthBarSorting != null)
            {
                healthBarTransform = healthBarSorting.transform;
                healthBarBaseLocalPosition = healthBarTransform.localPosition;
                healthBarTrack = healthBarTransform.Find("Track")?.GetComponent<SpriteRenderer>();
                if (healthBarTrack != null && healthBarTrack.sprite != null &&
                    healthBarTrack.drawMode == SpriteDrawMode.Sliced)
                {
                    healthBarBaseHeight = healthBarTrack.size.y;
                    Sprite frame = healthBarTrack.sprite;
                    healthBarBorderHeight = frame.border.y / frame.pixelsPerUnit;
                    healthBarCamera = Camera.main;
                }
                hullSorting = hull.GetComponentInParent<SortingGroup>();
                if (hullSorting != null && healthBarTransform.IsChildOf(hullSorting.transform))
                    hullSorting = null;
                SyncHealthBarScale();
                SyncHealthBarSorting();
            }

            if (healthFill != null)
                healthFillBaseLocalPosition = healthFill.transform.localPosition;
        }

        private void SyncHealthBarScale()
        {
            Transform parent = healthBarTransform.parent;
            Quaternion rotation = healthBarTransform.localRotation;
            float widthScale = parent != null ? parent.TransformVector(rotation * Vector3.right).magnitude : 1f;
            float heightScale = parent != null ? parent.TransformVector(rotation * Vector3.up).magnitude : 1f;
            if (widthScale <= 0.0001f || heightScale <= 0.0001f) return;

            Vector3 scale = healthBarTransform.localScale;
            Vector3 target = new Vector3(1f / widthScale, 1f / heightScale, scale.z);
            if (healthBarBorderHeight > 0f && healthBarBaseHeight > healthBarBorderHeight * 2f && healthFill != null)
                SnapHealthBarHeight(parent, rotation, ref target);
            if (scale != target)
                healthBarTransform.localScale = target;
        }

        private void SnapHealthBarHeight(Transform parent, Quaternion rotation, ref Vector3 scale)
        {
            var camera = healthBarCamera;
            float frameHeight = healthBarBaseHeight;
            float fillHeight = barHeight;
            Vector3 localPosition = healthBarBaseLocalPosition;
            if (camera != null && camera.orthographic && camera.scaledPixelHeight > 0)
            {
                Vector3 up = rotation * Vector3.up;
                if (parent != null) up = parent.TransformVector(up);
                if (Mathf.Abs(Vector3.Dot(up.normalized, camera.transform.up)) >= 0.9999f)
                {
                    float viewHeight = camera.scaledPixelHeight;
                    float pixelsPerUnit = viewHeight / (2f * camera.orthographicSize);
                    int borderPixels = Mathf.Max(1, Mathf.RoundToInt(healthBarBorderHeight * pixelsPerUnit));
                    int framePixels = Mathf.Max(2 * borderPixels + 1, Mathf.RoundToInt(frameHeight * pixelsPerUnit));
                    float borderScale = borderPixels / (healthBarBorderHeight * pixelsPerUnit);
                    scale.y *= borderScale;
                    frameHeight = framePixels / (pixelsPerUnit * borderScale);
                    fillHeight = frameHeight - 2f * healthBarBorderHeight;

                    Vector3 anchor = parent != null ? parent.TransformPoint(localPosition) : localPosition;
                    float viewportOrigin = camera.rect.y * viewHeight / camera.rect.height;
                    float center = camera.WorldToViewportPoint(anchor).y * viewHeight + viewportOrigin;
                    float halfHeight = framePixels * 0.5f;
                    float delta = Mathf.Round(center - halfHeight) + halfHeight - center;
                    Vector3 offset = camera.transform.up * (delta / pixelsPerUnit);
                    localPosition += parent != null ? parent.InverseTransformVector(offset) : offset;
                }
            }

            if (healthBarTransform.localPosition != localPosition)
                healthBarTransform.localPosition = localPosition;
            if (!Mathf.Approximately(healthBarTrack.size.y, frameHeight))
                healthBarTrack.size = new Vector2(healthBarTrack.size.x, frameHeight);
            renderedFillHeight = fillHeight;
            if (!Mathf.Approximately(healthFill.size.y, fillHeight))
                healthFill.size = new Vector2(healthFill.size.x, fillHeight);
        }

        private void SyncHealthBarSorting()
        {
            if (hull == null) return;

            bool useHullGroup = hullSorting != null && hullSorting.isActiveAndEnabled;
            int layer = useHullGroup ? hullSorting.sortingLayerID : hull.sortingLayerID;
            int order = useHullGroup ? hullSorting.sortingOrder : hull.sortingOrder;
            if (healthBarSorting.sortingLayerID != layer)
                healthBarSorting.sortingLayerID = layer;
            if (healthBarSorting.sortingOrder != order)
                healthBarSorting.sortingOrder = order;
        }
        private void OnEnable()
        {
            if (health == null || hull == null) return;
            Bus<BattleStartEvent>.OnEvent += HandleBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent += HandleBattleEnded;
            previousHealth = health.CurrentHealth;
            health.OnHealthChanged += OnHealthChanged;
            RefreshBar(health.CurrentHealth, health.MaxHealth, false);
        }
        private void OnDisable()
        {
            RestorePressure();
            Bus<BattleStartEvent>.OnEvent -= HandleBattleStarted;
            Bus<StageBattleEndedEvent>.OnEvent -= HandleBattleEnded;
            if (health != null) health.OnHealthChanged -= OnHealthChanged;
            if (hitRoutine != null) StopCoroutine(hitRoutine);
            if (healthBarRoutine != null) StopCoroutine(healthBarRoutine);
            hitRoutine = null;
            healthBarRoutine = null;
            if (hull != null) hull.color = hullColor;
        }
        private void HandleBattleStarted(BattleStartEvent evt)
        {
            isBattleActive = true;
            RefreshBar(health.CurrentHealth, health.MaxHealth, false);
        }
        private void HandleBattleEnded(StageBattleEndedEvent evt)
        {
            isBattleActive = false;
            RefreshBar(health.CurrentHealth, health.MaxHealth, false);
        }
        private void OnHealthChanged(float current, float maximum)
        {
            RefreshBar(current, maximum, true);
            if (current < previousHealth && isActiveAndEnabled)
            {
                if (hitRoutine != null) StopCoroutine(hitRoutine);
                hitRoutine = StartCoroutine(Hit());
            }
            else if (current >= maximum && hull != null)
            {
                if (hitRoutine != null) StopCoroutine(hitRoutine);
                hitRoutine = null;
                hull.color = hullColor;
            }
            previousHealth = current;
        }
        private void RefreshBar(float current, float maximum, bool shouldAnimate)
        {
            float targetRatio = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;

            if (healthBar != null)
                healthBar.SetActive(showHealthBar && current > 0f && (isBattleActive || alwaysShowHealth || targetRatio < 1f));

            if (healthBarRoutine != null)
            {
                StopCoroutine(healthBarRoutine);
                healthBarRoutine = null;
            }

            if (!shouldAnimate || targetRatio >= displayedHealthRatio)
            {
                SetHealthFillRatio(targetRatio);
                return;
            }

            healthBarRoutine = StartCoroutine(DrainHealthBar(targetRatio));
        }

        private IEnumerator DrainHealthBar(float targetRatio)
        {
            float startRatio = displayedHealthRatio;
            float elapsed = 0f;

            while (elapsed < healthDrainSeconds)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / healthDrainSeconds);
                SetHealthFillRatio(Mathf.Lerp(startRatio, targetRatio, progress));
                yield return null;
            }

            SetHealthFillRatio(targetRatio);
            healthBarRoutine = null;
        }

        private void SetHealthFillRatio(float ratio)
        {
            displayedHealthRatio = ratio;

            if (healthFill == null)
                return;

            float currentWidth = barWidth * Mathf.Max(.001f, ratio);
            healthFill.size = new Vector2(currentWidth, renderedFillHeight);
            healthFill.transform.localPosition = new Vector3(
                healthFillBaseLocalPosition.x - (barWidth - currentWidth) * .5f,
                healthFillBaseLocalPosition.y,
                healthFillBaseLocalPosition.z);
            healthFill.color = ratio <= dangerThreshold ? dangerColor :
                ratio <= warningThreshold ? warningColor : healthyColor;
        }
        private IEnumerator Hit()
        {
            float elapsed = 0f;
            while (elapsed < hitSeconds)
            {
                elapsed += Time.deltaTime;
                hull.color = Color.Lerp(hitColor, hullColor, Mathf.Clamp01(elapsed / hitSeconds));
                yield return null;
            }
            hull.color = hullColor;
            hitRoutine = null;
        }
    }
}
