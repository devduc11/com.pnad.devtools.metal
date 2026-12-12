using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UpmPackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace PNAD.DevTools.Editor
{
    /// <summary>
    /// Đọc và cache nội dung template từ file .cs.txt trên disk bằng System.IO.
    /// Tự động tìm đường dẫn package — hoạt động đúng cho cả embedded (Assets/Packages/)
    /// lẫn UPM git/registry package (Library/PackageCache/).
    /// </summary>
    internal static class TemplateLoader
    {
        private const string TEMPLATE_FOLDER_NAME = "TemplateFiles";

        private struct CachedTemplate
        {
            public string Content;
            public DateTime LastWriteTimeUtc;
        }

        private static string _cachedTemplateDir;
        private static readonly Dictionary<string, CachedTemplate> Cache =
            new Dictionary<string, CachedTemplate>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Tìm đường dẫn tuyệt đối tới thư mục TemplateFiles của package (có cache).
        /// </summary>
        private static string ResolveTemplateDir()
        {
            if (!string.IsNullOrEmpty(_cachedTemplateDir) && Directory.Exists(_cachedTemplateDir))
            {
                return _cachedTemplateDir;
            }

            // Ưu tiên 1: UPM package (GitHub / registry / Packages/ folder)
            UpmPackageInfo packageInfo = UpmPackageInfo.FindForAssembly(typeof(TemplateLoader).Assembly);
            if (packageInfo != null)
            {
                string upmTemplateDir = Path.Combine(packageInfo.resolvedPath, "Editor", "ScriptTemplates", TEMPLATE_FOLDER_NAME);
                if (Directory.Exists(upmTemplateDir))
                {
                    _cachedTemplateDir = upmTemplateDir;
                    return _cachedTemplateDir;
                }
            }

            // Ưu tiên 2: Embedded package (Assets/Packages/)
            string[] guids = AssetDatabase.FindAssets($"{nameof(TemplateLoader)} t:Script");
            if (guids.Length > 0)
            {
                string scriptAssetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                string editorDir = Path.GetDirectoryName(scriptAssetPath);
                if (!string.IsNullOrEmpty(editorDir))
                {
                    string embeddedTemplateDir = Path.GetFullPath(
                        Path.Combine(editorDir, "ScriptTemplates", TEMPLATE_FOLDER_NAME)
                    );
                    if (Directory.Exists(embeddedTemplateDir))
                    {
                        _cachedTemplateDir = embeddedTemplateDir;
                        return _cachedTemplateDir;
                    }
                }
            }

            Debug.LogError("[TemplateLoader] Không tìm thấy thư mục TemplateFiles của package.");
            return null;
        }

        /// <summary>
        /// Đọc nội dung file template theo tên file (ví dụ: "LoadingUI.cs.txt").
        /// Tự động sử dụng cache và chỉ đọc lại từ đĩa nếu file bị sửa đổi hoặc forceReload = true.
        /// </summary>
        public static string Load(string fileName, bool forceReload = false)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return string.Empty;

            string dir = ResolveTemplateDir();
            if (string.IsNullOrEmpty(dir)) return string.Empty;

            string fullPath = Path.Combine(dir, fileName);
            if (!File.Exists(fullPath))
            {
                Debug.LogError($"[TemplateLoader] Template not found: {fullPath}");
                return string.Empty;
            }

            DateTime lastWriteUtc = File.GetLastWriteTimeUtc(fullPath);

            if (!forceReload &&
                Cache.TryGetValue(fileName, out CachedTemplate cached) &&
                cached.LastWriteTimeUtc == lastWriteUtc)
            {
                return cached.Content;
            }

            string content = File.ReadAllText(fullPath, Encoding.UTF8);
            Cache[fileName] = new CachedTemplate
            {
                Content = content,
                LastWriteTimeUtc = lastWriteUtc
            };
            return content;
        }

        /// <summary>
        /// Xóa toàn bộ cache đường dẫn và nội dung template.
        /// </summary>
        public static void ClearCache()
        {
            _cachedTemplateDir = null;
            Cache.Clear();
        }
    }
}
