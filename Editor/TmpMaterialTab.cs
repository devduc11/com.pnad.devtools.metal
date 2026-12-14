using TMPro;
using UnityEditor;
using UnityEngine;

namespace PNAD.DevTools.Editor
{
    /// <summary>
    /// Quản lý UI và logic cho Tab "TMP Outline" (Tạo Outline & Chấm màu cho TMP Material).
    /// Được gọi từ <see cref="DevToolsWindow"/>.
    /// </summary>
    internal sealed class TmpMaterialTab : DevToolsTabBase
    {
        private const string DEFAULT_MAT_PATH = "";
        private const string KEYWORD_OUTLINE = "OUTLINE_ON";
        private const string KEYWORD_UNDERLAY_INNER = "UNDERLAY_INNER";

        public override string Title => "TMP Outline";

        // ----------------------------------------------------------------
        // State
        // ----------------------------------------------------------------
        private Vector2 _scrollPos;
        private Material _targetMaterial;
        private bool _initialized;

        // Chấm màu & Linear Space
        private Color _baseColor = new Color(0.02745098f, 0.28235295f, 0.69411767f, 1f);
        private bool _useLinearCorrection = true;

        // Thông số Outline
        private float _outlineWidth = 0.265f;
        private float _faceDilate = 0.265f;
        private float _outlineSoftness = 0f;
        private bool _syncFaceDilateWithOutline = true;

        // ----------------------------------------------------------------
        // Entry point: được gọi từ DevToolsWindow.OnGUI()
        // ----------------------------------------------------------------
        public override void OnGUI()
        {
            EnsureInitialized();

            EditorGUILayout.HelpBox(
                "Công cụ tạo Outline & chấm màu cho Material TextMeshPro (.mat).\n" +
                "Hỗ trợ chấm màu trực tiếp và tự động chuẩn hóa màu trong Linear Color Space.",
                MessageType.Info
            );

            GUILayout.Space(8);

            using (var scrollScope = new EditorGUILayout.ScrollViewScope(_scrollPos))
            {
                _scrollPos = scrollScope.scrollPosition;

                DrawMaterialSelectionSection();
                GUILayout.Space(12);
                DrawSeparator();
                GUILayout.Space(12);

                if (_targetMaterial == null)
                {
                    EditorGUILayout.HelpBox(
                        "Vui lòng kéo thả hoặc chọn một TMP Material (.mat) ở trên để bắt đầu.",
                        MessageType.Warning
                    );
                    return;
                }

                if (!IsTmpShader(_targetMaterial))
                {
                    EditorGUILayout.HelpBox(
                        $"Material '{_targetMaterial.name}' đang dùng shader '{_targetMaterial.shader?.name}'.\n" +
                        "Vui lòng chọn Material sử dụng Shader của TextMeshPro (Distance Field).",
                        MessageType.Error
                    );
                    return;
                }

                DrawColorSettingSection();
                GUILayout.Space(12);
                DrawSeparator();
                GUILayout.Space(12);

                DrawOutlineSection();
                GUILayout.Space(15);
            }
        }

        // ----------------------------------------------------------------
        // 1. KHU VỰC CHỌN MATERIAL (.MAT)
        // ----------------------------------------------------------------
        private void DrawMaterialSelectionSection()
        {
            EditorGUILayout.LabelField("1. Chọn Material (.mat)", EditorStyles.boldLabel);
            GUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            var newMat = (Material)EditorGUILayout.ObjectField(
                "TMP Material (.mat)",
                _targetMaterial,
                typeof(Material),
                false
            );
            if (EditorGUI.EndChangeCheck() && newMat != _targetMaterial)
            {
                _targetMaterial = newMat;
                if (_targetMaterial != null)
                {
                    SyncFromMaterial(_targetMaterial);
                }
            }
        }

        // ----------------------------------------------------------------
        // 2. KHU VỰC CHẤM MÀU & LINEAR CORRECTION
        // ----------------------------------------------------------------
        private void DrawColorSettingSection()
        {
            EditorGUILayout.LabelField("2. Chấm Màu (Color Picker) & Linear Space", EditorStyles.boldLabel);
            GUILayout.Space(4);

            _useLinearCorrection = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Bật Linear Correction (color.linear) — Hiển thị chuẩn 100% màu thiết kế trong Linear Space",
                    "Khi Project ở chế độ Linear Color Space, chuyển đổi sRGB sang Linear trước khi gán vào Shader TMP."
                ),
                _useLinearCorrection
            );

            var isLinearSpace = QualitySettings.activeColorSpace == ColorSpace.Linear;
            EditorGUILayout.LabelField(
                $"Color Space hiện tại của Project: {QualitySettings.activeColorSpace}" +
                (_useLinearCorrection && isLinearSpace ? " (Sẽ áp dụng .linear khi gán vào Mat)" : ""),
                EditorStyles.miniLabel
            );

            GUILayout.Space(6);

            using (new EditorGUILayout.HorizontalScope())
            {
                _baseColor = EditorGUILayout.ColorField(
                    new GUIContent("Màu Outline (Chấm màu)"),
                    _baseColor,
                    true,
                    true,
                    false
                );

                if (GUILayout.Button("Lấy màu Outline của Mat", GUILayout.Width(160)))
                {
                    if (_targetMaterial.HasProperty(ShaderUtilities.ID_OutlineColor))
                    {
                        var raw = _targetMaterial.GetColor(ShaderUtilities.ID_OutlineColor);
                        _baseColor = (_useLinearCorrection && isLinearSpace) ? raw.gamma : raw;
                    }
                }
            }
        }

        // ----------------------------------------------------------------
        // 3. KHU VỰC TẠO / CẤU HÌNH OUTLINE
        // ----------------------------------------------------------------
        private void DrawOutlineSection()
        {
            EditorGUILayout.LabelField("3. Cấu hình Outline (OUTLINE_ON)", EditorStyles.boldLabel);
            GUILayout.Space(4);

            EditorGUI.BeginChangeCheck();
            _outlineWidth = EditorGUILayout.Slider("Outline Width (Thickness)", _outlineWidth, 0f, 1f);
            if (EditorGUI.EndChangeCheck() && _syncFaceDilateWithOutline)
            {
                _faceDilate = _outlineWidth;
            }

            _syncFaceDilateWithOutline = EditorGUILayout.ToggleLeft(
                "Đồng bộ Face Dilate = Outline Width (Giữ nguyên độ mập của chữ gốc)",
                _syncFaceDilateWithOutline
            );

            using (new EditorGUI.DisabledScope(_syncFaceDilateWithOutline))
            {
                _faceDilate = EditorGUILayout.Slider("Face Dilate", _faceDilate, -1f, 1f);
            }
            if (_syncFaceDilateWithOutline)
            {
                _faceDilate = _outlineWidth;
            }

            _outlineSoftness = EditorGUILayout.Slider("Outline Softness", _outlineSoftness, 0f, 1f);

            GUILayout.Space(10);

            using (new EditorGUILayout.HorizontalScope())
            {
                var prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.35f, 0.7f, 1f);
                if (GUILayout.Button("✨ Tạo / Cập nhật Outline vào Material", GUILayout.Height(38)))
                {
                    ApplyOutlineToMaterial(_targetMaterial);
                }
                GUI.backgroundColor = prevBg;

                if (GUILayout.Button("🗑 Tắt Outline", GUILayout.Width(120), GUILayout.Height(38)))
                {
                    DisableOutlineOnMaterial(_targetMaterial);
                }
            }
        }

        // ----------------------------------------------------------------
        // LOGIC XỬ LÝ MATERIAL
        // ----------------------------------------------------------------
        private Color GetTargetColor(Color baseColor)
        {
            if (_useLinearCorrection && QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                return baseColor.linear;
            }
            return baseColor;
        }

        private void ApplyOutlineToMaterial(Material mat)
        {
            if (mat == null) return;

            Undo.RecordObject(mat, "Apply TMP Outline");

            var targetColor = GetTargetColor(_baseColor);

            // Bật Outline và tắt Underlay
            mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
            mat.DisableKeyword(ShaderUtilities.Keyword_Underlay);
            mat.DisableKeyword(KEYWORD_UNDERLAY_INNER);

            // Gán thông số Outline
            mat.SetColor(ShaderUtilities.ID_OutlineColor, targetColor);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, _outlineWidth);
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, _syncFaceDilateWithOutline ? _outlineWidth : _faceDilate);
            mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, _outlineSoftness);

            FinalizeMaterialChanges(mat);
            Debug.Log($"[TmpMaterialTab] ✅ Đã áp dụng Outline cho '{mat.name}' (Color: {targetColor}, Width: {_outlineWidth})");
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
        private void SyncFromMaterial(Material mat)
        {
            if (mat == null || !IsTmpShader(mat)) return;

            ShaderUtilities.GetShaderPropertyIDs();

            if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
            {
                _baseColor = mat.GetColor(ShaderUtilities.ID_OutlineColor);
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                var w = mat.GetFloat(ShaderUtilities.ID_OutlineWidth);
                if (w > 0f)
                {
                    _outlineWidth = w;
                }
            }

            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                var fd = mat.GetFloat(ShaderUtilities.ID_FaceDilate);
                if (fd != 0f || !mat.IsKeywordEnabled(KEYWORD_OUTLINE))
                {
                    _faceDilate = fd;
                }
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineSoftness))
            {
                _outlineSoftness = mat.GetFloat(ShaderUtilities.ID_OutlineSoftness);
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized && _targetMaterial != null) return;
            _initialized = true;

            ShaderUtilities.GetShaderPropertyIDs();

            if (_targetMaterial == null && !string.IsNullOrEmpty(DEFAULT_MAT_PATH))
            {
                _targetMaterial = AssetDatabase.LoadAssetAtPath<Material>(DEFAULT_MAT_PATH);
                if (_targetMaterial != null)
                {
                    SyncFromMaterial(_targetMaterial);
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
