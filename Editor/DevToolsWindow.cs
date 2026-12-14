using UnityEditor;
using UnityEngine;

namespace PNAD.DevTools.Editor
{
    public class DevToolsWindow : EditorWindow
    {
        private const string WINDOW_TITLE = "PNAD DevTools";
        private const string SIDEBAR_TITLE = "  " + WINDOW_TITLE;
        private const float SIDEBAR_WIDTH = 200f;
        private const float TAB_BUTTON_HEIGHT = 38f;
        private static readonly Vector2 MinWindowSize = new Vector2(750f, 500f);
        private static readonly Color DarkDividerColor = new Color(0.12f, 0.12f, 0.12f, 1f);
        private static readonly Color LightDividerColor = new Color(0.6f, 0.6f, 0.6f, 1f);

        // Giữ lại tab đang chọn qua các lần Domain Reload (recompile script / import package)
        [SerializeField] private int _selectedTabIndex;

        private IDevToolsTab[] _tabs;
        private string[] _tabNames;
        private int _activeTabIndex = -1;
        private int _pendingTabIndex = -1;
        private bool _isTabsActive;
        private Vector2 _sidebarScrollPos;
        private GUIStyle _sidebarButtonStyle;
        private GUIStyle _contentAreaStyle;
        private bool _cachedProSkin;

        // Mở cửa sổ từ Menu Bar
        [MenuItem("Tools/PNAD DevTools")]
        public static void ShowWindow()
        {
            DevToolsWindow window = GetWindow<DevToolsWindow>(WINDOW_TITLE);
            window.minSize = MinWindowSize;
        }

        private void OnEnable()
        {
            EnsureTabsActivated();
        }

        private void OnDisable()
        {
            DeactivateTabs();
            _pendingTabIndex = -1;
            _sidebarButtonStyle = null;
            _contentAreaStyle = null;
        }

        private void Update()
        {
            if (!_isTabsActive || _tabs == null) return;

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
            EnsureTabsActivated();
            if (_tabs == null || _tabs.Length == 0) return;

            ClampSelectedTabIndex();
            ApplyPendingTabSwitchIfLayout();
            SyncActiveTabIfNeeded();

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
                GUILayout.Label(SIDEBAR_TITLE, EditorStyles.boldLabel);
                GUILayout.Space(10f);

                using (var scrollScope = new EditorGUILayout.ScrollViewScope(_sidebarScrollPos))
                {
                    _sidebarScrollPos = scrollScope.scrollPosition;

                    int nextTabIndex = GUILayout.SelectionGrid(
                        _selectedTabIndex,
                        _tabNames,
                        1,
                        GetSidebarButtonStyle(),
                        GUILayout.Height(_tabNames.Length * TAB_BUTTON_HEIGHT)
                    );

                    if (nextTabIndex != _selectedTabIndex)
                    {
                        _pendingTabIndex = nextTabIndex;
                        Repaint();
                    }
                }
            }
        }

        // Đường vạch kẻ đứng phân cách 2 cột (tự thích ứng Dark/Light skin)
        private static void DrawVerticalDivider()
        {
            Rect dividerRect = GUILayoutUtility.GetRect(1f, 1f, GUILayout.Width(1f), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                Color dividerColor = EditorGUIUtility.isProSkin ? DarkDividerColor : LightDividerColor;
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

        private void EnsureTabsCreated()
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

        private void EnsureTabsActivated()
        {
            EnsureTabsCreated();
            if (_isTabsActive || _tabs == null || _tabs.Length == 0) return;

            _isTabsActive = true;
            ClampSelectedTabIndex();

            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].OnEnable();
            }

            _activeTabIndex = _selectedTabIndex;
            _tabs[_activeTabIndex].OnSelected();
        }

        private void DeactivateTabs()
        {
            if (!_isTabsActive || _tabs == null) return;

            if (_activeTabIndex >= 0 && _activeTabIndex < _tabs.Length)
            {
                _tabs[_activeTabIndex].OnDeselected();
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].OnDisable();
            }

            _activeTabIndex = -1;
            _isTabsActive = false;
        }

        private void ApplyPendingTabSwitchIfLayout()
        {
            if (_pendingTabIndex < 0 || Event.current.type != EventType.Layout) return;

            int nextTabIndex = _pendingTabIndex;
            _pendingTabIndex = -1;
            SwitchTab(nextTabIndex);
        }

        private void SyncActiveTabIfNeeded()
        {
            if (_activeTabIndex != _selectedTabIndex)
            {
                SwitchTab(_selectedTabIndex);
            }
        }

        private void SwitchTab(int nextTabIndex)
        {
            if (_tabs == null || _tabs.Length == 0) return;

            nextTabIndex = Mathf.Clamp(nextTabIndex, 0, _tabs.Length - 1);
            if (nextTabIndex == _selectedTabIndex && _activeTabIndex == nextTabIndex) return;

            if (_activeTabIndex >= 0 && _activeTabIndex < _tabs.Length)
            {
                _tabs[_activeTabIndex].OnDeselected();
            }

            _selectedTabIndex = nextTabIndex;
            _activeTabIndex = nextTabIndex;
            _tabs[_activeTabIndex].OnSelected();

            GUI.FocusControl(null);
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
            bool isProSkin = EditorGUIUtility.isProSkin;
            if (_sidebarButtonStyle == null || _cachedProSkin != isProSkin)
            {
                GUIStyle baseStyle = GUI.skin.FindStyle("LargeButton") ?? GUI.skin.button;
                _sidebarButtonStyle = new GUIStyle(baseStyle);
                _cachedProSkin = isProSkin;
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
