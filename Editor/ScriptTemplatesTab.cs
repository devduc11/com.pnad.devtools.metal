using System.IO;
using UnityEditor;
using UnityEngine;

namespace PNAD.DevTools.Editor
{
    /// <summary>
    /// Quản lý toàn bộ UI và logic cho Tab "Script Templates".
    /// Được gọi từ <see cref="DevToolsWindow"/>.
    /// </summary>
    internal sealed class ScriptTemplatesTab : DevToolsTabBase
    {
        private const string ROOT_PATH = "Assets/_Project";

        // ----------------------------------------------------------------
        // Cấu trúc mô tả một script template entry
        // ----------------------------------------------------------------
        private readonly struct ScriptTemplateEntry
        {
            public readonly string Label;            // Tên hiển thị trên nút
            public readonly string RelativePath;     // Đường dẫn file tương đối từ root
            public readonly string TemplateFileName; // Tên file .cs.txt (load lazy khi bấm nút)

            public ScriptTemplateEntry(string label, string relativePath, string templateFileName)
            {
                Label = label;
                RelativePath = relativePath;
                TemplateFileName = templateFileName;
            }
        }

        // ----------------------------------------------------------------
        // Danh sách các template cần generate
        // Thêm entry mới vào đây để tự động tạo thêm nút
        // ----------------------------------------------------------------
        private static readonly ScriptTemplateEntry[] Entries =
        {
            new ScriptTemplateEntry(
                "📄 Generate LoadingUI Script",
                "Scripts/UI/LoadingUI/LoadingUI.cs",
                "LoadingUI.cs.txt"
            ),
            new ScriptTemplateEntry(
                "📄 Generate BaseSoundButton Script",
                "Scripts/Base/BaseSoundButton.cs",
                "BaseSoundButton.cs.txt"
            ),
            new ScriptTemplateEntry(
                "📄 Generate Constant Script",
                "Scripts/Constant/Constant.cs",
                "Constant.cs.txt"
            ),
            new ScriptTemplateEntry(
                "📄 Generate GameAction Script",
                "Scripts/GameActions/GameAction.cs",
                "GameAction.cs.txt"
            ),
            new ScriptTemplateEntry(
                "📄 Generate BaseSpawnerUI Script",
                "Scripts/Base/BaseSpawnerUI.cs",
                "BaseSpawnerUI.cs.txt"
            ),
            new ScriptTemplateEntry(
                "📄 Generate BaseEffect Script",
                "Scripts/Base/BaseEffect.cs",
                "BaseEffect.cs.txt"
            ),
            new ScriptTemplateEntry(
                "📄 Generate BaseTutorialUI Script",
                "Scripts/Base/BaseTutorialUI.cs",
                "BaseTutorialUI.cs.txt"
            ),
        };

        // ----------------------------------------------------------------
        // State
        // ----------------------------------------------------------------
        private Vector2 _scrollPos;

        public override string Title => "Script Templates";

        // ----------------------------------------------------------------
        // Entry point: được gọi từ DevToolsWindow.OnGUI()
        // ----------------------------------------------------------------
        public override void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Tạo nhanh script mẫu vào đúng cấu trúc thư mục của dự án.",
                MessageType.Info
            );

            GUILayout.Space(10);

            // ---- ScrollView bao toàn bộ danh sách nút ----
            using (var scrollScope = new EditorGUILayout.ScrollViewScope(_scrollPos))
            {
                _scrollPos = scrollScope.scrollPosition;

                GUILayout.Space(10);

                for (int i = 0; i < Entries.Length; i++)
                {
                    DrawScriptButton(Entries[i]);
                }
            }
        }

        // ----------------------------------------------------------------
        // Helper: vẽ một nút generate và load template lazy khi user bấm
        // ----------------------------------------------------------------
        private static void DrawScriptButton(ScriptTemplateEntry entry)
        {
            if (!GUILayout.Button(entry.Label, GUILayout.Height(45))) return;

            string content = TemplateLoader.Load(entry.TemplateFileName);
            if (string.IsNullOrEmpty(content))
            {
                Debug.LogError($"[ScriptTemplatesTab] ❌ Không thể tải template '{entry.TemplateFileName}'.");
                return;
            }

            string assetPath = $"{ROOT_PATH}/{entry.RelativePath}";
            string fullPath = Path.GetFullPath(assetPath);
            bool alreadyExists = File.Exists(fullPath);

            ScriptCreator.CreateScriptFile(assetPath, content);

            if (!alreadyExists && File.Exists(fullPath))
            {
                AssetDatabase.Refresh();
                string fileName = Path.GetFileName(assetPath);
                Debug.Log($"✅ {fileName} created successfully!");
            }
        }
    }
}
