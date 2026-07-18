function openVaccineModal(data = null) {
    const modal = $("#vaccineModal");
    const form = $("#vaccineForm");

    if (data && data.Id) {
        $("#modalTitle").text("Cập nhật Vắc-xin");
        form.find('input[name="Id"]').val(data.Id);
        form.find('input[name="VaccineName"]').val(data.VaccineName);
        form.find('input[name="DiseaseTarget"]').val(data.DiseaseTarget);
        form.find('input[name="Manufacturer"]').val(data.Manufacturer);
        form.find('input[name="RecommendedInterval"]').val(data.RecommendedInterval);
    } else {
        $("#modalTitle").text("Thêm Vắc-xin mới");
        form[0].reset();
        form.find('input[name="Id"]').val(0);
    }
    modal.modal("show");
}

// Xử lý gửi form
$("#vaccineForm").submit(function (e) {
    e.preventDefault();

    $.ajax({
        url: '/Admin/SaveVaccine', // Trỏ đến Action SaveVaccine trong AdminController
        type: 'POST',
        data: $(this).serialize(),
        success: function (res) {
            if (res.success) {
                location.reload(); // Tải lại trang để cập nhật danh sách
            } else {
                alert(res.message || "Lỗi lưu dữ liệu!");
            }
        }
    });
});

function editVaccine(v) {
    openVaccineModal(v);
}