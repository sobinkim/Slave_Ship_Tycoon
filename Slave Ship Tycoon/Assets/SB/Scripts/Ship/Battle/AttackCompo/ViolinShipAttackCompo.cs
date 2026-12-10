using System.Collections.Generic;
using SB.Core;
using SB.Scripts.Fleet;
using SB.Scripts.Projectiles;
using UnityEngine;

namespace SB.Scripts.AttackCompo
{
    public sealed class ViolinShipAttackCompo : Base_ShipAttackCompo
    {
        [SerializeField] private Transform bow;
        [SerializeField] private Transform noteOrigin;
        [SerializeField] private SpriteRenderer hull;
        [SerializeField] private Sprite[] notes;
        [SerializeField] private Sprite quarterRest;
        [SerializeField] private Sprite sharp;
        [SerializeField] private bool useClassicNoteEffect;
        [SerializeField] private Material pixelMaterial;
        [SerializeField] private Color musicColor = new(1f, .78f, .38f);
        [SerializeField, Min(1f)] private float attackSpeedMultiplier = 1.35f;
        [SerializeField, Range(0f, 1f)] private float encoreBuffStrength = .70f;
        [SerializeField, Min(.1f)] private float buffDuration = 5f;
        [SerializeField, Min(.1f)] private float noteSeconds = 1.02f;
        [SerializeField, Min(.01f)] private float bowStroke = .17f;

        [SerializeField, Min(.01f)] private float finishFadeSeconds = ViolinPerformanceFade.DefaultDuration;

        // Keep the normalized release aligned with AttackStart in ViolinShip_Attack.
        private const float ChargeSeconds = 4.4f;
        private const float ReleaseProgress = ChargeSeconds / 5f;
        private static readonly int Attack = UnityEngine.Animator.StringToHash("Attack");
        private static readonly int InstrumentSway = Shader.PropertyToID("_InstrumentSway");
        private static readonly (float Beat, float Pitch)[] Score =
        {
            (.38f, .5f), (.425f, 2.6f), (.47f, 1.3f), (.55f, 3.4f),
            (.595f, .8f), (.64f, 2f), (.72f, 3.3f), (.765f, 1.3f),
            (.81f, 2.8f), (.89f, .7f), (.935f, 3.4f)
        };
        private readonly List<Flight> flights = new();
        private readonly SpriteRenderer[] charge = new SpriteRenderer[Score.Length];
        private readonly Vector3[] launches = new Vector3[Score.Length];
        private readonly bool[] launched = new bool[Score.Length];
        private SpriteRenderer clef;
        private BattleSpawnData battle;
        private OrchestraShip orchestra;
        private ViolinMusicPixels pixels;
        private ViolinMusicPixels cloudPixels;
        private MaterialPropertyBlock hullProperties;
        private Vector3 bowRest;
        private Quaternion bowAngle;
        private bool playing, released;

        private sealed class Flight
        {
            public Ship Target;
            public int Generation;
            public Vector3 Start;
            public float Elapsed;
            public float Arc;
            public bool Extended;
            public SpriteRenderer[] Notes;
        }

        public override bool TicksCooldownWithoutTarget => true;
        public float AttackSpeedMultiplier => attackSpeedMultiplier;
        public float BuffDuration => buffDuration;
        public override bool FinishesAnimationWithoutTarget => playing;
        protected override bool ShouldRefreshTargetAtFire => false;
        public override bool EnsureTarget()
        {
            if (playing || base.EnsureTarget()) return true;
            if (!IsBattleRunning || orchestra == null || !orchestra.HasOrchestraSynergy) return false;
            foreach (Ship ally in battle.EscortShips)
                if (TargetSelector.IsValidExtendedAllySupportTarget(ally)) return true;
            return false;
        }

        public override void Initialize(Entity entity)
        {
            base.Initialize(entity);
            entity.TryGetComponent(out orchestra);
        }

        protected override void OnBattleStarted(BattleSpawnData data) => battle = data;

        protected override void OnAttackEnter()
        {
            if (bow == null || noteOrigin == null || hull == null || notes.Length == 0 ||
                pixelMaterial == null) return;
            playing = true;
            released = false;
            bowRest = bow.localPosition;
            bowAngle = bow.localRotation;
            pixels ??= new ViolinMusicPixels(transform, pixelMaterial);
            cloudPixels ??= new ViolinMusicPixels(transform, pixelMaterial, sortingOrder: 12);
            hullProperties ??= new MaterialPropertyBlock();
            System.Array.Clear(launched, 0, launched.Length);
            for (int i = 0; i < charge.Length; i++) charge[i] ??= MakeScoreMark(i);
            clef ??= MakeNote(2);
        }

        private SpriteRenderer MakeNote(int index)
        {
            var go = new GameObject("Violin music note");
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            var view = go.AddComponent<SpriteRenderer>();
            view.sprite = notes[index % notes.Length];
            view.sortingLayerName = "Projectile";
            view.sortingOrder = 15;
            view.enabled = false;
            return view;
        }

        private SpriteRenderer MakeScoreMark(int index)
        {
            var view = MakeNote(index % 2);
            if ((index == 3 || index == 8) && quarterRest != null) view.sprite = quarterRest;
            if ((index == 5 || index == 9) && sharp != null) view.sprite = sharp;
            return view;
        }
        private void LateUpdate()
        {
            if (!IsBattleRunning || OwnerShip == null || OwnerShip.IsDead)
            {
                if (playing || flights.Count > 0)
                    ResetPresentation();
                return;
            }
            if (pixels == null) return;
            if (!playing && flights.Count == 0)
            {
                if (pixels.HasVisiblePixels) pixels.Clear();
                if (cloudPixels.HasVisiblePixels) cloudPixels.Clear();
                return;
            }

            pixels.Begin();
            cloudPixels.Begin();
            if (playing)
            {
                var animator = Animator?.RuntimeAnimator;
                if (animator != null)
                {
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    if (state.shortNameHash == Attack)
                        PresentPerformance(state.normalizedTime);
                }
            }

            AdvanceFlights();
            cloudPixels.End();
            pixels.End();
        }

        private void PresentPerformance(float normalizedTime)
        {
            float progress = Mathf.Clamp01(normalizedTime / ReleaseProgress);
            float phrase = 2f * Mathf.PI * (progress * 5.5f + progress * progress * 2.2f);
            float beat = .5f + .5f * Mathf.Cos(phrase * 2f);
            float envelope = Mathf.SmoothStep(.36f, 1f, Mathf.InverseLerp(0f, .19f, progress));
            if (released)
            {
                float finish = Mathf.InverseLerp(ReleaseProgress, 1f, normalizedTime);
                float flourish = Mathf.Cos(finish * Mathf.PI * 1.4f) * (1f - finish);
                PoseInstrument(.95f * flourish, flourish, -17f * (1f - finish));
                return;
            }

            float stroke = Mathf.Sin(phrase) * envelope;
            float instrument = Mathf.Sin(phrase - .7f) * envelope;
            PoseInstrument(instrument, stroke, Mathf.Cos(phrase) * (3.5f + progress * 5f));
            if (useClassicNoteEffect)
            {
                DrawClassicCharge(progress, beat);
                return;
            }
            DrawCharge(progress, beat);
        }

        private void DrawClassicCharge(float progress, float beat)
        {
            Vector3 center = ChargeCenter(progress);
            float growth = Mathf.SmoothStep(0f, 1f, progress);
            float time = progress * ChargeSeconds;
            float size = Mathf.Lerp(.12f, .44f, growth) * (1f + beat * .08f);
            float alpha = Mathf.InverseLerp(0f, .15f, progress);
            Show(clef, center, size, alpha, Mathf.Sin(time * 4f) * 7f);
            pixels.ClassicNoteGlow(center, time, size, alpha, 0f);
            for (int i = 0; i < 5; i++)
            {
                float angle = time * (2.5f + growth * 1.2f) + i * Mathf.PI * .4f;
                float radius = size * (.74f + .12f * Mathf.Sin(angle * 2f));
                Vector3 offset = new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * .67f);
                Show(charge[i], center + offset, size * (.27f + i % 3 * .06f), alpha * .85f,
                    Mathf.Sin(angle) * 14f);
            }
        }

        private void PoseInstrument(float instrument, float stroke, float angle)
        {
            hull.GetPropertyBlock(hullProperties);
            hullProperties.SetFloat(InstrumentSway, instrument);
            hull.SetPropertyBlock(hullProperties);
            bow.localRotation = bowAngle * Quaternion.Euler(0f, 0f, angle);
            bow.localPosition = bowRest + bow.localRotation * Vector3.right * (stroke * bowStroke) +
                new Vector3(instrument * .026f, Mathf.Abs(stroke) * .008f);
        }

        private Vector3 ChargeCenter(float progress) =>
            hull.transform.position + Vector3.up * Mathf.Lerp(.54f, .68f, progress) +
                Vector3.right * (.24f + .12f * progress);

        private void DrawCharge(float progress, float beat)
        {
            float growth = Mathf.SmoothStep(0f, 1f, progress);
            float time = progress * ChargeSeconds;
            float pop = 0f;
            for (int i = 0; i < Score.Length; i++)
            {
                float age = (progress - Score[i].Beat) * ChargeSeconds;
                if (age < 0f || age >= .23f) continue;
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .048f, age));
                float settle = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.048f, .23f, age));
                pop = Mathf.Max(pop, lift * settle);
            }
            float staffScale = 1f + pop * Mathf.Lerp(.04f, .21f, growth);
            Vector3 center = ChargeCenter(progress);
            cloudPixels.DrawStaffBackdrop(center, growth, time, progress, beat, staffScale);
            pixels.Crescendo(noteOrigin.position, center, time, progress, beat, staffScale);
            float clefAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.10f, .31f, progress));
            Vector3 clefPoint = ViolinMusicPixels.StaffPoint(center, 2f, .063f, time, staffScale) + Vector3.up * .024f;
            Show(clef, clefPoint, Mathf.Lerp(.13f, .195f, growth) * staffScale, clefAlpha, -5f);
            for (int i = 0; i < charge.Length; i++)
            {
                float dock = Score[i].Beat;
                const float flightDuration = .072f;
                float dockTime = Mathf.InverseLerp(dock - flightDuration, dock, progress);
                if (dockTime <= 0f)
                {
                    charge[i].enabled = false;
                    continue;
                }
                if (!launched[i])
                {
                    launches[i] = Vector3.Lerp(noteOrigin.position, bow.position, .30f);
                    launched[i] = true;
                }
                float settle = dockTime * (2f - dockTime);
                float landed = progress - dock;
                float snap = Mathf.Sin(Mathf.PI * Mathf.Clamp01(landed / .027f)) * .23f;
                float size = ScoreSize(i) * (Mathf.Lerp(.65f, 1f, settle) + snap) * staffScale;
                Vector3 spot = ViolinMusicPixels.StaffPoint(center, Score[i].Pitch, ScoreU(i), time, staffScale) +
                    Vector3.up * (size * .39f);
                Vector3 point = FlightToScore(launches[i], spot, settle, i);
                if (dockTime < 1f)
                {
                    float past = Mathf.Max(0f, dockTime - .29f);
                    Vector3 tail = FlightToScore(launches[i], spot, past * (2f - past), i);
                    pixels.NoteWake(point, point - tail, size * .68f, Mathf.Sin(dockTime * Mathf.PI) * .65f);
                }
                if (dockTime >= 1f)
                    pixels.NoteLanded(center, Score[i].Pitch, ScoreU(i), time, landed * ChargeSeconds, staffScale);
                Show(charge[i], point, size, Mathf.InverseLerp(0f, .18f, dockTime),
                    Mathf.Lerp(i % 2 == 0 ? -17f : 17f, 0f, settle));
            }
        }

        private static Vector3 FlightToScore(Vector3 from, Vector3 to, float t, int index) =>
            Vector3.Lerp(from, to, t) + new Vector3(Mathf.Sin(Mathf.PI * t) * (index % 2 == 0 ? -.18f : .16f),
                Mathf.Sin(Mathf.PI * t) * .13f);

        private static float ScoreSize(int index) =>
            index == Score.Length - 1 ? .17f : .102f + index % 3 * .016f;

        private static float ScoreU(int index) => .18f + index * (.78f / (Score.Length - 1));

        private void AdvanceFlights()
        {
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                Flight flight = flights[i];
                if (flight.Target != null && flight.Target.SpawnGeneration == flight.Generation &&
                    (flight.Extended ? TargetSelector.IsValidExtendedAllySupportTarget(flight.Target) :
                        TargetSelector.IsValidTarget(flight.Target)))
                {
                    flight.Elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(flight.Elapsed / noteSeconds);
                    Vector3 end = ClarinetSoundWave.HitPoint(flight.Target);
                    if (t < 1f)
                    {
                        float intensity = Mathf.Lerp(1f / flights.Count, 1f, Mathf.InverseLerp(.08f, .39f, t));
                        if (useClassicNoteEffect)
                        {
                            DrawClassicFlight(flight, end, t, intensity);
                            continue;
                        }
                        pixels.SendStaff(flight.Start, end, t, flight.Arc, ChargeSeconds, intensity);
                        for (int n = 0; n < flight.Notes.Length; n++)
                        {
                            float pitch = n == 0 ? 2f : Score[n - 1].Pitch;
                            float u = n == 0 ? .063f : ScoreU(n - 1);
                            float size = n == 0 ? .195f : ScoreSize(n - 1);
                            float forward = Mathf.SmoothStep(0f, .24f, Mathf.InverseLerp(.13f, .87f, t));
                            Vector3 point = ViolinMusicPixels.TravellingStaffPoint(
                                flight.Start, end, pitch, Mathf.Lerp(u, 1f, forward), t, flight.Arc, ChargeSeconds);
                            float fade = (1f - Mathf.InverseLerp(n == 0 ? .24f : .72f, 1f, t)) * intensity;
                            Show(flight.Notes[n], point + Vector3.up * (size * .39f * fade),
                                size * Mathf.Lerp(1f, .80f, t), fade, Mathf.Sin(t * 7f + n) * 14f * t);
                        }
                        continue;
                    }

                    float multiplier = flight.Extended ? Mathf.Lerp(1f, attackSpeedMultiplier, encoreBuffStrength) :
                        attackSpeedMultiplier;
                    ViolinTempoBuff.Apply(flight.Target, notes, pixelMaterial, musicColor, multiplier, buffDuration,
                        flight.Extended);
                }
                RemoveFlight(i);
            }
        }

        private void DrawClassicFlight(Flight flight, Vector3 end, float progress, float intensity)
        {
            float burst = Mathf.Clamp01(progress / .28f);
            if (burst < 1f)
                pixels.ClassicNoteGlow(flight.Start, 0f, .44f, 1f / flights.Count, burst);
            for (int i = 0; i < flight.Notes.Length; i++)
            {
                float phase = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(i * .045f, 1f, progress));
                float spread = Mathf.Sin(phase * Mathf.PI);
                Vector3 point = Vector3.Lerp(flight.Start, end, phase) +
                    Vector3.up * (spread * (flight.Arc + (i - 1) * .11f));
                float size = (i == 0 ? .24f : .15f) * Mathf.Lerp(.78f, 1f, spread);
                float alpha = intensity * (1f - Mathf.InverseLerp(.87f, 1f, progress));
                pixels.NoteWake(point, end - point, size, alpha * .6f);
                Show(flight.Notes[i], point, size, alpha, Mathf.Sin(phase * Mathf.PI) * (i - 1) * 18f);
            }
        }

        private void Show(SpriteRenderer view, Vector3 point, float width, float alpha, float angle)
        {
            view.enabled = alpha > .01f;
            view.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, 0f, angle));
            view.transform.localScale = Vector3.one * (width / view.sprite.bounds.size.x);
            Color tint = Color.Lerp(musicColor, new Color(1f, .98f, .84f), .68f);
            tint.a = alpha;
            view.color = tint;
        }

        protected override void Fire()
        {
            if (!playing || released || !IsBattleRunning) return;
            released = true;
            Vector3 score = ChargeCenter(1f);
            HideCharge();
            int voice = 0;
            bool encore = orchestra != null && orchestra.FinishPhrase();
            foreach (Ship ally in battle.EscortShips) Send(ally, score, ref voice, encore);
        }

        private void Send(Ship ally, Vector3 score, ref int voice, bool encore)
        {
            bool extended = encore && TargetSelector.IsValidExtendedAllySupportTarget(ally);
            if (!extended && !TargetSelector.IsValidTarget(ally)) return;
            Vector3 end = ClarinetSoundWave.HitPoint(ally);
            var travellingNotes = new SpriteRenderer[useClassicNoteEffect ? 3 : charge.Length + 1];
            travellingNotes[0] = MakeNote(2);
            for (int i = 1; i < travellingNotes.Length; i++)
                travellingNotes[i] = MakeScoreMark(i - 1);
            flights.Add(new Flight
            {
                Target = ally,
                Extended = extended,
                Generation = ally.SpawnGeneration,
                Start = score,
                Arc = Mathf.Clamp(.12f + Vector3.Distance(score, end) * .10f + voice * .055f, .18f, .48f),
                Notes = travellingNotes
            });
            voice++;
        }

        private void RemoveFlight(int index)
        {
            Flight flight = flights[index];
            foreach (var note in flight.Notes)
            {
                if (note == null) continue;
                note.enabled = false;
                Destroy(note.gameObject);
            }
            flights.RemoveAt(index);
        }

        protected override void OnAttackExit()
        {
            StopPlaying();
            base.OnAttackExit();
        }

        public override void ResetAttackState()
        {
            if (isActiveAndEnabled)
                FadePerformance();
            ResetPresentation();
            battle = default;
            base.ResetAttackState();
        }

        protected override void OnDisable()
        {
            ResetPresentation();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            cloudPixels?.Dispose();
            pixels?.Dispose();
            base.OnDestroy();
        }

        private void HideCharge()
        {
            foreach (var note in charge) if (note != null) note.enabled = false;
            if (clef != null) clef.enabled = false;
        }

        private void StopPlaying()
        {
            if (playing)
            {
                if (bow != null)
                {
                    bow.localPosition = bowRest;
                    bow.localRotation = bowAngle;
                }
                if (hull != null)
                {
                    hull.GetPropertyBlock(hullProperties);
                    hullProperties.SetFloat(InstrumentSway, 0f);
                    hull.SetPropertyBlock(hullProperties);
                }
            }
            playing = false;
            HideCharge();
        }

        private void FadePerformance()
        {
            ViolinPerformanceFade fade = null;
            ViolinPerformanceFade.TakePixels(ref fade, ref pixels, finishFadeSeconds);
            ViolinPerformanceFade.TakePixels(ref fade, ref cloudPixels, finishFadeSeconds);
            // Both layers are recreated together when the next performance starts.
            if (pixels == null || cloudPixels == null)
            {
                pixels?.Dispose();
                cloudPixels?.Dispose();
                pixels = cloudPixels = null;
            }

            ViolinPerformanceFade.TakeNote(ref fade, ref clef, finishFadeSeconds);
            for (int i = 0; i < charge.Length; i++)
                ViolinPerformanceFade.TakeNote(ref fade, ref charge[i], finishFadeSeconds);
            foreach (var flight in flights)
                for (int i = 0; i < flight.Notes.Length; i++)
                    ViolinPerformanceFade.TakeNote(ref fade, ref flight.Notes[i], finishFadeSeconds);
        }

        private void ResetPresentation()
        {
            StopPlaying();
            HideCharge();
            for (int i = flights.Count - 1; i >= 0; i--) RemoveFlight(i);
            pixels?.Clear();
            cloudPixels?.Clear();
        }
    }
}
