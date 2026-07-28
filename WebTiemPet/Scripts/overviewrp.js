$(document).ready(function () {
    var token = $('input[name="__RequestVerificationToken"]').val();

    // Xử lý đổi quyền (Role)
    $(document).on('change', '.role-select', function () {
        var selectElement = $(this);
        var userId = selectElement.data('userid');
        var roleId = selectElement.val();

        $.ajax({
            url: '/Admin/ChangeRole',
            type: 'POST',
            data: {
                __RequestVerificationToken: token,
                userId: userId,
                roleId: roleId
            },
            success: function (res) {
                if (res.success) {
                    alert('✅ Đã cập nhật quyền thành công!');
                } else {
                    alert('❌ Cập nhật thất bại: ' + (res.message || 'Lỗi hệ thống'));
                }
            },
            error: function (xhr) {
                alert('❌ Lỗi kết nối đến Server (' + xhr.status + ')!');
            }
        });
    });

    // Xử lý đổi trạng thái (Toggle Status)
    $(document).on('click', '.toggle-btn', function () {
        var btn = $(this);
        var userId = btn.data('userid');

        $.ajax({
            url: '/Admin/ToggleStatus',
            type: 'POST',
            data: {
                __RequestVerificationToken: token,
                userId: userId
            },
            success: function (res) {
                if (res.success) {
                    var badge = $('#status-' + userId);
                    badge.text(res.newStatus);
                    if (res.newStatus === 'ACTIVE') {
                        badge.removeClass('bg-danger').addClass('bg-success');
                    } else {
                        badge.removeClass('bg-success').addClass('bg-danger');
                    }
                    alert('✅ Thay đổi trạng thái tài khoản thành công!');
                } else {
                    alert('❌ Cập nhật trạng thái thất bại: ' + (res.message || 'Lỗi hệ thống'));
                }
            },
            error: function (xhr) {
                alert('❌ Lỗi kết nối đến Server (' + xhr.status + ')!');
            }
        });
    });
});