// Outlastaphobia - Megalophobia level: gives the head back to the headset when one is running.

using Outlastaphobia.Acrophobia;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// DesktopWalkRig (reused from the Acrophobia level) decides in Awake whether a headset is present
    /// by checking XRSettings.isDeviceActive. In the Editor, XR (a Link headset or the Meta XR Simulator)
    /// is still starting up at that point, so the desktop rig takes over and switches the OVRCameraRig
    /// off: the headset's movement then never reaches the camera.
    ///
    /// This component, added automatically to scenes with a MegalophobiaLevel, watches for XR and, as
    /// soon as it is running, switches the desktop rig off and the OVRCameraRig back on. It changes
    /// nothing when no XR device is used (plain desktop preview) or on a Quest build (where the desktop
    /// rig never starts).
    /// </summary>
    public class XRHeadsetHandover : MonoBehaviour
    {
        /// <summary>True once the head has been handed to a running XR device.</summary>
        public static bool HandedOver { get; private set; }

        /// <summary>Automated tests set this to keep the desktop rig even if XR is running.</summary>
        public static bool Suppress { get; set; }

        DesktopWalkRig walk;
        OVRCameraRig rig;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddIfNeeded();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AddIfNeeded();
        }

        static void AddIfNeeded()
        {
            HandedOver = false;
            var level = FindAnyObjectByType<MegalophobiaLevel>();
            if (level == null || level.GetComponent<XRHeadsetHandover>() != null) return;
            level.gameObject.AddComponent<XRHeadsetHandover>();
        }

        void Start()
        {
            walk = FindAnyObjectByType<DesktopWalkRig>();
            if (walk != null) rig = walk.GetComponentInChildren<OVRCameraRig>(true);
            Check();
        }

        void Update()
        {
            Check();
        }

        static bool XRRunning()
        {
            if (XRSettings.isDeviceActive) return true;
            XRGeneralSettings settings = XRGeneralSettings.Instance;
            return settings != null && settings.Manager != null && settings.Manager.activeLoader != null;
        }

        void Check()
        {
            if (Suppress || walk == null || !walk.enabled || !XRRunning()) return;

            walk.enabled = false;
            if (rig != null) rig.enabled = true;
            var debug = GetComponent<DesktopMotionDebug>();
            if (debug != null) debug.enabled = false;
            HandedOver = true;
            Debug.Log("[Megalophobia] An XR device is running (headset or Meta XR Simulator): the headset drives the head; the desktop preview is off.");
            enabled = false;
        }
    }
}
