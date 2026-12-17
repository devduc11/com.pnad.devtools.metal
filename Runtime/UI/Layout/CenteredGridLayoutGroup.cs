using UnityEngine;
using UnityEngine.UI;

namespace PNAD.DevTools.UI
{
    [AddComponentMenu("Layout/Centered Grid Layout Group", 153)]
    public class CenteredGridLayoutGroup : LayoutGroup
    {
        [SerializeField]
        private Vector2 _baseCellSize = new Vector2(250f, 250f);

        [SerializeField]
        private Vector2 _spacing = new Vector2(45f, 45f);

        [SerializeField]
        private bool _scaleUpWhenFewItems = true;

        public Vector2 BaseCellSize
        {
            get => _baseCellSize;
            set => SetProperty(ref _baseCellSize, SanitizeCellSize(value));
        }

        public Vector2 Spacing
        {
            get => _spacing;
            set => SetProperty(ref _spacing, SanitizeSpacing(value));
        }

        public bool ScaleUpWhenFewItems
        {
            get => _scaleUpWhenFewItems;
            set => SetProperty(ref _scaleUpWhenFewItems, value);
        }

        protected CenteredGridLayoutGroup()
        {
            m_ChildAlignment = TextAnchor.MiddleCenter;
        }

#if UNITY_EDITOR
        protected override void Reset()
        {
            base.Reset();
            m_ChildAlignment = TextAnchor.MiddleCenter;
            m_Padding = new RectOffset(40, 40, 40, 40);
            _baseCellSize = new Vector2(250f, 250f);
            _spacing = new Vector2(45f, 45f);
            _scaleUpWhenFewItems = true;
        }

        protected override void OnValidate()
        {
            _baseCellSize = SanitizeCellSize(_baseCellSize);
            _spacing = SanitizeSpacing(_spacing);
            base.OnValidate();
        }
#endif

        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();

            int activeCount = rectChildren.Count;
            if (activeCount == 0 || !IsValidPositive(_baseCellSize.x))
            {
                SetLayoutInputForAxis(padding.horizontal, padding.horizontal, -1f, 0);
                return;
            }

            int maxColumns = GetMaxColumns(activeCount);
            float scaleMultiplier = GetScaleMultiplier(activeCount);
            float cellWidth = _baseCellSize.x * scaleMultiplier;
            float spacingX = SanitizeSpacing(_spacing).x;
            float preferredWidth = padding.horizontal + maxColumns * cellWidth + (maxColumns - 1) * spacingX;

            SetLayoutInputForAxis(padding.horizontal, preferredWidth, -1f, 0);
        }

        public override void CalculateLayoutInputVertical()
        {
            int activeCount = rectChildren.Count;
            if (activeCount == 0 || !IsValidPositive(_baseCellSize.y))
            {
                SetLayoutInputForAxis(padding.vertical, padding.vertical, -1f, 1);
                return;
            }

            int maxColumns = GetMaxColumns(activeCount);
            int rowCount = Mathf.CeilToInt((float)activeCount / maxColumns);
            float scaleMultiplier = GetScaleMultiplier(activeCount);
            float cellHeight = _baseCellSize.y * scaleMultiplier;
            float spacingY = SanitizeSpacing(_spacing).y;
            float preferredHeight = padding.vertical + rowCount * cellHeight + (rowCount - 1) * spacingY;

            SetLayoutInputForAxis(padding.vertical, preferredHeight, -1f, 1);
        }

        public override void SetLayoutHorizontal()
        {
            SetCellsAlongAxis(0);
        }

        public override void SetLayoutVertical()
        {
            SetCellsAlongAxis(1);
        }

        private void SetCellsAlongAxis(int axis)
        {
            if (!TryCalculateLayout(out int maxColumns, out int rowCount, out Vector2 cellSize, out Vector2 spacing))
            {
                return;
            }

            int activeCount = rectChildren.Count;
            float totalHeight = rowCount * cellSize.y + (rowCount - 1) * spacing.y;
            float startY = GetStartOffset(1, totalHeight);

            int itemIndex = 0;
            for (int row = 0; row < rowCount; row++)
            {
                int itemsInRow = Mathf.Min(maxColumns, activeCount - row * maxColumns);
                float rowWidth = itemsInRow * cellSize.x + (itemsInRow - 1) * spacing.x;
                float startX = GetStartOffset(0, rowWidth);
                float y = startY + row * (cellSize.y + spacing.y);

                for (int col = 0; col < itemsInRow; col++)
                {
                    float x = startX + col * (cellSize.x + spacing.x);
                    RectTransform item = rectChildren[itemIndex++];

                    SetChildAlongAxis(item, 0, x, cellSize.x);
                    if (axis == 1)
                    {
                        SetChildAlongAxis(item, 1, y, cellSize.y);
                    }
                }
            }
        }

        private bool TryCalculateLayout(
            out int maxColumns,
            out int rowCount,
            out Vector2 cellSize,
            out Vector2 spacing)
        {
            maxColumns = 0;
            rowCount = 0;
            cellSize = Vector2.zero;
            spacing = Vector2.zero;

            int activeCount = rectChildren.Count;
            if (activeCount == 0)
            {
                return false;
            }

            if (!IsValidPositive(_baseCellSize.x) || !IsValidPositive(_baseCellSize.y))
            {
                return false;
            }

            Rect rect = rectTransform.rect;
            if (!IsValidPositive(rect.width) || !IsValidPositive(rect.height))
            {
                return false;
            }

            float availableWidth = rect.width - padding.horizontal;
            float availableHeight = rect.height - padding.vertical;
            if (!IsValidPositive(availableWidth) || !IsValidPositive(availableHeight))
            {
                return false;
            }

            maxColumns = GetMaxColumns(activeCount);
            rowCount = Mathf.CeilToInt((float)activeCount / maxColumns);

            float scaleMultiplier = GetScaleMultiplier(activeCount);
            cellSize = _baseCellSize * scaleMultiplier;
            spacing = SanitizeSpacing(_spacing);

            float totalGridWidth = maxColumns * cellSize.x + (maxColumns - 1) * spacing.x;
            float totalGridHeight = rowCount * cellSize.y + (rowCount - 1) * spacing.y;
            if (!IsValidPositive(totalGridWidth) || !IsValidPositive(totalGridHeight))
            {
                return false;
            }

            float fitScale = Mathf.Min(1f, availableWidth / totalGridWidth, availableHeight / totalGridHeight);
            if (!IsValidPositive(fitScale))
            {
                return false;
            }

            cellSize *= fitScale;
            spacing *= fitScale;
            return IsValidPositive(cellSize.x) && IsValidPositive(cellSize.y);
        }

        private int GetMaxColumns(int activeCount)
        {
            if (activeCount <= 3)
            {
                return activeCount;
            }

            if (activeCount == 4)
            {
                return 2;
            }

            if (activeCount <= 9)
            {
                return 3;
            }

            return Mathf.CeilToInt(Mathf.Sqrt(activeCount));
        }

        private float GetScaleMultiplier(int activeCount)
        {
            if (!_scaleUpWhenFewItems)
            {
                return 1f;
            }

            return activeCount switch
            {
                1 => 1.25f,
                2 => 1.1f,
                3 or 4 => 1.05f,
                _ => 1f
            };
        }

        private static bool IsValidPositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static Vector2 SanitizeCellSize(Vector2 size)
        {
            float x = float.IsNaN(size.x) || float.IsInfinity(size.x) ? 1f : Mathf.Max(1f, size.x);
            float y = float.IsNaN(size.y) || float.IsInfinity(size.y) ? 1f : Mathf.Max(1f, size.y);
            return new Vector2(x, y);
        }

        private static Vector2 SanitizeSpacing(Vector2 spacing)
        {
            float x = float.IsNaN(spacing.x) || float.IsInfinity(spacing.x) ? 0f : Mathf.Max(0f, spacing.x);
            float y = float.IsNaN(spacing.y) || float.IsInfinity(spacing.y) ? 0f : Mathf.Max(0f, spacing.y);
            return new Vector2(x, y);
        }
    }
}
