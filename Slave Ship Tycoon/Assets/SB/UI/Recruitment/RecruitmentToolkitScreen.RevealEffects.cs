using SB.Scripts.Fleet;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    public sealed partial class RecruitmentToolkitScreen
    {
        [Header("Arrival impact")]
        [SerializeField, Range(0f, 1f)] private float arrivalFlashStrength = 0.82f;
        [SerializeField, Min(0f)] private float arrivalSlidePixels = 10f;
        [SerializeField, Min(0f)] private float rareArrivalHoldSeconds = 0.1f;
        [SerializeField, Min(0f)] private float promotionImpactPauseSeconds = 0.065f;
        [SerializeField, Min(0f)] private float burstTravelPixels = 88f;
        [Header("Recruitment sound")]
        [SerializeField] private AudioSource revealAudioSource;
        [SerializeField] private AudioClip arrivalSound;
        [SerializeField] private AudioClip chargeTickSound;
        [SerializeField] private AudioClip promotionSound;
        [SerializeField] private AudioClip failureSound;
        [SerializeField, Range(0f, 1f)] private float revealSoundVolume = 0.45f;

        private RewardCard CreateRevealCard(Button rootCard, EscortGachaResult reward)
        {
            var card = new RewardCard
            {
                Root = rootCard,
                Icon = rootCard.Q("shipIcon"),
                Flash = new VisualElement { pickingMode = PickingMode.Ignore },
                Ring = new VisualElement { pickingMode = PickingMode.Ignore },
                Sparks = new VisualElement[12],
                RevealFirstAttempt = reward.PromotionCount > 0 ||
                    (reward.PromotionAttemptCount > 0 && revealRandom.NextDouble() < firstFailureRevealChance),
                RevealSecondAttempt = reward.PromotionCount == 2 ||
                    (reward.PromotionCount == 1 && reward.PromotionAttemptCount > 1 && revealRandom.NextDouble() < secondFailureRevealChance)
            };
            card.Flash.AddToClassList("recruitment-card-flash");
            card.Ring.AddToClassList("recruitment-card-ring");
            rootCard.Add(card.Flash);
            rootCard.Add(card.Ring);
            for (int i = 0; i < card.Sparks.Length; i++)
            {
                var spark = new VisualElement { pickingMode = PickingMode.Ignore };
                spark.AddToClassList("recruitment-pixel-spark");
                spark.style.width = i % 3 == 0 ? 10 : 4;
                spark.style.height = i % 3 == 1 ? 10 : 4;
                rootCard.Add(spark);
                card.Sparks[i] = spark;
            }
            ApplyCardGrade(card, reward.InitialReward);
            return card;
        }

        private void ApplyCardGrade(RewardCard card, EscortShipData ship)
        {
            card.Accent = ship == null ? Color.white : GradeAccent(ship.Grade);
            card.Root.style.unityBackgroundImageTintColor = Color.white;
            card.Root.EnableInClassList("recruitment-card-premium", ship != null && ship.Grade >= EscortShipGrade.Epic);
            SetRingColor(card, card.Accent);
            foreach (VisualElement spark in card.Sparks)
                spark.style.backgroundColor = Color.Lerp(card.Accent, Color.white, 0.35f);
        }

        private static Color GradeAccent(EscortShipGrade grade) => grade switch
        {
            EscortShipGrade.Uncommon => new Color32(158, 186, 148, 255),
            EscortShipGrade.Rare => new Color32(142, 174, 187, 255),
            EscortShipGrade.Epic => new Color32(178, 156, 190, 255),
            EscortShipGrade.Legendary => new Color32(210, 180, 120, 255),
            _ => new Color32(176, 178, 160, 255)
        };

        private static void SetRingColor(RewardCard card, Color color)
        {
            card.Ring.style.borderTopColor = color;
            card.Ring.style.borderBottomColor = color;
            card.Ring.style.borderLeftColor = color;
            card.Ring.style.borderRightColor = color;
        }

        private void ApplyPixelBurst(RewardCard card, float progress, float strength)
        {
            float radius = 24f + Mathf.Sqrt(Mathf.Clamp01(progress)) * burstTravelPixels;
            float x = card.Root.contentRect.width * 0.5f;
            float y = card.Root.contentRect.height * 0.43f;
            for (int i = 0; i < card.Sparks.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / card.Sparks.Length + 0.18f;
                float spread = radius * (i % 2 == 0 ? 1f : 0.75f);
                VisualElement spark = card.Sparks[i];
                spark.style.left = PixelStep(x + Mathf.Cos(angle) * spread);
                spark.style.top = PixelStep(y + Mathf.Sin(angle) * spread * 0.8f);
                spark.style.opacity = Mathf.Clamp01((1f - progress) * strength);
            }
        }

        private static float PixelStep(float value) => Mathf.Round(value * 0.5f) * 2f;

        private void PlayArrivalSound(int index)
        {
            PlayRevealSound(arrivalSound, 0.94f + Mathf.Min(index, 10) * 0.023f, 0.6f);
        }

        private void PlayChargeTick(float progress, bool second)
        {
            PlayRevealSound(chargeTickSound, Mathf.Lerp(0.85f, second ? 1.65f : 1.4f, progress), 0.35f);
        }

        private void PlayPromotionSound(bool second) => PlayRevealSound(promotionSound, second ? 1.15f : 1f, 1f);
        private void PlayFailureSound() => PlayRevealSound(failureSound, 1f, 0.45f);

        private void PlayRevealSound(AudioClip clip, float pitch, float volume)
        {
            if (revealAudioSource == null || clip == null) return;
            revealAudioSource.pitch = pitch;
            revealAudioSource.PlayOneShot(clip, revealSoundVolume * volume);
        }

        private void StopRevealSound()
        {
            if (revealAudioSource != null) revealAudioSource.Stop();
        }
    }
}
