using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Opens the separate classroom sample without changing the playground scene.
public static class OpenXRPractice
{
    [MenuItem("Playground/Open XR Practice Sample", false, 30)]
    public static void Open()
    {
        var settings = AssetDatabase.LoadAssetAtPath<Object>("Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.3.2/XR Interaction Simulator/XR Interaction Simulator.prefab");
        const string scene = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/DemoScene.unity";
        if (settings == null || prefab == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
        {
            Debug.LogError("XR practice assets are not available yet.");
            return;
        }
        var serialized = new SerializedObject(settings);
        serialized.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab").boolValue = true;
        serialized.FindProperty("m_AutomaticallyInstantiateInEditorOnly").boolValue = true;
        serialized.FindProperty("m_SimulatorPrefab").objectReferenceValue = prefab;
        serialized.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(scene);
    }
}
