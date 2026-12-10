using UnityEngine;
using SB.Core;

namespace SB.Scripts.Commander
{
    public sealed class FleetIroncladShield : MonoBehaviour
    {
        private static readonly int VisibilityId = Shader.PropertyToID("_Visibility");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int AgeId = Shader.PropertyToID("_Age");
        private static readonly int AssembleId = Shader.PropertyToID("_Assemble");
        private static readonly int BreakId = Shader.PropertyToID("_Break");

        [SerializeField] private SpriteRenderer shieldRenderer;
        [SerializeField] private ParticleSystem motes;
        [SerializeField, Min(0.01f)] private float appearSeconds = 0.32f;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.36f;
        [SerializeField, Min(0.01f)] private float hitFlashSeconds = 0.18f;

        private Ship owner;
        private int generation;
        private SpriteRenderer body;
        private ShipWaterContact waterContact;
        private FleetIroncladSkillData data;
        private MaterialPropertyBlock properties;
        private float age;
        private float hitRemaining;
        private float fadeElapsed;
        private bool closing;
        private bool subscribed;
        private EntityHealth barrierHealth;
        private float diameterScale = 1f;

        internal SpriteRenderer Renderer => shieldRenderer;
        internal float AppearSeconds => appearSeconds;
        internal ParticleSystemRenderer MoteRenderer =>
            motes != null ? motes.GetComponent<ParticleSystemRenderer>() : null;

        internal void Bind(Ship ship, SpriteRenderer bodyRenderer, FleetIroncladSkillData skillData, EntityHealth barrier = null)
        {
            owner = ship;
            generation = ship.SpawnGeneration;
            body = bodyRenderer;
            data = skillData;
            waterContact = ship.GetComponentInChildren<ShipWaterContact>();
            properties = new MaterialPropertyBlock();
            barrierHealth = barrier;
            diameterScale = barrier != null ? 1.30f : 1f;
            if (barrierHealth != null) barrierHealth.BarrierAbsorbed += HandleHit;
            else owner.OnHitEvent.AddListener(HandleHit);
            subscribed = true;
            UpdatePresentation();
            if (motes != null) motes.Play(false);
        }

        private void LateUpdate()
        {
            if (owner == null || body == null || !owner.isActiveAndEnabled || owner.IsDead ||
                owner.SpawnGeneration != generation)
            {
                Destroy(gameObject);
                return;
            }

            age += Time.deltaTime;
            hitRemaining = Mathf.Max(0f, hitRemaining - Time.deltaTime);
            if (closing)
            {
                fadeElapsed += Time.deltaTime;
                if (fadeElapsed >= fadeSeconds)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            UpdatePresentation();
        }

        private void UpdatePresentation()
        {
            Bounds bounds = body.bounds;
            float diameter = bounds.size.x * data.ShieldDiameterRatio * diameterScale;
            float surfaceY = waterContact != null ? waterContact.SurfaceWorldY : bounds.min.y;
            float direction = body.flipX ? -1f : 1f;
            transform.SetPositionAndRotation(new Vector3(
                bounds.center.x + bounds.size.x * data.ShieldForwardOffset * direction,
                surfaceY + diameter * data.ShieldHeightAboveWaterline, bounds.center.z),
                Quaternion.identity);
            float progress = Mathf.Clamp01(age / appearSeconds);
            float scale = 0.9f + 0.1f * progress +
                Mathf.Sin(progress * Mathf.PI) * 0.12f;
            scale *= 1f + hitRemaining / hitFlashSeconds * 0.045f;
            Vector3 parentScale = transform.parent.lossyScale;
            // Preserve the shield proportions on wide ships and scaled prefab roots.
            transform.localScale = new Vector3(diameter * scale / (0.84f * parentScale.x),
                diameter * scale / (0.84f * parentScale.y), 1f);
            float breakProgress = closing ? Mathf.Clamp01(fadeElapsed / fadeSeconds) : 0f;
            float visibility = Mathf.SmoothStep(0f, 1f, progress / 0.18f) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, breakProgress)));
            properties.SetFloat(VisibilityId, visibility);
            properties.SetFloat(HitFlashId, hitRemaining / hitFlashSeconds);
            properties.SetFloat(AgeId, age);
            properties.SetFloat(AssembleId, progress);
            properties.SetFloat(BreakId, breakProgress);
            shieldRenderer.SetPropertyBlock(properties);
        }

        private void HandleHit() => hitRemaining = hitFlashSeconds;

        internal void Close()
        {
            if (closing) return;
            Unsubscribe();
            if (!gameObject.activeInHierarchy)
            {
                Destroy(gameObject);
                return;
            }
            closing = true;
            if (motes != null) motes.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Unsubscribe()
        {
            if (barrierHealth != null) barrierHealth.BarrierAbsorbed -= HandleHit;
            else if (subscribed && owner != null) owner.OnHitEvent.RemoveListener(HandleHit);
            barrierHealth = null;
            subscribed = false;
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (motes != null) motes.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        private void OnDestroy() => Unsubscribe();
    }
}
