using UnityEngine;

namespace SailSim.UI
{
    public sealed class SailingHudController : MonoBehaviour
    {
        [SerializeField] private GameObject navigationHudRoot;
        [SerializeField] private GameObject harborLoadoutMenuRoot;
        [SerializeField] private GameObject weatherOverridePanelRoot;

        public void SetNavigationHudVisible(bool visible)
        {
            if (navigationHudRoot != null) navigationHudRoot.SetActive(visible);
        }

        public void ToggleHarborLoadoutMenu()
        {
            if (harborLoadoutMenuRoot != null) harborLoadoutMenuRoot.SetActive(!harborLoadoutMenuRoot.activeSelf);
        }

        public void ToggleWeatherOverridePanel()
        {
            if (weatherOverridePanelRoot != null) weatherOverridePanelRoot.SetActive(!weatherOverridePanelRoot.activeSelf);
        }

        public void UpdateTelemetry(float headingDeg, float speedOverGroundKnots, float speedThroughWaterKnots, float apparentWindAngleDeg, float heelAngleDeg, float depthMeters)
        {
        }
    }
}
