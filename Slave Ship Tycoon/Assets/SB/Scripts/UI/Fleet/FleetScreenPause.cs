using SB.Scripts.Visual;
using UnityEngine;

namespace SB.Scripts.UI.Fleet
{
    public sealed class FleetScreenPause : MonoBehaviour
    {
        [SerializeField] private PannelManager panelManager;
        private void OnEnable() => BattleTimePause.Pause(this);

        private void OnDisable() => BattleTimePause.Resume(this);

        public void Close()
        {
            if (panelManager != null) panelManager.CloseFleet();
            else gameObject.SetActive(false);
        }
    }
}
