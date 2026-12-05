using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Outlastaphobia.Interaction
{
    public class ResultScreen : MonoBehaviour
    {
        public TMP_Text title;
        public TMP_Text lead;
        public TMP_Text body;
        public Button continueButton;
        public PanelPointer pointer;

        public bool IsOpen => gameObject.activeSelf;

        public void Show(OVRCameraRig rig)
        {
            string level = LevelResults.Level;
            int number = level == "Acrophobia" ? 1 : 2;
            bool won = LevelResults.Pending == LevelResults.Outcome.Won;
            title.text = won ? $"Level {number} complete" : $"You left {level}";
            lead.text = won ? $"You outlasted {level}" : "Leaving is always okay.";
            body.text = won ? "" : $"{level} will be here when you're ready to try again.";

            gameObject.SetActive(true);
            pointer.Open(rig);
        }

        public void Close()
        {
            LevelResults.Clear();
            pointer.Close();
            gameObject.SetActive(false);
        }

        void Awake() => continueButton.onClick.AddListener(Close);
    }
}
