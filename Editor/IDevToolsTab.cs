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
        /// Được gọi khi <see cref="DevToolsWindow"/> được kích hoạt.
        /// </summary>
        void OnEnable();

        /// <summary>
        /// Được gọi khi <see cref="DevToolsWindow"/> bị tắt hoặc trước Domain Reload để dọn tài nguyên.
        /// </summary>
        void OnDisable();

        /// <summary>
        /// Được gọi khi tab trở thành tab đang hiển thị.
        /// </summary>
        void OnSelected();

        /// <summary>
        /// Được gọi khi người dùng chuyển sang tab khác hoặc đóng cửa sổ.
        /// </summary>
        void OnDeselected();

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

    /// <summary>
    /// Lớp cơ sở mặc định cho các tab trong <see cref="DevToolsWindow"/>,
    /// giúp các tab chỉ cần override những lifecycle hook thực sự sử dụng.
    /// </summary>
    internal abstract class DevToolsTabBase : IDevToolsTab
    {
        public abstract string Title { get; }

        public virtual void OnEnable()
        {
        }

        public virtual void OnDisable()
        {
        }

        public virtual void OnSelected()
        {
        }

        public virtual void OnDeselected()
        {
        }

        public abstract void OnGUI();

        public virtual bool OnUpdate()
        {
            return false;
        }
    }
}
