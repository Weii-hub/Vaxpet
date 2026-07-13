
        $(document).ready(function () {
            var token = $('input[name="__RequestVerificationToken"]').val();

        // Xử lý đổi quyền (Role)
        $('.role-select').on('change', function () {
                var selectElement = $(this); // Lưu lại element đang thay đổi
        var userId = selectElement.data('userid');
        var roleId = selectElement.val();

            $.post('@Url.Action("ChangeRole", "Admin")', {
                __RequestVerificationToken: token,
                userId: userId,
                roleId: roleId
            }, function (res) {
                if (res.success) {
                    alert('Đã cập nhật quyền thành công!'); // Dùng alert để thấy ngay kết quả
                } else {
                    alert('Cập nhật thất bại!');
                }
            }).fail(function () {
                alert('Không thể kết nối đến server!'); // Nếu cái này hiện lên, tức là URL sai
            });

        // Xử lý đổi trạng thái (Toggle Status) - giữ nguyên
        $('.toggle-btn').on('click', function () {
                var btn = $(this);
        var userId = btn.data('userid');

        $.post('@Url.Action("ToggleStatus", "Admin")', {
            __RequestVerificationToken: token,
        userId: userId
                }, function (res) {
                    if (res.success) {
                        var badge = $('#status-' + userId);
        badge.text(res.newStatus).toggleClass('bg-success bg-danger');
                    }
                });
            });
        });
