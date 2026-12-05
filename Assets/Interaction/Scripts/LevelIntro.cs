using System;
using System.Collections;
using System.Collections.Generic;
using Outlastaphobia.Acrophobia;
using Outlastaphobia.Megalophobia;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Outlastaphobia.Interaction
{
    [DefaultExecutionOrder(-50)]
    public class LevelIntro : MonoBehaviour
    {
        const int UiLayer = 5;

        public RectTransform panel;
        public Button startButton;
        public RectTransform setupPanel;
        public Button setupButton;
        public RectTransform fallPanel;
        public Button fallButton;
        public Transform leftHand;
        public Transform rightHand;
        [Tooltip("Seconds during which the Start button ignores clicks.")]
        public float ignoreSeconds = 1f;
        public Color backdrop = new Color(0.02f, 0.015f, 0.012f);

        const OVRInput.RawButton LeaveButtons = OVRInput.RawButton.A | OVRInput.RawButton.B
            | OVRInput.RawButton.X | OVRInput.RawButton.Y | OVRInput.RawButton.Start;

        public Func<bool> LeaveClicked = () =>
            OVRInput.GetDown(LeaveButtons, OVRInput.Controller.Touch)
            || OVRInput.GetDown(LeaveButtons, OVRInput.Controller.LTouch)
            || OVRInput.GetDown(LeaveButtons, OVRInput.Controller.RTouch)
            || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame);

        public bool IsOpen { get; private set; }
        public bool Blocking => IsOpen || current != null;
        public RectTransform Current => current;

        readonly List<Behaviour> paused = new List<Behaviour>();
        readonly List<(Transform, int)> layers = new List<(Transform, int)>();
        AcrophobiaLevel acrophobia;
        MegalophobiaLevel megalophobia;
        OVRCameraRig rig;
        Camera[] cameras;
        (int mask, CameraClearFlags flags, Color color)[] saved;
        RectTransform current;
        LevelState lastState;
        bool setupShown;
        float fallAt = float.PositiveInfinity;

        void Awake()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("Megalophobia.Playtest.Running", false))
            {
                gameObject.SetActive(false);
                return;
            }
#endif
            rig = FindAnyObjectByType<OVRCameraRig>();
            acrophobia = FindAnyObjectByType<AcrophobiaLevel>();
            megalophobia = FindAnyObjectByType<MegalophobiaLevel>();
            if (rig == null || (acrophobia == null && megalophobia == null))
            {
                Debug.LogError("[LevelIntro] Needs a level and an OVRCameraRig.", this);
                gameObject.SetActive(false);
                return;
            }
            IsOpen = true;
            if (acrophobia != null) acrophobia.holdStillSeconds = 0f;
            Pause(acrophobia);
            Pause(megalophobia);
            Pause(FindAnyObjectByType<StickLocomotion>());
            AudioListener.pause = true;
            leftHand.SetParent(rig.leftHandAnchor, false);
            rightHand.SetParent(rig.rightHandAnchor, false);
            startButton.interactable = false;
            startButton.onClick.AddListener(Begin);
            if (setupButton != null) setupButton.onClick.AddListener(ContinueSetup);
            if (fallButton != null) fallButton.onClick.AddListener(Close);
        }

        IEnumerator Start()
        {
            HideLevel();
            panel.gameObject.SetActive(false);
            Transform head = rig.centerEyeAnchor;
            for (float t = 0f; t < 1f && head.localPosition == Vector3.zero; t += Time.deltaTime) yield return null;
            yield return null;
            if (!IsOpen) yield break;
            Open(panel);
            yield return new WaitForSeconds(ignoreSeconds);
            startButton.interactable = true;
        }

        void Update()
        {
            if (LeaveClicked()) LeaveLevel();
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.enterKey.wasPressedThisFrame || current == null) return;
            Button button = current.GetComponentInChildren<Button>();
            if (button.interactable) button.onClick.Invoke();
        }

        void LateUpdate()
        {
            if (IsOpen || acrophobia == null || !acrophobia.enabled) return;
            LevelState state = acrophobia.State;
            if (state == LevelState.Calibrating && !setupShown && acrophobia.message.Visible)
            {
                setupShown = true;
                Open(setupPanel);
            }
            if (state == LevelState.Fallen && lastState != LevelState.Fallen) fallAt = Time.time + acrophobia.fallDropSeconds + 0.05f;
            lastState = state;
            if (Time.time >= fallAt)
            {
                fallAt = float.PositiveInfinity;
                Open(fallPanel);
            }
            if (state == LevelState.Won || state == LevelState.Quit)
            {
                fallAt = float.PositiveInfinity;
                if (current != null) Close();
            }
            else if (current == setupPanel && current != null && state != LevelState.Calibrating) Close();
            if (state == LevelState.Calibrating || state == LevelState.Fallen) acrophobia.message.Hide();
        }

        public void Begin()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Close();
            if (acrophobia == null)
            {
                Destroy(leftHand.gameObject);
                Destroy(rightHand.gameObject);
            }
            foreach (Behaviour b in paused) b.enabled = true;
            AudioListener.pause = false;
        }

        public void LeaveLevel()
        {
            if (IsOpen) StartCoroutine(Leave());
            else
            {
                fallAt = float.PositiveInfinity;
                if (current != null) Close();
                if (acrophobia != null) acrophobia.Quit();
                if (megalophobia != null) megalophobia.Quit();
            }
        }

        IEnumerator Leave()
        {
            Begin();
            yield return null;
            LeaveLevel();
        }

        void ContinueSetup()
        {
            Close();
            acrophobia.Begin();
        }

        void Open(RectTransform next)
        {
            if (current != null) Close();
            HideLevel();
            current = next;
            current.gameObject.SetActive(true);
            current.GetComponent<PanelPointer>().Open(rig);
        }

        public void Close()
        {
            if (current != null)
            {
                current.GetComponent<PanelPointer>().Close();
                current.gameObject.SetActive(false);
                current = null;
            }
            RevealLevel();
        }

        void HideLevel()
        {
            if (saved != null) return;
            cameras = rig.GetComponentsInChildren<Camera>(true);
            saved = new (int, CameraClearFlags, Color)[cameras.Length];
            for (int i = 0; i < cameras.Length; i++)
            {
                saved[i] = (cameras[i].cullingMask, cameras[i].clearFlags, cameras[i].backgroundColor);
                cameras[i].cullingMask = 1 << UiLayer;
                cameras[i].clearFlags = CameraClearFlags.SolidColor;
                cameras[i].backgroundColor = backdrop;
            }
            Show(rig.leftHandAnchor);
            Show(rig.rightHandAnchor);
            Show(panel);
            if (acrophobia == null || IsOpen) return;
            Show(setupPanel);
            Show(fallPanel);
            Show(acrophobia.guide.transform);
            if (acrophobia.returnMarker != null) Show(acrophobia.returnMarker.transform);
        }

        void RevealLevel()
        {
            if (saved == null) return;
            for (int i = 0; i < cameras.Length; i++)
            {
                cameras[i].cullingMask = saved[i].mask;
                cameras[i].clearFlags = saved[i].flags;
                cameras[i].backgroundColor = saved[i].color;
            }
            saved = null;
            foreach ((Transform t, int layer) in layers)
                if (t != null) t.gameObject.layer = layer;
            layers.Clear();
        }

        void Pause(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            paused.Add(behaviour);
        }

        void Show(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                layers.Add((t, t.gameObject.layer));
                t.gameObject.layer = UiLayer;
            }
        }

        void OnDestroy()
        {
            if (IsOpen) AudioListener.pause = false;
        }
    }
}
