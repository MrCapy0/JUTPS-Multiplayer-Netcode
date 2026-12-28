using UnityEngine;
using UnityEngine.Events;

namespace JUTPS.JUInputSystem
{
    [AddComponentMenu("JU TPS/Inputs/JU Extra Action Events")]
    public class JUExtraActionEvents : MonoBehaviour
    {
        [System.Serializable]
        public class ExtraActionEvent
        {
            // Same name used in the Extra Actions list of the input asset.
            public string ActionName;

            public UnityEvent OnButtonDown;
            public UnityEvent OnButtonPressing;
            public UnityEvent OnButtonUp;
        }

        public JUPlayerCharacterInputAsset Inputs;
        public ExtraActionEvent[] Events;

        private void Start()
        {
            if (Inputs) Inputs.SetActiveInputs(true);
        }

        private void Update()
        {
            if (!Inputs) return;

            InvokeEvents();
        }

        private void InvokeEvents()
        {
            foreach (ExtraActionEvent actionEvent in Events)
            {
                if (Inputs.IsExtraActionTriggered(actionEvent.ActionName))
                {
                    actionEvent.OnButtonDown.Invoke();
                }

                if (Inputs.IsExtraActionPressed(actionEvent.ActionName))
                {
                    actionEvent.OnButtonPressing.Invoke();
                }

                if (Inputs.IsExtraActionReleased(actionEvent.ActionName))
                {
                    actionEvent.OnButtonUp.Invoke();
                }
            }
        }
    }
}
