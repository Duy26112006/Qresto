# Đặc tả phần 3 - Phục vụ, bếp, hủy món, sự cố và hỗ trợ

Phụ trách: **Võ Hữu Duy**

Sơ đồ liên quan: [Use case phục vụ/bếp](../so-do/13-use-case-phuc-vu-bep.png), [Trạng thái dòng món](../so-do/06-trang-thai-dong-mon.png) ,
[Hoạt động xử lý món](../so-do/09-hoat-dong-xu-ly-mon.png)

Mã nguồn chính: `Services/OrderItemService.cs`, `Services/SupportService.cs`, `Services/StaffBoardService.cs`, `Controllers/PhucVuController.cs`,
`Controllers/BepController.cs`, `Views/PhucVu/*`, `Views/Bep/*`, `Views/Shared/_Nut.cshtml`, `ViewModels/BoardViewModels.cs`, `ViewModels/ActionButton.cs`.

## 1. Luồng trạng thái dòng món

`ChoXacNhan -> ChoCheBien -> DangCheBien -> SanSangPhucVu -> DaPhucVu`, nhánh kết thúc khác: `BiTuChoi`, `DaHuy`.

| Thao tác | Ai làm | Từ trạng thái | Sang | Điều kiện thêm |
| --- | --- | --- | --- | --- |
| Xác nhận | Phục vụ, Quản lý | Chờ xác nhận | Chờ chế biến | Không có yêu cầu hủy chờ duyệt |
| Từ chối | Phục vụ, Quản lý | Chờ xác nhận | Bị từ chối | Bắt buộc lý do |
| Bắt đầu làm | Bếp, Quản lý | Chờ chế biến | Đang chế biến | Không có yêu cầu hủy chờ duyệt, không có sự cố |
| Báo xong | Bếp, Quản lý | Đang chế biến | Sẵn sàng phục vụ | Không có sự cố |
| Hoàn tác | Bếp, Quản lý | Sẵn sàng phục vụ | Đang chế biến | Bắt buộc lý do, giữ nguyên giờ xác nhận |
| Đã giao | Phục vụ, Quản lý | Sẵn sàng phục vụ | Đã phục vụ | Không có sự cố |
| Hủy trực tiếp | Phục vụ, Quản lý | Chờ xác nhận, Chờ chế biến | Đã hủy | Bắt buộc lý do |
| Hủy ngoại lệ | Chỉ Quản lý | Đang chế biến, Sẵn sàng phục vụ | Đã hủy | Bắt buộc lý do |

Món Đã phục vụ, Bị từ chối, Đã hủy không đổi trạng thái được nữa.

## 2. Kiểm tra khi thao tác (`OrderItemService.ChangeAsync`)

Mỗi thao tác của nhân viên đi qua cùng một hàm:

1. Mở giao dịch, đọc dòng món kèm đơn, phiên và yêu cầu hủy.
2. So `Version` của dòng với số màn hình gửi lên. Khác nhau nghĩa là người khác vừa sửa, trả lỗi để màn hình tải lại.
3. Kiểm tra phiên còn hoạt động.
4. Kiểm tra vai trò và trạng thái theo bảng ở mục 1.
5. Đổi trạng thái, ghi thời điểm, tăng `Version` của dòng và `PaymentVersion` của phiên.
6. Ghi `ActivityLog` (ai làm, từ trạng thái nào sang trạng thái nào, lý do).
7. Lưu, commit, rồi báo SignalR để màn hình phục vụ, bếp, quản lý tải lại.

`Version` còn được khai báo là concurrency token trong EF Core nên lớp CSDL cũng chặn hai lệnh cập nhật chồng nhau.

## 3. Đặc tả - Khách yêu cầu hủy món

| Mục | Nội dung |
| --- | --- |
| Tác nhân | Khách |
| Tiền điều kiện | Phiên còn hoạt động (Đang phục vụ hoặc Chờ thanh toán), trình duyệt có quyền với phiên |
| Điều kiện | Dòng do chính trình duyệt này gửi (`Order.GuestKey`), đang Chờ xác nhận hoặc Chờ chế biến, chưa có yêu cầu hủy chờ duyệt, có lý do <= 300 ký tự |
| Kết quả | Tạo `CancelRequest` ở Chờ duyệt. Trong lúc chờ: không xác nhận và không bắt đầu làm dòng đó được. |

Phục vụ/quản lý xử lý:

- **Duyệt**: dòng sang Đã hủy, `CancelReason` = "Khách yêu cầu: ...".
- **Không duyệt**: ghi chú cho khách, dòng tiếp tục được xử lý.

Khách thử hủy dòng của người khác thì bị từ chối (`NotAllowed`), nhưng vẫn xem được danh sách món chung của bàn.

## 4. Sự cố món

- Bếp báo sự cố khi món ở Chờ chế biến, Đang chế biến hoặc Sẵn sàng phục vụ, bắt buộc nhập nội dung (ví dụ "hết sườn").
- Sự cố là **cờ** `HasIncident` trên dòng, không phải trạng thái mới. Món giữ trạng thái hiện tại.
- Khi còn sự cố: không bắt đầu làm, không báo xong, không giao, không chốt thu tiền.
- Phục vụ/quản lý xử lý: **giải quyết** (ghi cách xử lý, món làm tiếp) hoặc **hủy món** theo quyền ở mục 1. Hủy món thì cờ sự cố tự tắt.

## 5. Hỗ trợ tại bàn

- Khách chọn **Gọi nhân viên** hoặc **Xin dụng cụ**.
- Không tạo thêm yêu cầu cùng loại khi yêu cầu trước còn mở trong phiên (nút trên trang khách cũng bị khóa).
- Phục vụ: Tiếp nhận -> Hoàn tất. Khi phiên kết thúc, các yêu cầu còn mở được đóng luôn.

## 6. Màn hình

**Phục vụ** (`/PhucVu`): khu "Cần xử lý ngay" (hỗ trợ, yêu cầu hủy, sự cố), "Món chờ xác nhận" nhóm theo đơn, "Món sẵn sàng - mang ra bàn",
"Bàn chờ thanh toán" và sơ đồ bàn. Bật tùy chọn âm thanh để nghe tiếng bíp khi có đơn mới.

**Bếp** (`/Bep`): ba cột Chờ làm / Đang làm / Đã xong. Món xếp theo giờ xác nhận. Món quá `PrepTimeMinutes + 5` phút tính từ lúc xác nhận
có viền đỏ "chờ lâu". Phía dưới có bảng tình trạng món để báo Tạm hết / Bán lại.

Hai màn hình nhận thông báo SignalR và tải lại phần danh sách. Mất kết nối thì cứ 30 giây tự tải lại một lần.
Nút thao tác gửi bằng `fetch`. Nút cần lý do sẽ hiện hộp nhập trước khi gửi.
