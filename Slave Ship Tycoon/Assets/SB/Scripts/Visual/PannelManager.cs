using System;
using UnityEngine;

namespace SB.Scripts.Visual
{
    public enum PanelType
    {
        Upgrade,
        Cago,
        Fleet,
        TransportEquipment,
        CommanderSkills
    }
    [Serializable]
    struct PanelInfo
    {
        public PanelType type;
        public PanelView panel;
    }

    public class PannelManager : MonoBehaviour
    {
        [SerializeField] private PanelInfo[] _panelInfo;
        private PanelType currentPanel = PanelType.Upgrade;
        private PanelType panelBeforeFleet = PanelType.Upgrade;

        public event Action<PanelType> PanelChanged;
        public event Action<bool> FleetClosingToUpgradeChanged;
        public PanelType CurrentPanel => currentPanel;
        public bool IsFleetClosingToUpgrade { get; private set; }
        public bool IsFleetOpening { get; private set; }

        public GameObject GetPanelRoot(PanelType type)
        {
            foreach (PanelInfo info in _panelInfo)
                if (info.type == type) return info.panel != null ? info.panel.PanelRoot : null;
            return null;
        }

        public void SetFleetClosingToUpgrade(bool closing)
        {
            if (IsFleetClosingToUpgrade == closing) return;
            IsFleetClosingToUpgrade = closing;
            FleetClosingToUpgradeChanged?.Invoke(closing);
        }

        public void CloseFleet()
        {
            ClickPanelButton(panelBeforeFleet);
        }

        private void Start()
        {
            //초기
            ClickPanelButton(PanelType.Upgrade);

            foreach (PanelInfo panelInfo in _panelInfo)
            {
                panelInfo.panel.OnClicked += () => ClickPanelButton(panelInfo.type);
            }
        }

        public void ClickPanelButton(PanelType type)
        {
            if (currentPanel == PanelType.Fleet)
            {
                if (type == PanelType.Fleet) return;
                if (GetPanelRoot(PanelType.Fleet)?.GetComponent<SB.UI.Fleet.FleetToolkitScreen>() is { CanClose: false }) return;
            }
            IsFleetOpening = type == PanelType.Fleet;
            if (type == PanelType.Fleet && currentPanel != PanelType.Fleet)
                panelBeforeFleet = currentPanel;
            currentPanel = type;
            foreach (PanelInfo panelInfo in _panelInfo)
            {
                if (panelInfo.type == type)
                {
                    panelInfo.panel.PanelActive(true);
                }
                else if (!IsFleetOpening)
                {
                    panelInfo.panel.PanelActive(false);
                }
            }
            PanelChanged?.Invoke(type);
        }
        public void CompleteFleetEntrance()
        {
            if (!IsFleetOpening || currentPanel != PanelType.Fleet) return;
            IsFleetOpening = false;
            foreach (PanelInfo info in _panelInfo)
                if (info.type != PanelType.Fleet) info.panel.PanelActive(false);
            PanelChanged?.Invoke(currentPanel);
        }
    }
}
