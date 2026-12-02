using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Connects the football player to the Starter Assets XR Origin.</summary>
public class SoccerXRView : MonoBehaviour
{
    private PlayerController player;
    private Camera desktopCamera, xrCamera;
    private ThirdPersonCamera desktopFollow;
    private GameObject rig, managerObject, teleportAreaObject;
    private TeleportationProvider teleportProvider;
    private XRGrabInteractable ballGrab;
    private Renderer[] playerRenderers;
    private bool[] previousRendererStates;
    private Vector3 previousPlayerPosition;
    private bool xrMode;
    private string errorMessage;
#if UNITY_EDITOR
    private bool editorReloadLocked;
#endif
#if ENABLE_INPUT_SYSTEM
    private readonly List<(InputAction action, int index, InputBinding previous)> simulatorOverrides = new();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (GameObject.Find("SoccerPitch") != null && FindFirstObjectByType<SoccerXRView>() == null)
            new GameObject("SoccerXRView").AddComponent<SoccerXRView>();
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        desktopCamera = Camera.main;
        if (player == null || desktopCamera == null) { enabled = false; return; }
        desktopFollow = desktopCamera.GetComponent<ThirdPersonCamera>();
        playerRenderers = player.GetComponentsInChildren<Renderer>(true);
        previousRendererStates = new bool[playerRenderers.Length];
        StartCoroutine(ResolveSimulatorKeyConflict());
    }

    private IEnumerator ResolveSimulatorKeyConflict()
    {
#if ENABLE_INPUT_SYSTEM
        XRInteractionSimulator simulator = null;
        for (int i = 0; i < 120 && simulator == null; i++)
        {
            simulator = FindFirstObjectByType<XRInteractionSimulator>();
            if (simulator == null) yield return null;
        }
        if (simulator == null) yield break;
        var manager = simulator.GetComponent<InputActionManager>();
        if (manager == null) yield break;
        foreach (var asset in manager.actionAssets)
        {
            if (asset == null) continue;
            foreach (var map in asset.actionMaps)
            foreach (var action in map.actions)
            {
                if (action.name != "Y Translate" && action.name != "Resting Hand Axis 2D") continue;
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    InputBinding binding = action.bindings[i];
                    if (!string.Equals(binding.effectivePath, "<Keyboard>/e", System.StringComparison.OrdinalIgnoreCase)) continue;
                    simulatorOverrides.Add((action, i, binding));
                    action.ApplyBindingOverride(i, "<Keyboard>/pageUp");
                }
            }
        }
#else
        yield break;
#endif
    }

    private void OnDestroy()
    {
#if UNITY_EDITOR
        UnlockEditorReload();
#endif
#if ENABLE_INPUT_SYSTEM
        foreach (var entry in simulatorOverrides)
        {
            if (entry.previous.overridePath == null && entry.previous.overrideProcessors == null && entry.previous.overrideInteractions == null)
                entry.action.RemoveBindingOverride(entry.index);
            else
                entry.action.ApplyBindingOverride(entry.index, entry.previous);
        }
#endif
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) SetXRMode(!xrMode);
#else
        if (Input.GetKeyDown(KeyCode.F8)) SetXRMode(!xrMode);
#endif
        if (!xrMode || rig == null) return;
        // The existing character remains responsible for walking and kicking.
        // Carry the XR Origin along by the same displacement.
        Vector3 movement = player.transform.position - previousPlayerPosition;
        rig.transform.position += movement;
        previousPlayerPosition = player.transform.position;
        // Handling the match ball is allowed only during free practice.
        if (ballGrab != null && SoccerMatchManager.Instance != null)
            ballGrab.enabled = SoccerMatchManager.Instance.IsPracticeMode;
    }

    private void SetXRMode(bool value)
    {
        if (value && rig == null && !CreateRig()) return;
        xrMode = value;
        if (value)
        {
#if UNITY_EDITOR
            // A script reload while the Toolkit rig is running destroys its
            // native interaction-feedback state. Defer reload until XR exits.
            if (!editorReloadLocked)
            {
                UnityEditor.EditorApplication.LockReloadAssemblies();
                editorReloadLocked = true;
            }
#endif
            if (desktopFollow != null) desktopFollow.enabled = false;
            for (int i = 0; i < playerRenderers.Length; i++)
            {
                previousRendererStates[i] = playerRenderers[i].enabled;
                playerRenderers[i].enabled = false;
            }
            desktopCamera.tag = "Untagged";
            desktopCamera.enabled = false;
            var listener = desktopCamera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
            rig.transform.SetPositionAndRotation(player.transform.position, Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f));
            previousPlayerPosition = player.transform.position;
            managerObject.SetActive(true);
            rig.SetActive(true);
            teleportAreaObject.SetActive(true);
            player.cameraTransform = xrCamera.transform;
            xrCamera.tag = "MainCamera";
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            if (ballGrab != null) ballGrab.enabled = false;
            rig.SetActive(false);
            managerObject.SetActive(false);
            teleportAreaObject.SetActive(false);
            xrCamera.tag = "Untagged";
            desktopCamera.tag = "MainCamera";
            desktopCamera.enabled = true;
            var listener = desktopCamera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = true;
            player.cameraTransform = desktopCamera.transform;
            for (int i = 0; i < playerRenderers.Length; i++)
                if (playerRenderers[i] != null) playerRenderers[i].enabled = previousRendererStates[i];
            if (desktopFollow != null) { desktopFollow.enabled = true; desktopFollow.SetCursorLock(true); }
#if UNITY_EDITOR
            UnlockEditorReload();
#endif
        }
    }

#if UNITY_EDITOR
    private void UnlockEditorReload()
    {
        if (!editorReloadLocked) return;
        editorReloadLocked = false;
        UnityEditor.EditorApplication.UnlockReloadAssemblies();
    }
#endif

    private bool CreateRig()
    {
        var prefab = Resources.Load<GameObject>("SoccerXR/Soccer XR Rig");
        if (prefab == null) { errorMessage = "找不到 XR Origin，請等待 Unity 匯入完成"; return false; }
        managerObject = new GameObject("Soccer XR Interaction Manager");
        managerObject.AddComponent<XRInteractionManager>();
        rig = Instantiate(prefab);
        rig.name = "Soccer XR Origin";
        xrCamera = rig.GetComponentInChildren<Camera>(true);
        teleportProvider = rig.GetComponentInChildren<TeleportationProvider>(true);
        if (xrCamera == null || teleportProvider == null)
        {
            errorMessage = "XR Origin 缺少相機或傳送元件";
            Destroy(rig); Destroy(managerObject); rig = null; return false;
        }
        foreach (var controller in rig.GetComponentsInChildren<CharacterController>(true)) controller.enabled = false;
        foreach (var provider in rig.GetComponentsInChildren<LocomotionProvider>(true))
            if (provider != teleportProvider) provider.enabled = false;
        teleportProvider.locomotionEnded += OnTeleportEnded;

        teleportAreaObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        teleportAreaObject.name = "Soccer XR Teleport Area";
        teleportAreaObject.transform.position = new Vector3(0f, 0.035f, 6f);
        teleportAreaObject.transform.localScale = new Vector3(5f, 0.06f, 5f);
        teleportAreaObject.GetComponent<Renderer>().material.color = new Color(0.18f, 0.5f, 0.3f, 1f);
        var area = teleportAreaObject.AddComponent<TeleportationArea>();
        area.interactionLayers = (InteractionLayerMask)(1 << 31);
        area.teleportationProvider = teleportProvider;

        var match = SoccerMatchManager.Instance;
        if (match != null && match.MatchBall != null)
        {
            ballGrab = match.MatchBall.GetComponent<XRGrabInteractable>();
            if (ballGrab == null) ballGrab = match.MatchBall.gameObject.AddComponent<XRGrabInteractable>();
            ballGrab.enabled = false;
        }
        rig.SetActive(false);
        managerObject.SetActive(false);
        teleportAreaObject.SetActive(false);
        return true;
    }

    private void OnTeleportEnded(LocomotionProvider provider)
    {
        if (!xrMode || rig == null || player == null) return;
        Vector3 destination = rig.transform.position;
        destination.y = player.transform.position.y;
        player.SetMatchSpawn(destination, player.transform.forward);
        previousPlayerPosition = player.transform.position;
    }

    private void OnGUI()
    {
        GUI.Box(new Rect(12, 82, 430, 58), xrMode
            ? "F8 返回 | WASD 移動 | E 射門\n] 選右手 | G 抓放（練習） | I 傳送 | Page Up 上升"
            : "F8：進入 XR 模擬器足球模式");
        if (!string.IsNullOrEmpty(errorMessage)) GUI.Box(new Rect(12, 145, 430, 30), errorMessage);
    }
}
