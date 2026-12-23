using System;
using UnityEditor;
using UnityEngine;

namespace Sanmon.Editor
{
    /// <summary> 研究模块由窗口统一管理生命周期, 可在窗口内运行或启动测试场景. </summary>
    internal interface IFrameworkExperiment : IDisposable
    {
        string Name { get; }

        void Draw();
    }

    public sealed class FrameworkUtilityWindow : EditorWindow
    {
        [MenuItem("Sanmon/FrameworkUtility")]
        public static void Open()
        {
            var window = GetWindow<FrameworkUtilityWindow>("FrameworkUtility");
            window.minSize = new Vector2(760, 520);
        }

        internal static void DrawToolbarButton()
        {
            if (GUILayout.Button("FrameworkUtility", ToolbarStyles.TAB_BUTTON))
            {
                Open();
            }
        }

        private IFrameworkExperiment[] _modules;
        private string[] _names;
        private int _index;
        private SceneAsset _scene;

        private void OnEnable()
        {
            _modules = new IFrameworkExperiment[] { new HexMapExperiment(true), new HexMapExperiment(false) };
            _names = Array.ConvertAll(_modules, module => module.Name);
        }

        private void OnDisable()
        {
            foreach (var module in _modules)
            {
                module.Dispose();
            }
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _index = EditorGUILayout.Popup(_index, _names, EditorStyles.toolbarPopup, GUILayout.Width(170));
                GUILayout.FlexibleSpace();
                GUILayout.Label("测试场景", EditorStyles.miniLabel);
                _scene = (SceneAsset)EditorGUILayout.ObjectField(_scene, typeof(SceneAsset), false, GUILayout.Width(150));
                using (new EditorGUI.DisabledScope(!_scene || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                {
                    if (GUILayout.Button("启动场景", EditorStyles.toolbarButton))
                    {
                        SceneHelper.StartScene(_scene);
                    }
                }
            }

            _modules[_index].Draw();
        }
    }
}
