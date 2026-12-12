namespace PNAD.DevTools.Editor
{
    /// <summary>
    /// Interface chung cho các tab hiển thị trong <see cref="DevToolsWindow"/>.
    /// </summary>
    internal interface IDevToolsTab
    {
        /// <summary>
        /// Tên hiển thị trên Sidebar và tiêu đề khu vực nội dung.
        /// </summary>
        string Title { get; }

        /// <summary>
        /// Vẽ giao diện IMGUI của tab.
        /// </summary>
        void OnGUI();

        /// <summary>
        /// Cập nhật trạng thái nền của tab (ví dụ: poll tác vụ UPM).
        /// Trả về true nếu dữ liệu UI thay đổi và cửa sổ cần Repaint.
        /// </summary>
        bool OnUpdate();
    }
}
