using System.IO;
using UnityEditor;
using UnityEngine;

namespace PNAD.DevTools.Editor
{
    /// <summary>
    /// Quản lý UI và logic cho Tab "Init Project".
    /// Được gọi từ <see cref="DevToolsWindow"/>.
    /// </summary>
    internal sealed class InitProjectTab : DevToolsTabBase
    {
        private Vector2 _scrollPos;

        public override string Title => "Init Project";

        public override void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Tự động khởi tạo cấu trúc thư mục chuẩn Assets/_Project và cài đặt Script Templates.",
                MessageType.Info
            );

            GUILayout.Space(10);

            using (var scrollScope = new EditorGUILayout.ScrollViewScope(_scrollPos))
            {
                _scrollPos = scrollScope.scrollPosition;

                GUILayout.Space(6);

                if (GUILayout.Button("🚀 Execute Init Project Structure", GUILayout.Height(45)))
                {
                    InitProjectStructure.Init();
                }

                GUILayout.Space(10);

                if (GUILayout.Button("📋 Install Script Templates → Assets/ScriptTemplates", GUILayout.Height(45)))
                {
                    ScriptTemplateInstaller.Install();
                }

                // Hiển thị cảnh báo và nút Restart sau khi Install có copy file mới
                if (ScriptTemplateInstaller.NeedsRestart)
                {
                    GUILayout.Space(15);

                    EditorGUILayout.HelpBox(
                        "⚠️ Script Templates đã được cài đặt.\n" +
                        "Unity cần Restart để menu Create cập nhật đầy đủ.",
                        MessageType.Warning
                    );

                    GUILayout.Space(8);

                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
                    try
                    {
                        if (GUILayout.Button("🔄 Restart Unity", GUILayout.Height(40)))
                        {
                            RequestRestartUnity();
                        }
                    }
                    finally
                    {
                        GUI.backgroundColor = prevBg;
                    }
                }
            }
        }

        private static void RequestRestartUnity()
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Restart Unity",
                "Unity sẽ khởi động lại project hiện tại để cập nhật menu Create cho Script Templates.\n\nBạn có muốn tiếp tục không?",
                "Restart",
                "Hủy"
            );

            if (!confirmed) return;

            string projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            EditorApplication.OpenProject(projectPath);
        }
    }
}
