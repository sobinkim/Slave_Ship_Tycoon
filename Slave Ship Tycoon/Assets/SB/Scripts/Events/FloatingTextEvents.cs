using SB.Scripts.Visual;
using TMPro;
using UnityEngine;

namespace SB.Core.EventBus
{
    public readonly struct FloatingTextRequestedEvent : IEvent
    {
        public readonly FloatingTextType TextType;
        public readonly int Value;
        public readonly Vector3 WorldPosition;
        public readonly TMP_Text StyleSource;
        public readonly Vector3 StyleWorldHeight;

        public FloatingTextRequestedEvent(FloatingTextType textType, int value, Vector3 worldPosition,
            TMP_Text styleSource = null, Vector3 styleWorldHeight = default)
        {
            TextType = textType;
            Value = value;
            WorldPosition = worldPosition;
            StyleSource = styleSource;
            StyleWorldHeight = styleWorldHeight;
        }
    }
}
