using UnityEngine;

namespace SailSim.Input
{
    public sealed class XboxSailInput : MonoBehaviour
    {
        [SerializeField] private float rudderInput;
        [SerializeField] private Vector2 cameraOrbitDelta;
        [SerializeField] private float sheetTrimDelta;
        [SerializeField] private float halyardDelta;

        public float RudderInput => rudderInput;
        public Vector2 CameraOrbitDelta => cameraOrbitDelta;
        public float SheetTrimDelta => sheetTrimDelta;
        public float HalyardDelta => halyardDelta;

        private void Update()
        {
            PollAxes();
            PollDiscreteActions();
        }

        private void PollAxes()
        {
            rudderInput = 0f;
            cameraOrbitDelta = Vector2.zero;
            sheetTrimDelta = 0f;
            halyardDelta = 0f;
        }

        private void PollDiscreteActions() { }
    }
}
