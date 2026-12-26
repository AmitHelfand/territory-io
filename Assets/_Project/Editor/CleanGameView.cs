using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace TerritoryIO.V2.EditorTools
{
    /// <summary>
    /// Turns the Game window's "Gizmos" button off when you press Play. With it on, Unity draws its own helper marks
    /// over the game: a speaker where the sounds play and white lines around the screens. They are never in the phone build.
    /// To see them, press "Gizmos" again while the game runs.
    /// </summary>
    [InitializeOnLoad]
    public static class CleanGameView
    {
        static CleanGameView()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) GizmosOff();
            };
        }

        private static void GizmosOff()
        {
            // Unity has no public call for this button, so it is found by name. If a Unity update renames it, nothing happens.
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var field = type?.GetField("m_Gizmos", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(bool)) return;
            foreach (var view in Resources.FindObjectsOfTypeAll(type))
            {
                field.SetValue(view, false);
                ((EditorWindow)view).Repaint();
            }
        }
    }
}
