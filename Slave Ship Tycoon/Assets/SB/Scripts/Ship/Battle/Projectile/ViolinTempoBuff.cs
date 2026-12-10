using SB.Core.EventBus;
using SB.Scripts.AttackCompo;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    public sealed class ViolinTempoBuff : MonoBehaviour
    {
        private const int NoteCount = 5;
        private const float SpawnInterval = .14f / 1.2f;
        private const float RiseSeconds = .50f / 1.2f;
        private const float TrailAfterglow = .13f;
        private readonly SpriteRenderer[] motes = new SpriteRenderer[NoteCount];
        private Ship ship;
        private int generation;
        private ShipCombatStatCompo stats;
        private float standardExpires;
        private float extendedExpires;
        private float standardMultiplier;
        private float extendedMultiplier;
        private float start;
        private bool active;
        private Color tint;
        private float width, height;
        private ViolinMusicPixels wake;

        internal static void Apply(Ship ship, Sprite[] notes, Material pixelMaterial, Color tint, float multiplier, float seconds,
            bool extended = false)
        {
            Animator animator = ship.GetCompo<SB.Core.EntityAnimator>()?.RuntimeAnimator;
            Transform parent = animator != null ? animator.transform : ship.transform;
            var buff = parent.GetComponentInChildren<ViolinTempoBuff>(true);
            if (buff == null || !buff.active || buff.generation != ship.SpawnGeneration)
            {
                var root = new GameObject("Violin tempo notes");
                root.transform.SetParent(parent, false);
                buff = root.AddComponent<ViolinTempoBuff>();
                buff.Initialize(ship, parent, notes, pixelMaterial, tint);
            }

            if (extended)
            {
                buff.extendedExpires = Time.time + seconds;
                buff.extendedMultiplier = multiplier;
            }
            else
            {
                buff.standardExpires = Time.time + seconds;
                buff.standardMultiplier = multiplier;
            }
            buff.RefreshMultiplier(Time.time);
        }

        private void Initialize(Ship target, Transform parent, Sprite[] notes, Material pixelMaterial, Color color)
        {
            ship = target;
            generation = ship.SpawnGeneration;
            stats = ship.GetCompo<ShipCombatStatCompo>();
            tint = Color.Lerp(color, new Color(1f, .99f, .86f), .64f);
            start = Time.time;
            active = true;
            wake = new ViolinMusicPixels(transform, pixelMaterial);
            Bounds body = parent.TryGetComponent<SpriteRenderer>(out var renderer) ? renderer.localBounds :
                new Bounds(Vector3.zero, Vector3.one);
            width = body.size.x * .79f;
            height = body.size.y * .81f;
            Vector3 anchor = body.center;
            anchor.y = body.min.y + body.size.y * .18f;
            transform.localPosition = anchor;

            for (int i = 0; i < motes.Length; i++)
            {
                var note = new GameObject("Rising note");
                note.transform.SetParent(transform, false);
                motes[i] = note.AddComponent<SpriteRenderer>();
                motes[i].sprite = notes[i % notes.Length];
                motes[i].sortingLayerName = "Projectile";
                motes[i].sortingOrder = 16;
                motes[i].enabled = false;
            }
        }

        private void OnEnable() => Bus<StageBattleEndedEvent>.OnEvent += EndBattle;

        private void OnDisable()
        {
            Bus<StageBattleEndedEvent>.OnEvent -= EndBattle;
            Release();
        }

        private void EndBattle(StageBattleEndedEvent evt)
        {
            if (!active) return;
            ViolinPerformanceFade fade = null;
            ViolinPerformanceFade.TakePixels(ref fade, ref wake, ViolinPerformanceFade.DefaultDuration);
            for (int i = 0; i < motes.Length; i++)
                ViolinPerformanceFade.TakeNote(ref fade, ref motes[i], ViolinPerformanceFade.DefaultDuration);
            Release();
        }

        private void LateUpdate()
        {
            if (!active) return;
            float now = Time.time;
            float expires = Mathf.Max(standardExpires, extendedExpires);
            if (ship == null || ship.IsDead || ship.SpawnGeneration != generation || now >= expires)
            {
                Release();
                return;
            }
            RefreshMultiplier(now);
            Present(now - start, Mathf.InverseLerp(0f, .38f, expires - now));
        }

        private void RefreshMultiplier(float now)
        {
            float standard = now < standardExpires ? standardMultiplier : 1f;
            float extended = now < extendedExpires ? extendedMultiplier : 1f;
            stats?.SetOrchestraAttackSpeedMultiplier(Mathf.Max(standard, extended));
        }

        private void Present(float elapsed, float fade)
        {
            wake.Begin();
            for (int i = 0; i < motes.Length; i++)
            {
                // Stagger individual notes so one can fade while another has already launched.
                float age = elapsed - i * SpawnInterval;
                float cycle = NoteCount * SpawnInterval;
                float cycleAge = Mathf.Repeat(age, cycle);
                float phase = Mathf.Clamp01(cycleAge / RiseSeconds);
                var note = motes[i];
                note.enabled = age >= 0f && cycleAge < RiseSeconds;
                if (age < 0f) continue;

                note.transform.localPosition = NotePosition(i, phase);
                float size = (.147f + (i % 3) * .027f) * Mathf.Lerp(.80f, 1f, Mathf.InverseLerp(0f, .18f, phase));
                note.transform.localScale = Vector3.one * (size / note.sprite.bounds.size.x);
                tint.a = Mathf.InverseLerp(0f, .08f, phase) * (1f - Mathf.InverseLerp(.57f, 1f, phase)) * fade;
                note.color = tint;
                DrawTrail(i, cycleAge, size, fade);
            }
            wake.End();
        }

        private void DrawTrail(int index, float age, float size, float fade)
        {
            float phase = Mathf.Clamp01(age / RiseSeconds);
            float alpha = Mathf.InverseLerp(0f, .11f, phase) *
                (1f - Mathf.InverseLerp(RiseSeconds * .67f, RiseSeconds + TrailAfterglow, age)) * fade;
            Vector3 top = transform.TransformPoint(NotePosition(index, phase) - Vector3.up * (size * .25f));
            Vector3 bottom = transform.TransformPoint(NotePosition(index, Mathf.Max(0f, phase - .48f)));
            bottom.y = Mathf.Min(top.y - size * .36f, bottom.y);
            wake.DrawNoteTrail(top, bottom, transform.TransformVector(Vector3.right * size).magnitude, alpha);
        }

        private Vector3 NotePosition(int index, float phase)
        {
            float offset = (((index * 2) % NoteCount) / (NoteCount - 1f) - .5f) * width;
            float rise = 1f - Mathf.Pow(1f - phase, 1.18f);
            return new Vector3(offset, rise * height * (.94f + index % 3 * .06f));
        }

        private void Release()
        {
            if (!active) return;
            active = false;
            if (ship != null && ship.SpawnGeneration == generation)
                stats?.SetOrchestraAttackSpeedMultiplier(1f);
            foreach (var mote in motes) if (mote != null) mote.enabled = false;
            wake?.Clear();
            Destroy(gameObject);
        }

        private void OnDestroy() => wake?.Dispose();
    }
}
