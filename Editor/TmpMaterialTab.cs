using TMPro;
using UnityEditor;
using UnityEngine;

namespace PNAD.DevTools.Editor
{
    /// <summary>
    /// Quản lý UI và logic cho Tab "TMP Outline" (Tạo Outline & Chấm màu cho TMP Material).
    /// Được gọi từ <see cref="DevToolsWindow"/>.
    /// </summary>
    internal sealed class TmpMaterialTab : IDevToolsTab
    {
        private const string DEFAULT_MAT_PATH = "";
        private const string KEYWORD_OUTLINE = "OUTLINE_ON";
        private const string KEYWORD_UNDERLAY_INNER = "UNDERLAY_INNER";

        public string Title => "TMP Outline";

        // ----------------------------------------------------------------
        // State
        // ----------------------------------------------------------------
        private static Vector2 ScrollPos;
        private static Material TargetMaterial;
        private static bool Initialized;

        // Chấm màu & Linear Space
        private static Color BaseColor = new Color(0.02745098f, 0.28235295f, 0.69411767f, 1f);
        private static bool UseLinearCorrection = true;

        // Thông số Outline
        private static float OutlineWidth = 0.265f;
        private static float FaceDilate = 0.265f;
        private static float OutlineSoftness = 0f;
        private static bool SyncFaceDilateWithOutline = true;

        // ----------------------------------------------------------------
        // Chọn Material từ bên ngoài (Context Menu / DevToolsWindow)
        // ----------------------------------------------------------------
        public static void SelectMaterial(Material mat)
        {
            if (mat == null) return;
            TargetMaterial = mat;
            Initialized = true;
            SyncFromMaterial(mat);
        }

        // ----------------------------------------------------------------
        // Entry point: được gọi từ DevToolsWindow.OnGUI()
        // ----------------------------------------------------------------
        public void OnGUI()
        {
            EnsureInitialized();

            EditorGUILayout.HelpBox(
                "Công cụ tạo Outline & chấm màu cho Material TextMeshPro (.mat).\n" +
                "Hỗ trợ chấm màu trực tiếp và tự động chuẩn hóa màu trong Linear Color Space.",
                MessageType.Info
            );

            GUILayout.Space(8);

            ScrollPos = EditorGUILayout.BeginScrollView(ScrollPos);

            DrawMaterialSelectionSection();
            GUILayout.Space(12);
            DrawSeparator();
            GUILayout.Space(12);

            if (TargetMaterial == null)
            {
                EditorGUILayout.HelpBox(
                    "Vui lòng kéo thả hoặc chọn một TMP Material (.mat) ở trên để bắt đầu.",
                    MessageType.Warning
                );
                EditorGUILayout.EndScrollView();
                return;
            }

            if (!IsTmpShader(TargetMaterial))
            {
                EditorGUILayout.HelpBox(
                    $"Material '{TargetMaterial.name}' đang dùng shader '{TargetMaterial.shader?.name}'.\n" +
                    "Vui lòng chọn Material sử dụng Shader của TextMeshPro (Distance Field).",
                    MessageType.Error
                );
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawColorSettingSection();
            GUILayout.Space(12);
            DrawSeparator();
            GUILayout.Space(12);

            DrawOutlineSection();
            GUILayout.Space(15);

            EditorGUILayout.EndScrollView();
        }

        public bool OnUpdate()
        {
            return false;
        }

        // ----------------------------------------------------------------
        // 1. KHU VỰC CHỌN MATERIAL (.MAT)
        // ----------------------------------------------------------------
        private static void DrawMaterialSelectionSection()
        {
            EditorGUILayout.LabelField("1. Chọn Material (.mat)", EditorStyles.boldLabel);
            GUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            var newMat = (Material)EditorGUILayout.ObjectField(
                "TMP Material (.mat)",
                TargetMaterial,
                typeof(Material),
                false
            );
            if (EditorGUI.EndChangeCheck() && newMat != TargetMaterial)
            {
                TargetMaterial = newMat;
                if (TargetMaterial != null)
                {
                    SyncFromMaterial(TargetMaterial);
                }
            }
        }

        // ----------------------------------------------------------------
        // 2. KHU VỰC CHẤM MÀU & LINEAR CORRECTION
        // ----------------------------------------------------------------
        private static void DrawColorSettingSection()
        {
            EditorGUILayout.LabelField("2. Chấm Màu (Color Picker) & Linear Space", EditorStyles.boldLabel);
            GUILayout.Space(4);

            UseLinearCorrection = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Bật Linear Correction (color.linear) — Hiển thị chuẩn 100% màu thiết kế trong Linear Space",
                    "Khi Project ở chế độ Linear Color Space, chuyển đổi sRGB sang Linear trước khi gán vào Shader TMP."
                ),
                UseLinearCorrection
            );

            var isLinearSpace = QualitySettings.activeColorSpace == ColorSpace.Linear;
            EditorGUILayout.LabelField(
                $"Color Space hiện tại của Project: {QualitySettings.activeColorSpace}" +
                (UseLinearCorrection && isLinearSpace ? " (Sẽ áp dụng .linear khi gán vào Mat)" : ""),
                EditorStyles.miniLabel
            );

            GUILayout.Space(6);

            using (new EditorGUILayout.HorizontalScope())
            {
                BaseColor = EditorGUILayout.ColorField(
                    new GUIContent("Màu Outline (Chấm màu)"),
                    BaseColor,
                    true,
                    true,
                    false
                );

                if (GUILayout.Button("Lấy màu Outline của Mat", GUILayout.Width(160)))
                {
                    if (TargetMaterial.HasProperty(ShaderUtilities.ID_OutlineColor))
                    {
                        var raw = TargetMaterial.GetColor(ShaderUtilities.ID_OutlineColor);
                        BaseColor = (UseLinearCorrection && isLinearSpace) ? raw.gamma : raw;
                    }
                }
            }
        }

        // ----------------------------------------------------------------
        // 3. KHU VỰC TẠO / CẤU HÌNH OUTLINE
        // ----------------------------------------------------------------
        private static void DrawOutlineSection()
        {
            EditorGUILayout.LabelField("3. Cấu hình Outline (OUTLINE_ON)", EditorStyles.boldLabel);
            GUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            OutlineWidth = EditorGUILayout.Slider("Outline Width (Thickness)", OutlineWidth, 0f, 1f);
            if (EditorGUI.EndChangeCheck() && SyncFaceDilateWithOutline)
            {
                FaceDilate = OutlineWidth;
            }

            SyncFaceDilateWithOutline = EditorGUILayout.ToggleLeft(
                "Đồng bộ Face Dilate = Outline Width (Giữ nguyên độ mập của chữ gốc)",
                SyncFaceDilateWithOutline
            );

            using (new EditorGUI.DisabledScope(SyncFaceDilateWithOutline))
            {
                FaceDilate = EditorGUILayout.Slider("Face Dilate", FaceDilate, -1f, 1f);
            }
            if (SyncFaceDilateWithOutline)
            {
                FaceDilate = OutlineWidth;
            }

            OutlineSoftness = EditorGUILayout.Slider("Outline Softness", OutlineSoftness, 0f, 1f);

            GUILayout.Space(10);

            using (new EditorGUILayout.HorizontalScope())
            {
                var prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.35f, 0.7f, 1f);
                if (GUILayout.Button("✨ Tạo / Cập nhật Outline vào Material", GUILayout.Height(38)))
                {
                    ApplyOutlineToMaterial(TargetMaterial);
                }
                GUI.backgroundColor = prevBg;

                if (GUILayout.Button("🗑 Tắt Outline", GUILayout.Width(120), GUILayout.Height(38)))
                {
                    DisableOutlineOnMaterial(TargetMaterial);
                }
            }
        }

        // ----------------------------------------------------------------
        // LOGIC XỬ LÝ MATERIAL
        // ----------------------------------------------------------------
        private static Color GetTargetColor(Color baseColor)
        {
            if (UseLinearCorrection && QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                return baseColor.linear;
            }
            return baseColor;
        }

        private static void ApplyOutlineToMaterial(Material mat)
        {
            if (mat == null) return;

            Undo.RecordObject(mat, "Apply TMP Outline");

            var targetColor = GetTargetColor(BaseColor);

            // Bật Outline và tắt Underlay
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.DisableKeyword(KEYWORD_UNDERLAY_INNER);

            // Gán thông số Outline
            mat.SetColor(ShaderUtilities.ID_OutlineColor, targetColor);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineWidth);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, SyncFaceDilateWithOutline ? OutlineWidth : FaceDilate);
            mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, OutlineSoftness);

            FinalizeMaterialChanges(mat);
            Debug.Log($"[TmpMaterialTab] ✅ Đã áp dụng Outline cho '{mat.name}' (Color: {targetColor}, Width: {OutlineWidth})");
        }

        private static void DisableOutlineOnMaterial(Material mat)
        {
            if (mat == null) return;

            Undo.RecordObject(mat, "Disable TMP Outline");
            mat.DisableKeyword(ShaderUtilities.Keyword_Outline);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
            mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);

            FinalizeMaterialChanges(mat);
            Debug.Log($"[TmpMaterialTab] 🗑 Đã tắt Outline trên '{mat.name}'");
        }

        /// <summary>
        /// Cập nhật Ratio của Shader TMP, thông báo sự kiện thay đổi Material,
        /// ép các TMP_Text trong Scene mở rộng Mesh Padding và lưu file .mat xuống đĩa.
        /// </summary>
        private static void FinalizeMaterialChanges(Material mat)
        {
            mat.DisableKeyword("RATIOS_OFF");
            ShaderUtilities.UpdateShaderRatios(mat);
            ShaderUtilities.GetPadding(mat, true, false);

            // Báo cho toàn bộ TMP_Text biết Material đã thay đổi để tự tính lại Mesh Padding
            TMPro_EventManager.ON_MATERIAL_PROPERTY_CHANGED(true, mat);

            // Cập nhật trực tiếp cho mọi TMP_Text đang active trong Scene / Prefab Stage
            var allTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var tmp in allTexts)
            {
                if (tmp == null) continue;
                if (tmp.fontSharedMaterial == mat || tmp.fontMaterial == mat)
                {
                    tmp.UpdateMeshPadding();
                    tmp.SetMaterialDirty();
                    tmp.SetVerticesDirty();
                    tmp.ForceMeshUpdate();
                }
            }

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
        }

        // ----------------------------------------------------------------
        // ĐỌC THÔNG SỐ TỪ MATERIAL VÀO UI
        // ----------------------------------------------------------------
        private static void SyncFromMaterial(Material mat)
        {
            if (mat == null || !IsTmpShader(mat)) return;

            ShaderUtilities.GetShaderPropertyIDs();

            if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
            {
                BaseColor = mat.GetColor(ShaderUtilities.ID_OutlineColor);
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                var w = mat.GetFloat(ShaderUtilities.ID_OutlineWidth);
                if (w > 0f)
                {
                    OutlineWidth = w;
                }
            }

            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                var fd = mat.GetFloat(ShaderUtilities.ID_FaceDilate);
                if (fd != 0f || !mat.IsKeywordEnabled(KEYWORD_OUTLINE))
                {
                    FaceDilate = fd;
                }
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineSoftness))
            {
                OutlineSoftness = mat.GetFloat(ShaderUtilities.ID_OutlineSoftness);
            }
        }

        private static void EnsureInitialized()
        {
            if (Initialized && TargetMaterial != null) return;
            Initialized = true;

            ShaderUtilities.GetShaderPropertyIDs();

            if (TargetMaterial == null && !string.IsNullOrEmpty(DEFAULT_MAT_PATH))
            {
                TargetMaterial = AssetDatabase.LoadAssetAtPath<Material>(DEFAULT_MAT_PATH);
                if (TargetMaterial != null)
                {
                    SyncFromMaterial(TargetMaterial);
                }
            }
        }

        private static bool IsTmpShader(Material mat)
        {
            if (mat == null || mat.shader == null) return false;
            return mat.HasProperty(ShaderUtilities.ID_GradientScale) ||
                   mat.shader.name.IndexOf("TextMeshPro", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void DrawSeparator()
        {
            var rect = EditorGUILayout.GetControlRect(false, 1);
            EditorGUI.DrawRect(rect, new Color(0.3f, 0.3f, 0.3f, 0.5f));
        }
    }
}
