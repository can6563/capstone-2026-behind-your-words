using UnityEditor;
using UnityEngine;

namespace VisualNovel.EditorTools
{
    /// <summary>Adds a menu item that drops a ready-to-use dialogue system into the scene.</summary>
    public static class VisualNovelMenu
    {
        [MenuItem("Tools/Visual Novel/Create Dialogue System")]
        public static void CreateDialogueSystem()
        {
            var go = new GameObject("VisualNovelDialogueSystem");
            go.AddComponent<VisualNovelBootstrap>();
            Selection.activeGameObject = go;
            Undo.RegisterCreatedObjectUndo(go, "Create Dialogue System");
            EditorGUIUtility.PingObject(go);
            Debug.Log("[VisualNovel] Created dialogue system. " +
                      "Set the API key on the VisualNovelBootstrap component, then press Play and hit Tab.");
        }
    }
}
