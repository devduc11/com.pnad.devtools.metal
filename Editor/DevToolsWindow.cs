using UnityEditor;
using UnityEngine;

namespace PNAD.DevTools.Editor
{
    public class DevToolsWindow : EditorWindow
    {
        private const string WINDOW_TITLE = "PNAD DevTools";
        private const float SIDEBAR_WIDTH = 200f;
        private const float TAB_BUTTON_HEIGHT = 38f;
        private static readonly Vector2 MinWindowSize = new Vector2(750f, 500f);

        // Giữ lại tab đang chọn qua các lần Domain Reload (recompile script / import package)
        [SerializeField] private int _selectedTabIndex;

        private IDevToolsTab[] _tabs;
        private string[] _tabNames;
        private Vector2 _sidebarScrollPos;
        private GUIStyle _sidebarButtonStyle;
        private GUIStyle _contentAreaStyle;

        // Mở cửa sổ từ Menu Bar
        [MenuItem("Tools/PNAD DevTools")]
        public static void ShowWindow()
        {
            OpenWindow();
        }

        // Mở nhanh tab TMP Outline khi click chuột phải vào file .mat trong Project
        [MenuItem("Assets/PNAD DevTools/Open in TMP Material Tool", false, 2000)]
        public static void OpenWithSelectedMaterial()
        {
            DevToolsWindow window = OpenWindow();
            window.SelectTab<TmpMaterialTab>();

            if (Selection.activeObject is Material mat)
            {
                TmpMaterialTab.SelectMaterial(mat);
            }

            window.Repaint();
        }

        [MenuItem("Assets/PNAD DevTools/Open in TMP Material Tool", true)]
        private static bool ValidateOpenWithSelectedMaterial()
        {
            return Selection.activeObject is Material mat && EditorUtility.IsPersistent(mat);
        }

        private static DevToolsWindow OpenWindow()
        {
            DevToolsWindow window = GetWindow<DevToolsWindow>(WINDOW_TITLE);
            window.minSize = MinWindowSize;
            window.Focus();
            return window;
        }

        private void OnEnable()
        {
            EnsureTabsInitialized();
            ClampSelectedTabIndex();
        }

        private void Update()
        {
            if (_tabs == null) return;

            bool needsRepaint = false;
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].OnUpdate())
                {
                    needsRepaint = true;
                }
            }

            if (needsRepaint)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            EnsureTabsInitialized();
            if (_tabs == null || _tabs.Length == 0) return;

            ClampSelectedTabIndex();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSidebar();
                DrawVerticalDivider();
                DrawContentArea();
            }
        }

        // ==========================================
        // CỘT BÊN TRÁI: SIDEBAR (NAVIGATION)
        // ==========================================
        private void DrawSidebar()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(SIDEBAR_WIDTH), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Space(15f);
                GUILayout.Label($"  {WINDOW_TITLE}", EditorStyles.boldLabel);
                GUILayout.Space(10f);

                _sidebarScrollPos = EditorGUILayout.BeginScrollView(_sidebarScrollPos);
                _selectedTabIndex = GUILayout.SelectionGrid(
                    _selectedTabIndex,
                    _tabNames,
                    1,
                    GetSidebarButtonStyle(),
                    GUILayout.Height(_tabNames.Length * TAB_BUTTON_HEIGHT)
                );
                EditorGUILayout.EndScrollView();
            }
        }

        // Đường vạch kẻ đứng phân cách 2 cột (tự thích ứng Dark/Light skin)
        private static void DrawVerticalDivider()
        {
            Rect dividerRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.Width(1f), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                Color dividerColor = EditorGUIUtility.isProSkin
                    ? new Color(0.12f, 0.12f, 0.12f, 1f)
                    : new Color(0.6f, 0.6f, 0.6f, 1f);
                EditorGUI.DrawRect(dividerRect, dividerColor);
            }
        }

        // ==========================================
        // CỘT BÊN PHẢI: NỘI DUNG TƯƠNG ỨNG
        // ==========================================
        private void DrawContentArea()
        {
            IDevToolsTab activeTab = _tabs[_selectedTabIndex];

            using (new EditorGUILayout.VerticalScope(GetContentAreaStyle(), GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                GUILayout.Label(activeTab.Title, EditorStyles.largeLabel, GUILayout.Height(30f));
                GUILayout.Space(8f);

                activeTab.OnGUI();
            }
        }

        private void EnsureTabsInitialized()
        {
            if (_tabs != null && _tabs.Length > 0) return;

            _tabs = new IDevToolsTab[]
            {
                new InitProjectTab(),
                new ScriptTemplatesTab(),
                new ImportPackageTab(),
                new TmpMaterialTab()
            };

            _tabNames = new string[_tabs.Length];
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabNames[i] = _tabs[i].Title;
            }
        }

        private void SelectTab<TTab>() where TTab : class, IDevToolsTab
        {
            EnsureTabsInitialized();
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i] is TTab)
                {
                    _selectedTabIndex = i;
                    return;
                }
            }
        }

        private void ClampSelectedTabIndex()
        {
            if (_tabs == null || _tabs.Length == 0)
            {
                _selectedTabIndex = 0;
                return;
            }

            _selectedTabIndex = Mathf.Clamp(_selectedTabIndex, 0, _tabs.Length - 1);
        }

        private GUIStyle GetSidebarButtonStyle()
        {
            if (_sidebarButtonStyle == null)
            {
                GUIStyle baseStyle = GUI.skin.FindStyle("LargeButton") ?? GUI.skin.button;
                _sidebarButtonStyle = new GUIStyle(baseStyle);
            }

            return _sidebarButtonStyle;
        }

        private GUIStyle GetContentAreaStyle()
        {
            if (_contentAreaStyle == null)
            {
                _contentAreaStyle = new GUIStyle
                {
                    padding = new RectOffset(14, 14, 12, 12)
                };
            }

            return _contentAreaStyle;
        }
    }
}
