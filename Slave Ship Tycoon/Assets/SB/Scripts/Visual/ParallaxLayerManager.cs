using System;
using SB.Core.EventBus;
using UnityEngine;

namespace SB.Scripts
{
    public class ParallaxLayerManager : MonoBehaviour
    {
        [SerializeField, Tooltip("현재 항해 속도와 기준 속도를 제공하는 주간 바다 레이어입니다.")]
        private ParallaxLayer seaTravelLayer;
        private ParallaxLayer[] childRarallaxLayers;

        public float SeaTravelSpeed => seaTravelLayer != null ? seaTravelLayer.CurrentScrollSpeed : 0f;
        public double SeaTravelDistance => seaTravelLayer != null ? seaTravelLayer.TravelDistance : 0d;
        internal float SeaTopY => seaTravelLayer != null ? seaTravelLayer.FirstTileTopY : float.PositiveInfinity;
        public float SeaCruiseSpeed => seaTravelLayer != null ? seaTravelLayer.CruiseScrollSpeed : 0f;

        private void Awake()
        {
            childRarallaxLayers = GetComponentsInChildren<ParallaxLayer>();
        }

        private void OnEnable()
        {
            Bus<StartEncounterSequence>.OnEvent += PlayEncounterSequence;
            Bus<StopEncounterSequence>.OnEvent += StopEncounterSequence;
        }

        private void OnDisable()
        {
            Bus<StartEncounterSequence>.OnEvent -= PlayEncounterSequence;
            Bus<StopEncounterSequence>.OnEvent -= StopEncounterSequence;
        }

        public void SetTravelStrength(float strength)
        {
            foreach (ParallaxLayer layer in childRarallaxLayers)
                if (layer != null) layer.SetTravelStrength(strength);
        }

        public void SetTravelSpeedMultiplier(float multiplier)
        {
            foreach (ParallaxLayer layer in childRarallaxLayers)
                if (layer != null) layer.SetTravelSpeedMultiplier(multiplier);
        }

        private void PlayEncounterSequence(StartEncounterSequence evt)
        {
            foreach (ParallaxLayer rarallaxLayer in childRarallaxLayers)
            {
                rarallaxLayer.StartScroll();
            }
        }

        private void StopEncounterSequence(StopEncounterSequence evt)
        {
            foreach (ParallaxLayer rarallaxLayer in childRarallaxLayers)
            {
                rarallaxLayer.StopScroll();
            }
        }
    }
}
