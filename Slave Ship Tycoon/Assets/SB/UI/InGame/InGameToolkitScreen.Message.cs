using System.Collections;
using System.Collections.Generic;
using SB.Core.EventBus;
using SB.Scripts.Commander;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.InGame
{
    public sealed partial class InGameToolkitScreen
    {
        [Header("Flying messages")]
        [SerializeField, Min(1f)] private float messageFlightSpeed = 445f;
        [SerializeField, Min(0f)] private float messageFlightGap = 72f;
        [SerializeField, Min(0.1f)] private float messageWingbeatSeconds = 0.60f;
        [SerializeField, Range(0f, 10f)] private float messageBoardSwayDegrees = 2f;
        [SerializeField, Range(0f, 20f)] private float messageBoardDepthDegrees = 12f;

        private const float WingRecoveryShare = 0.63f;
        private const float BoardSwingStiffness = 144f;
        private const float BoardSwingDamping = 16f;
        private const float BlinkPeriodSeconds = 1.65f;
        private const float BlinkClosedSeconds = 0.11f;
        private const float FirstBlinkSeconds = 1.05f;
        private const int BirdVariantCount = 3;
        private const int WingFrameCount = 9;
        private const float BirdFrameWidth = 144f;
        private const float BirdFrameHeight = 108f;

        private readonly Queue<string> pendingMessages = new Queue<string>();
        private readonly List<MessageCourier> messageCouriers = new List<MessageCourier>();
        private readonly System.Random birdRandom = new System.Random();
        private VisualElement messageOverlay;
        private CommanderSkillFocusPresentation messageSkillFocus;
        private Coroutine messageRoutine;
        private int lastBirdVariant = -1;

        private sealed class MessageCourier
        {
            public VisualElement Rig;
            public VisualElement Bird;
            public VisualElement Payload;
            public float Age;
            public int WingFrame = -1;
            public float BoardAngle;
            public float BoardAngularVelocity;
        }

        private void BindMessage()
        {
            messageOverlay = root.Q("inGameMessage");
            if (messageOverlay != null)
            {
                messageSkillFocus = FindFirstObjectByType<CommanderSkillFocusPresentation>();
                if (messageSkillFocus != null)
                    messageSkillFocus.PresentationChanged += RefreshMessageVisibility;
                SetMessageOccluded(recruitmentScreen.IsResultOpen);
                Bus<InGameMessageRequestedEvent>.OnEvent += OnMessageRequested;
            }
        }

        private bool IsMessageBlackoutActive => messageSkillFocus != null && messageSkillFocus.IsPresenting;

        private void RefreshMessageVisibility() => SetMessageOccluded(recruitmentScreen.IsResultOpen);

        private void SetMessageOccluded(bool recruitmentResultOpen)
        {
            if (messageOverlay != null)
                messageOverlay.style.visibility = recruitmentResultOpen || IsMessageBlackoutActive
                    ? Visibility.Hidden
                    : Visibility.Visible;
        }

        private void UnbindMessage()
        {
            Bus<InGameMessageRequestedEvent>.OnEvent -= OnMessageRequested;
            if (messageSkillFocus != null)
                messageSkillFocus.PresentationChanged -= RefreshMessageVisibility;
            messageSkillFocus = null;
            if (messageRoutine != null) StopCoroutine(messageRoutine);
            messageRoutine = null;
            pendingMessages.Clear();
            foreach (MessageCourier courier in messageCouriers)
                courier.Rig.RemoveFromHierarchy();
            messageCouriers.Clear();
            messageOverlay?.AddToClassList("is-idle");
        }

        private void OnMessageRequested(InGameMessageRequestedEvent evt)
        {
            if (string.IsNullOrWhiteSpace(evt.Message)) return;
            pendingMessages.Enqueue(evt.Message);
            if (messageRoutine == null)
                messageRoutine = StartCoroutine(PresentMessages());
        }

        private IEnumerator PresentMessages()
        {
            messageOverlay.RemoveFromClassList("is-idle");
            while (pendingMessages.Count > 0 || messageCouriers.Count > 0)
            {
                if (recruitmentScreen.IsResultOpen || !(messageOverlay.layout.width > 0f))
                {
                    yield return null;
                    continue;
                }

                float flightStep = Time.unscaledDeltaTime;
                for (int i = messageCouriers.Count - 1; i >= 0; i--)
                {
                    MessageCourier courier = messageCouriers[i];
                    float width = courier.Payload.layout.width;
                    if (!(width > 0f)) continue;

                    courier.Age += flightStep;
                    float distance = courier.Age * messageFlightSpeed;
                    float x = distance - width * 0.5f;
                    if (distance >= messageOverlay.layout.width + width)
                    {
                        courier.Rig.RemoveFromHierarchy();
                        messageCouriers.RemoveAt(i);
                        continue;
                    }

                    float wingPhase = Mathf.Repeat(courier.Age / messageWingbeatSeconds + 0.30f, 1f);
                    float stroke = wingPhase < WingRecoveryShare
                        ? wingPhase / WingRecoveryShare * Mathf.PI
                        : Mathf.PI + (wingPhase - WingRecoveryShare) / (1f - WingRecoveryShare) * Mathf.PI;
                    int wingFrame = Mathf.RoundToInt((1f - Mathf.Cos(stroke)) * 0.5f * (WingFrameCount - 1));
                    if (wingFrame != courier.WingFrame)
                    {
                        courier.Bird.style.backgroundPositionX = new BackgroundPosition(
                            BackgroundPositionKeyword.Left, -wingFrame * BirdFrameWidth);
                        courier.WingFrame = wingFrame;
                    }

                    float flightProgress = distance / (messageOverlay.layout.width + width);
                    float y = -14f * Mathf.Sin(flightProgress * Mathf.PI) +
                        3f * Mathf.Sin(stroke + 0.5f);
                    courier.Rig.style.translate = new Translate(x, y, 0f);
                    float pitch = -4.5f * Mathf.Cos(flightProgress * 2f * Mathf.PI) +
                        1.8f * Mathf.Sin(stroke - 0.55f);
                    courier.Bird.style.rotate = new Rotate(Angle.Degrees(pitch));
                    bool blink = courier.Age >= FirstBlinkSeconds &&
                        Mathf.Repeat(courier.Age - FirstBlinkSeconds, BlinkPeriodSeconds) < BlinkClosedSeconds;
                    courier.Bird.EnableInClassList("is-blinking", blink);
                    UpdateBoardSwing(courier, stroke, flightStep);
                    courier.Rig.style.opacity = 1f;
                }

                if (!IsMessageBlackoutActive && pendingMessages.Count > 0 && CanLaunchMessage())
                    LaunchMessage(pendingMessages.Dequeue());
                yield return null;
            }

            messageOverlay.AddToClassList("is-idle");
            messageRoutine = null;
        }

        private void UpdateBoardSwing(MessageCourier courier, float stroke, float flightStep)
        {
            float pull = Mathf.Cos(stroke + 0.65f);
            float drift = Mathf.Sin(courier.Age * 3.1f) * 0.20f;
            float targetAngle = 1.5f + (pull + drift) * messageBoardSwayDegrees;
            float step = Mathf.Min(flightStep, 0.05f);
            float acceleration = (targetAngle - courier.BoardAngle) * BoardSwingStiffness -
                courier.BoardAngularVelocity * BoardSwingDamping;
            courier.BoardAngularVelocity += acceleration * step;
            courier.BoardAngle += courier.BoardAngularVelocity * step;
            courier.Payload.style.rotate = new Rotate(Angle.Degrees(courier.BoardAngle));

            // Project the depth swing as a foreshortened sign and rope around their shared grip point.
            float depth = Mathf.Sin(courier.Age * 3.8f - 0.8f);
            float pitch = messageBoardDepthDegrees * (0.8f + depth);
            float projectedHeight = Mathf.Cos(pitch * Mathf.Deg2Rad);
            float perspectiveWidth = 1f + depth * messageBoardDepthDegrees * 0.0015f;
            courier.Payload.style.scale = new Scale(new Vector3(perspectiveWidth, projectedHeight, 1f));
        }

        private bool CanLaunchMessage()
        {
            if (messageCouriers.Count == 0) return true;
            MessageCourier last = messageCouriers[messageCouriers.Count - 1];
            return last.Age * messageFlightSpeed >= last.Payload.layout.width + messageFlightGap;
        }

        private void LaunchMessage(string message)
        {
            VisualElement rig = CreateMessageElement("messageRig", "in-game-message-rig");
            VisualElement payload = CreateMessageElement("messagePayload", "in-game-message-payload");
            VisualElement rope = CreateMessageElement("messageRope", "in-game-message-rope");
            VisualElement sign = CreateMessageElement("messageSign", "in-game-message-sign");
            VisualElement glow = CreateMessageElement("messageBoardGlow", "in-game-message-board-glow");
            VisualElement board = CreateMessageElement("messageBoard", "in-game-message-board");
            VisualElement bird = CreateMessageElement("messageBird", "in-game-message-bird");
            glow.generateVisualContent += DrawMessageBoardGlow;
            int variant = lastBirdVariant < 0
                ? birdRandom.Next(BirdVariantCount)
                : (lastBirdVariant + birdRandom.Next(1, BirdVariantCount)) % BirdVariantCount;
            lastBirdVariant = variant;
            bird.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top, -variant * BirdFrameHeight);
            bird.EnableInClassList("parrot-blue", variant == 1);
            bird.EnableInClassList("parrot-green", variant == 2);
            var label = new Label(message)
            {
                name = "messageText",
                pickingMode = PickingMode.Ignore,
                enableRichText = false
            };
            label.AddToClassList("in-game-message-text");
            board.Add(label);
            sign.Add(glow);
            sign.Add(board);
            payload.Add(sign);
            payload.Add(rope);
            bird.Add(CreateMessageElement("messageBirdEyelid", "in-game-message-bird-eyelid"));
            rig.Add(payload);
            rig.Add(bird);
            rig.style.opacity = 0f;
            messageOverlay.Add(rig);
            messageCouriers.Add(new MessageCourier { Rig = rig, Bird = bird, Payload = payload });
        }

        private static void DrawMessageBoardGlow(MeshGenerationContext context)
        {
            Rect rect = context.visualElement.contentRect;
            const float reach = 7f;
            if (rect.width <= reach * 2f || rect.height <= reach * 2f) return;

            const int corners = 12;
            MeshWriteData mesh = context.Allocate(corners * 3, corners * 12);
            WriteMessageOutlineRing(mesh, rect, reach + 1f, FruitGlowCoreColor);
            WriteMessageOutlineRing(mesh, rect, reach - 2f,
                new Color32(FruitGlowCoreColor.r, FruitGlowCoreColor.g, FruitGlowCoreColor.b, 220));
            WriteMessageOutlineRing(mesh, rect, 0f,
                new Color32(FruitGlowEdgeColor.r, FruitGlowEdgeColor.g, FruitGlowEdgeColor.b, 0));

            for (int ring = 0; ring < 2; ring++)
            {
                for (int i = 0; i < corners; i++)
                {
                    int inner = ring * corners + i;
                    int next = ring * corners + (i + 1) % corners;
                    mesh.SetNextIndex((ushort)inner);
                    mesh.SetNextIndex((ushort)(inner + corners));
                    mesh.SetNextIndex((ushort)(next + corners));
                    mesh.SetNextIndex((ushort)inner);
                    mesh.SetNextIndex((ushort)(next + corners));
                    mesh.SetNextIndex((ushort)next);
                }
            }
        }

        private static void WriteMessageOutlineRing(MeshWriteData mesh, Rect rect, float inset, Color32 tint)
        {
            // The board texture cuts three pixels from each corner and uses a 2x slice scale.
            const float step = 6f;
            float left = rect.xMin + inset;
            float right = rect.xMax - inset;
            float top = rect.yMin + inset;
            float bottom = rect.yMax - inset;

            WriteVertex(left + step, top);
            WriteVertex(right - step, top);
            WriteVertex(right - step, top + step);
            WriteVertex(right, top + step);
            WriteVertex(right, bottom - step);
            WriteVertex(right - step, bottom - step);
            WriteVertex(right - step, bottom);
            WriteVertex(left + step, bottom);
            WriteVertex(left + step, bottom - step);
            WriteVertex(left, bottom - step);
            WriteVertex(left, top + step);
            WriteVertex(left + step, top + step);

            void WriteVertex(float x, float y)
            {
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = tint });
            }
        }

        private static VisualElement CreateMessageElement(string name, string className)
        {
            var element = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            element.AddToClassList(className);
            return element;
        }

    }
}
