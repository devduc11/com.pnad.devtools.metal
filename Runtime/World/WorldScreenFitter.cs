using System;
using UnityEngine;

namespace PNAD.DevTools.World
{
    /// <summary>
    /// Component tự động căn chỉnh vị trí (trục Y) và tỉ lệ của GameObject trong World Space
    /// theo SafeArea và tỉ lệ đa màn hình (tai thỏ, màn hình dài 19.5:9 / 20:9, tablet 4:3...).
    /// Hỗ trợ Camera Orthographic, chuyển đổi đúng không gian khi object có parent scale/rotation,
    /// và tự động cập nhật khi màn hình hoặc thông số Camera thay đổi.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("PNAD/World Screen Fitter")]
    public class WorldScreenFitter : MonoBehaviour
    {
        private const float DEFAULT_REFERENCE_ASPECT = 9f / 16f;
        private const float POSITION_EPSILON_SQR = 0.000001f;
        private const float SCALE_EPSILON = 0.0001f;
        private const float CAMERA_CHANGE_EPSILON = 0.0001f;

#if UNITY_EDITOR
        private static readonly Color GizmoSafeAreaColor = new Color(0.2f, 0.9f, 1f, 0.75f);
        private static readonly Color GizmoUIBoundColor = new Color(1f, 0.75f, 0.15f, 0.9f);
        private static readonly Color GizmoMinWidthColor = new Color(1f, 0.3f, 0.85f, 0.85f);
#endif

        [Header("Reference Screen Settings")]
        [Tooltip("Độ phân giải chuẩn lúc thiết kế Scene (mặc định 1080x1920 - 9:16)")]
        [SerializeField] private Vector2 _referenceResolution = new Vector2(1080f, 1920f);

        [Header("Safe Area & UI Header/Footer Settings")]
        [Tooltip("Tự động dịch chuyển để tránh vùng SafeArea phía trên và UI Header")]
        [SerializeField] private bool _conformTop = true;

        [Tooltip("Tự động giới hạn để không chạm vùng SafeArea phía dưới và UI Footer")]
        [SerializeField] private bool _conformBottom = true;

        [Tooltip("Đồng bộ với UI dùng AspectRatioFitter (FitInParent) ở vùng Header / Footer")]
        [SerializeField] private bool _syncWithUIAspectFitter = true;

        [Tooltip("Tỉ lệ chiều cao vùng UI Header phía trên tính từ đỉnh SafeArea (0.112 ~ 215px / 1920px)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float _topUIHeightRatio = 0.112f;

        [Tooltip("Tỉ lệ chiều cao vùng UI Footer phía dưới tính từ đáy SafeArea (0.202 ~ 388px / 1920px)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float _bottomUIHeightRatio = 0.202f;

        [Tooltip("Khoảng đệm World Y cộng thêm dưới UI Header để tránh chạm viền")]
        [Min(0f)]
        [SerializeField] private float _extraTopPadding = 0f;

        [Tooltip("Khoảng hở sẵn có (World Y) tới UI Footer ở màn hình chuẩn, cho phép dịch xuống tối đa trước khi chạm Footer")]
        [Min(0f)]
        [SerializeField] private float _maxDownwardBuffer = 0.48f;

        [Header("Narrow Screen Auto-Scale")]
        [Tooltip("Tự động thu nhỏ đều GameObject nếu bề ngang SafeArea hẹp hơn kích thước tối thiểu")]
        [SerializeField] private bool _autoScaleOnNarrowScreen = false;

        [Tooltip("Bề ngang World Space tối thiểu của nội dung (nếu SafeArea hẹp hơn mức này sẽ tự co scale)")]
        [Min(0f)]
        [SerializeField] private float _minContentWorldWidth = 4.4f;

        [Header("Debug")]
        [Tooltip("Hiển thị khung SafeArea, biên Header/Footer và bề ngang tối thiểu trong Scene View khi chọn object")]
#pragma warning disable CS0414
        [SerializeField] private bool _drawGizmos = true;
#pragma warning restore CS0414

        private Vector3 _initialLocalPosition;
        private Vector3 _initialLocalScale;
        private bool _isInitialized;
        private bool _hasAppliedOnce;

        private Camera _lastCamera;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;
        private float _lastOrthoSize;
        private float _lastCameraAspect;

        private float _currentYOffset;
        private Vector3 _currentWorldOffset;
        private float _currentScaleFactor = 1f;

        /// <summary>
        /// Sự kiện phát ra mỗi khi vị trí World của GameObject được dịch chuyển (truyền vào vector độ lệch World Space so với vị trí trước đó).
        /// </summary>
        public event Action<Vector3> OnPositionShifted;

        /// <summary>
        /// Sự kiện phát ra mỗi khi hệ số scale tự động cho màn hình hẹp thay đổi.
        /// </summary>
        public event Action<float> OnScaleChanged;

        /// <summary>
        /// Tổng độ lệch trục Y (World Space) hiện tại so với vị trí gốc.
        /// </summary>
        public float CurrentYOffset => _currentYOffset;

        /// <summary>
        /// Tổng vector độ lệch (World Space) hiện tại so với vị trí gốc.
        /// </summary>
        public Vector3 CurrentWorldOffset => _currentWorldOffset;

        /// <summary>
        /// Hệ số co tỉ lệ hiện tại (1 = nguyên bản, &lt; 1 khi màn hình hẹp hơn _minContentWorldWidth).
        /// </summary>
        public float CurrentScaleFactor => _currentScaleFactor;

        /// <summary>
        /// Cho biết component đã lưu trạng thái gốc hay chưa.
        /// </summary>
        public bool IsInitialized => _isInitialized;

        private readonly struct FitMetrics
        {
            public readonly float SafeLeftWorldX;
            public readonly float SafeRightWorldX;
            public readonly float SafeBottomWorldY;
            public readonly float SafeTopWorldY;
            public readonly float ActualTopUIBottomY;
            public readonly float ActualBottomUITopY;
            public readonly float ScaleFactor;
            public readonly float TargetYOffset;

            public FitMetrics(
                float safeLeftWorldX,
                float safeRightWorldX,
                float safeBottomWorldY,
                float safeTopWorldY,
                float actualTopUIBottomY,
                float actualBottomUITopY,
                float scaleFactor,
                float targetYOffset)
            {
                SafeLeftWorldX = safeLeftWorldX;
                SafeRightWorldX = safeRightWorldX;
                SafeBottomWorldY = safeBottomWorldY;
                SafeTopWorldY = safeTopWorldY;
                ActualTopUIBottomY = actualTopUIBottomY;
                ActualBottomUITopY = actualBottomUITopY;
                ScaleFactor = scaleFactor;
                TargetYOffset = targetYOffset;
            }
        }

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            Refresh(force: true);
        }

        private void Update()
        {
            Refresh(force: false);
        }

        /// <summary>
        /// Kiểm tra và cập nhật lại vị trí / tỉ lệ của GameObject theo màn hình và Camera hiện tại.
        /// </summary>
        public void Refresh(bool force = false)
        {
            InitializeIfNeeded();

            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            float orthoSize = cam.orthographicSize;
            float cameraAspect = IsValidPositive(cam.aspect)
                ? cam.aspect
                : (float)Screen.width / Screen.height;

            if (!force
                && _hasAppliedOnce
                && cam == _lastCamera
                && safeArea == _lastSafeArea
                && Screen.width == _lastScreenSize.x
                && Screen.height == _lastScreenSize.y
                && Screen.orientation == _lastOrientation
                && Mathf.Abs(orthoSize - _lastOrthoSize) <= CAMERA_CHANGE_EPSILON
                && Mathf.Abs(cameraAspect - _lastCameraAspect) <= CAMERA_CHANGE_EPSILON)
            {
                return;
            }

            if (!TryCalculateFitMetrics(cam, safeArea, Screen.width, Screen.height, out FitMetrics metrics))
            {
                return;
            }

            _hasAppliedOnce = true;
            _lastCamera = cam;
            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _lastOrientation = Screen.orientation;
            _lastOrthoSize = orthoSize;
            _lastCameraAspect = cameraAspect;

            ApplyMetrics(metrics);
        }

        /// <summary>
        /// Cập nhật động tỉ lệ chiều cao vùng UI Header / Footer tại runtime (ví dụ đồng bộ từ UIManager).
        /// </summary>
        public void SetUIRatios(float topUIHeightRatio, float bottomUIHeightRatio, bool refreshImmediately = true)
        {
            _topUIHeightRatio = Mathf.Clamp(SanitizeFinite(topUIHeightRatio, 0f), 0f, 0.5f);
            _bottomUIHeightRatio = Mathf.Clamp(SanitizeFinite(bottomUIHeightRatio, 0f), 0f, 0.5f);

            if (refreshImmediately && isActiveAndEnabled)
            {
                Refresh(force: true);
            }
        }

        /// <summary>
        /// Ghi nhận lại vị trí và tỉ lệ local hiện tại làm trạng thái gốc mới.
        /// Dùng khi code bên ngoài thay đổi vị trí/scale cơ bản của GameObject tại runtime.
        /// </summary>
        public void RecaptureInitialTransform(bool refreshImmediately = true)
        {
            _initialLocalPosition = transform.localPosition;
            _initialLocalScale = transform.localScale;
            _currentYOffset = 0f;
            _currentWorldOffset = Vector3.zero;
            _currentScaleFactor = 1f;
            _isInitialized = true;
            _hasAppliedOnce = false;

            if (refreshImmediately && isActiveAndEnabled)
            {
                Refresh(force: true);
            }
        }

        /// <summary>
        /// Khôi phục GameObject về vị trí và tỉ lệ local gốc trước khi căn chỉnh.
        /// </summary>
        public void RestoreInitialTransform()
        {
            if (!_isInitialized)
            {
                return;
            }

            transform.localPosition = _initialLocalPosition;
            transform.localScale = _initialLocalScale;
            _currentYOffset = 0f;
            _currentWorldOffset = Vector3.zero;
            _currentScaleFactor = 1f;
            _hasAppliedOnce = false;
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized)
            {
                return;
            }

            _initialLocalPosition = transform.localPosition;
            _initialLocalScale = transform.localScale;
            _isInitialized = true;
        }

        private bool TryCalculateFitMetrics(
            Camera cam,
            Rect safeArea,
            float screenWidth,
            float screenHeight,
            out FitMetrics metrics)
        {
            metrics = default;

            if (cam == null || !cam.orthographic)
            {
                return false;
            }

            if (!IsValidPositive(screenWidth) || !IsValidPositive(screenHeight))
            {
                return false;
            }

            if (!IsValidPositive(safeArea.width) || !IsValidPositive(safeArea.height))
            {
                return false;
            }

            float orthoSize = cam.orthographicSize;
            if (!IsValidPositive(orthoSize))
            {
                return false;
            }

            float anchorMinX = Mathf.Clamp01(safeArea.xMin / screenWidth);
            float anchorMaxX = Mathf.Clamp01(safeArea.xMax / screenWidth);
            float anchorMinY = Mathf.Clamp01(safeArea.yMin / screenHeight);
            float anchorMaxY = Mathf.Clamp01(safeArea.yMax / screenHeight);

            if (anchorMaxX <= anchorMinX || anchorMaxY <= anchorMinY)
            {
                return false;
            }

            Vector3 camPos = cam.transform.position;
            float cameraAspect = IsValidPositive(cam.aspect)
                ? cam.aspect
                : screenWidth / screenHeight;

            float screenWorldHeight = orthoSize * 2f;
            float screenWorldWidth = screenWorldHeight * cameraAspect;
            float screenLeftWorldX = camPos.x - screenWorldWidth * 0.5f;
            float screenBottomWorldY = camPos.y - orthoSize;
            float screenTopWorldY = camPos.y + orthoSize;

            float safeLeftWorldX = screenLeftWorldX + screenWorldWidth * anchorMinX;
            float safeRightWorldX = screenLeftWorldX + screenWorldWidth * anchorMaxX;
            float safeBottomWorldY = screenBottomWorldY + screenWorldHeight * (_conformBottom ? anchorMinY : 0f);
            float safeTopWorldY = screenBottomWorldY + screenWorldHeight * (_conformTop ? anchorMaxY : 1f);

            float safeWorldWidth = safeRightWorldX - safeLeftWorldX;
            float safeWorldHeight = safeTopWorldY - safeBottomWorldY;

            if (!IsValidPositive(safeWorldWidth) || !IsValidPositive(safeWorldHeight))
            {
                return false;
            }

            // 1. Tự động co scale nếu bề ngang vùng an toàn hẹp hơn kích thước nội dung tối thiểu
            float scaleFactor = 1f;
            float minContentWidth = SanitizeNonNegative(_minContentWorldWidth);
            if (_autoScaleOnNarrowScreen && IsValidPositive(minContentWidth) && safeWorldWidth < minContentWidth)
            {
                scaleFactor = safeWorldWidth / minContentWidth;
            }

            // 2. Tính độ dịch của biên dưới UI Header và biên trên UI Footer so với màn hình chuẩn
            float refAspect = IsValidPositive(_referenceResolution.x) && IsValidPositive(_referenceResolution.y)
                ? _referenceResolution.x / _referenceResolution.y
                : DEFAULT_REFERENCE_ASPECT;

            float topRatio = Mathf.Clamp(SanitizeFinite(_topUIHeightRatio, 0f), 0f, 0.5f);
            float bottomRatio = Mathf.Clamp(SanitizeFinite(_bottomUIHeightRatio, 0f), 0f, 0.5f);

            float refFitterHeight = screenWorldHeight;
            float actualFitterHeight = _syncWithUIAspectFitter
                ? Mathf.Min(safeWorldHeight, safeWorldWidth / refAspect)
                : safeWorldHeight;

            float refTopUIBottomY = screenTopWorldY - topRatio * refFitterHeight;
            float actualTopUIBottomY = safeTopWorldY - topRatio * actualFitterHeight;

            float refBottomUITopY = screenBottomWorldY + bottomRatio * refFitterHeight;
            float actualBottomUITopY = safeBottomWorldY + bottomRatio * actualFitterHeight;

            float deltaTopY = actualTopUIBottomY - refTopUIBottomY;
            float deltaBottomY = actualBottomUITopY - refBottomUITopY;

            float extraTopPadding = SanitizeNonNegative(_extraTopPadding);
            float maxDownwardBuffer = SanitizeNonNegative(_maxDownwardBuffer);

            float maxYOffset = _conformTop ? (deltaTopY - extraTopPadding) : float.PositiveInfinity;
            float minYOffset = _conformBottom ? (deltaBottomY - maxDownwardBuffer) : float.NegativeInfinity;

            float targetYOffset;
            if (_conformTop && _conformBottom && maxYOffset < minYOffset)
            {
                targetYOffset = (maxYOffset + minYOffset) * 0.5f;
            }
            else
            {
                targetYOffset = Mathf.Clamp(0f, minYOffset, maxYOffset);
            }

            if (!IsFinite(targetYOffset))
            {
                targetYOffset = 0f;
            }

            metrics = new FitMetrics(
                safeLeftWorldX,
                safeRightWorldX,
                safeBottomWorldY,
                safeTopWorldY,
                actualTopUIBottomY,
                actualBottomUITopY,
                scaleFactor,
                targetYOffset
            );

            return true;
        }

        private void ApplyMetrics(FitMetrics metrics)
        {
            float previousScaleFactor = _currentScaleFactor;
            Vector3 targetLocalScale = _initialLocalScale * metrics.ScaleFactor;
            bool scaleChanged = Mathf.Abs(metrics.ScaleFactor - previousScaleFactor) > SCALE_EPSILON
                || (transform.localScale - targetLocalScale).sqrMagnitude > POSITION_EPSILON_SQR;

            if (scaleChanged)
            {
                transform.localScale = targetLocalScale;
                _currentScaleFactor = metrics.ScaleFactor;
            }

            Vector3 oldWorldPos = transform.position;
            Vector3 worldOffset = new Vector3(0f, metrics.TargetYOffset, 0f);
            Vector3 targetLocalPos = ComputeTargetLocalPosition(worldOffset);

            bool positionChanged = (transform.localPosition - targetLocalPos).sqrMagnitude > POSITION_EPSILON_SQR;
            if (positionChanged)
            {
                transform.localPosition = targetLocalPos;
            }

            _currentYOffset = metrics.TargetYOffset;
            _currentWorldOffset = worldOffset;

            if (scaleChanged)
            {
                OnScaleChanged?.Invoke(_currentScaleFactor);
            }

            if (positionChanged)
            {
                Vector3 deltaWorldPos = transform.position - oldWorldPos;
                if (deltaWorldPos.sqrMagnitude > POSITION_EPSILON_SQR)
                {
                    OnPositionShifted?.Invoke(deltaWorldPos);
                }
            }
        }

        private Vector3 ComputeTargetLocalPosition(Vector3 worldOffset)
        {
            Transform parent = transform.parent;
            if (parent == null)
            {
                return _initialLocalPosition + worldOffset;
            }

            Vector3 baseWorldPos = parent.TransformPoint(_initialLocalPosition);
            Vector3 convertedLocalPos = parent.InverseTransformPoint(baseWorldPos + worldOffset);
            return IsFinite(convertedLocalPos)
                ? convertedLocalPos
                : _initialLocalPosition + worldOffset;
        }

        private static bool IsValidPositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        private static float SanitizeFinite(float value, float fallback)
        {
            return IsFinite(value) ? value : fallback;
        }

        private static float SanitizeNonNegative(float value)
        {
            return IsFinite(value) ? Mathf.Max(0f, value) : 0f;
        }

        private static Vector2 SanitizeReferenceResolution(Vector2 resolution)
        {
            float x = IsValidPositive(resolution.x) ? resolution.x : 1080f;
            float y = IsValidPositive(resolution.y) ? resolution.y : 1920f;
            return new Vector2(x, y);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _referenceResolution = SanitizeReferenceResolution(_referenceResolution);
            _topUIHeightRatio = Mathf.Clamp(SanitizeFinite(_topUIHeightRatio, 0.112f), 0f, 0.5f);
            _bottomUIHeightRatio = Mathf.Clamp(SanitizeFinite(_bottomUIHeightRatio, 0.202f), 0f, 0.5f);
            _extraTopPadding = SanitizeNonNegative(_extraTopPadding);
            _maxDownwardBuffer = SanitizeNonNegative(_maxDownwardBuffer);
            _minContentWorldWidth = SanitizeNonNegative(_minContentWorldWidth);

            if (Application.isPlaying && isActiveAndEnabled && _isInitialized)
            {
                Refresh(force: true);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!_drawGizmos)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic)
            {
                return;
            }

            float previewWidth;
            float previewHeight;
            Rect previewSafeArea;

            if (Application.isPlaying && _hasAppliedOnce && _lastScreenSize.x > 0 && _lastScreenSize.y > 0)
            {
                previewWidth = _lastScreenSize.x;
                previewHeight = _lastScreenSize.y;
                previewSafeArea = _lastSafeArea;
            }
            else
            {
                previewWidth = cam.pixelWidth > 0 ? cam.pixelWidth : _referenceResolution.x;
                previewHeight = cam.pixelHeight > 0 ? cam.pixelHeight : _referenceResolution.y;
                previewSafeArea = new Rect(0f, 0f, previewWidth, previewHeight);
            }

            if (!TryCalculateFitMetrics(cam, previewSafeArea, previewWidth, previewHeight, out FitMetrics metrics))
            {
                return;
            }

            float z = transform.position.z;
            Color previousColor = Gizmos.color;

            Gizmos.color = GizmoSafeAreaColor;
            Vector3 safeCenter = new Vector3(
                (metrics.SafeLeftWorldX + metrics.SafeRightWorldX) * 0.5f,
                (metrics.SafeBottomWorldY + metrics.SafeTopWorldY) * 0.5f,
                z
            );
            Vector3 safeSize = new Vector3(
                metrics.SafeRightWorldX - metrics.SafeLeftWorldX,
                metrics.SafeTopWorldY - metrics.SafeBottomWorldY,
                0f
            );
            Gizmos.DrawWireCube(safeCenter, safeSize);

            Gizmos.color = GizmoUIBoundColor;
            if (_conformTop)
            {
                Gizmos.DrawLine(
                    new Vector3(metrics.SafeLeftWorldX, metrics.ActualTopUIBottomY, z),
                    new Vector3(metrics.SafeRightWorldX, metrics.ActualTopUIBottomY, z)
                );
            }

            if (_conformBottom)
            {
                Gizmos.DrawLine(
                    new Vector3(metrics.SafeLeftWorldX, metrics.ActualBottomUITopY, z),
                    new Vector3(metrics.SafeRightWorldX, metrics.ActualBottomUITopY, z)
                );
            }

            if (_autoScaleOnNarrowScreen && IsValidPositive(_minContentWorldWidth))
            {
                Gizmos.color = GizmoMinWidthColor;
                float camX = cam.transform.position.x;
                float halfMinWidth = _minContentWorldWidth * 0.5f;
                Gizmos.DrawLine(
                    new Vector3(camX - halfMinWidth, metrics.SafeBottomWorldY, z),
                    new Vector3(camX - halfMinWidth, metrics.SafeTopWorldY, z)
                );
                Gizmos.DrawLine(
                    new Vector3(camX + halfMinWidth, metrics.SafeBottomWorldY, z),
                    new Vector3(camX + halfMinWidth, metrics.SafeTopWorldY, z)
                );
            }

            Gizmos.color = previousColor;
        }
#endif
    }
}
