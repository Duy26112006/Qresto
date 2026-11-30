# Đặc tả phần 4 - Thanh toán, hóa đơn, báo cáo và tài khoản nhân viên

Phụ trách: **Chương Thị Ngọc Duyên**, Phối hợp: Khánh Duy (đóng phiên), Hữu Duy (trạng thái dòng món)

Sơ đồ liên quan: [Use case thanh toán/báo cáo](../so-do/14-use-case-thanh-toan-bao-cao.png), [Tuần tự thu tiền](../so-do/10-tuan-tu-thu-tien.png) ,
[ERD](../so-do/04-erd.png)

Mã nguồn chính: `Services/PaymentService.cs`, `Services/ReportService.cs`, `Services/StaffAccountService.cs`, `Controllers/ThanhToanController.cs`,
`Controllers/BaoCaoController.cs`, `Controllers/NhanVienController.cs`, `Controllers/QuanLyController.cs`, `Views/ThanhToan/*`, `Views/BaoCao/*`,
`Views/NhanVien/*`, `Views/QuanLy/*`, `ViewModels/PaymentSummary.cs`, `ViewModels/ReportViewModels.cs`.

## 1. Tạm tính

- Tiền VNĐ, số nguyên, giá cuối (chưa cộng thuế, phí).
- Tạm tính = Σ `UnitPrice x Quantity` của các dòng **đã xác nhận và còn tính tiền**: Chờ chế biến, Đang chế biến, Sẵn sàng phục vụ, Đã phục vụ.
- Dòng Chờ xác nhận hiện riêng ("chờ nhân viên xác nhận"), chưa cộng. Bị từ chối, Đã hủy không tính.
- Đơn giá lấy từ dòng món đã lưu lúc gửi, sửa giá thực đơn không ảnh hưởng.

## 2. Bắt đầu thanh toán

- Khách bấm **Yêu cầu thanh toán**, hoặc phục vụ/quản lý bấm **Bắt đầu thanh toán**.
- Cả hai chuyển phiên Đang phục vụ -> Chờ thanh toán, tăng `PaymentVersion`, khóa gửi món mới cho cả bàn.
- Khách vẫn xem món, tạm tính, gọi hỗ trợ, yêu cầu hủy món còn đủ điều kiện.
- Phục vụ/quản lý có thể **Cho gọi thêm** để chuyển về Đang phục vụ.

## 3. Điều kiện xác nhận đã thu tiền

Server kiểm tra lại toàn bộ **trong cùng giao dịch**. Sai một điều kiện là không ghi nhận.

| # | Điều kiện |
| --- | --- |
| 1 | Phiên đang Chờ thanh toán |
| 2 | Phiên chưa có hóa đơn |
| 3 | Có ít nhất một dòng Đã phục vụ |
| 4 | Các dòng còn lại đều Đã phục vụ, Đã hủy hoặc Bị từ chối |
| 5 | Không còn yêu cầu hủy Chờ duyệt |
| 6 | Không còn sự cố chưa giải quyết |
| 7 | Phương thức thanh toán hợp lệ (Tiền mặt / Chuyển khoản) |
| 8 | Tổng tiền và `PaymentVersion` màn hình gửi lên khớp dữ liệu hiện tại |

Màn hình tính tiền liệt kê từng lý do chưa thu được (ví dụ "Còn món chưa giao: Trà đào x2 (Sẵn sàng phục vụ)") và không hiện nút xác nhận.
Phiên không có món nào Đã phục vụ thì dùng **Hủy phiên không thu tiền** (đặc tả phần 1).

## 4. `PaymentVersion`

SQLite không có `rowversion` tự sinh như SQL Server, nên phiên có cột số nguyên `PaymentVersion` do ứng dụng tự tăng mỗi khi:
gửi đơn mới; dòng món đổi trạng thái, bị từ chối, bị hủy; yêu cầu hủy được tạo hoặc xử lý; sự cố được báo hoặc giải quyết;
phiên chuyển Chờ thanh toán hoặc được mở lại; phiên kết thúc.
Màn hình tính tiền giữ `total` và `version` trong form. Nếu lệch khi xác nhận thì báo
"Thông tin thanh toán đã thay đổi, vui lòng kiểm tra lại." và tải lại.

## 5. Quy trình chốt (`PaymentService.ConfirmAsync`)

1. `BEGIN IMMEDIATE`.
2. Đọc lại phiên, kiểm tra đã có hóa đơn chưa, đọc các dòng món và yêu cầu hủy.
3. Kiểm tra 8 điều kiện ở mục 3.
4. Tạo `Invoice` (phiên, tên bàn, tổng tiền, phương thức, thu ngân, thời điểm thu).
5. Sao chép `InvoiceItem` từ các dòng Đã phục vụ: tên món, số lượng, đơn giá, thành tiền.
6. Phiên -> Đã đóng, gọi `DiningSessionService.EndSessionAsync`: thu hồi quyền khách, đóng hỗ trợ còn mở, tăng `TurnVersion` của bàn.
7. Lưu và commit. Lỗi ở bất kỳ bước nào thì rollback toàn bộ.

## 6. Chống chốt trùng

- Các giao dịch ghi chạy lần lượt (SQLite `BEGIN IMMEDIATE`). Người bấm sau thấy phiên đã có hóa đơn và nhận thông báo lỗi.
- Lớp thứ hai: unique index trên `Invoices.DiningSessionId`. Nếu vẫn va chạm, người bấm sau nhận
  "Phiên này vừa được nhân viên khác xác nhận thu tiền."

## 7. Hóa đơn

- Là bản sao tại lúc thu tiền. `OrderItemId`, `MenuItemId` chỉ để truy vết, có thể null.
- Thành tiền = số lượng x đơn giá. Tổng = Σ thành tiền.
- Không có chức năng sửa/xóa hóa đơn. Trang hóa đơn in được (nút In).

## 8. Doanh thu và món bán chạy

- Chỉ tính hóa đơn đã thu. Phiên Đã hủy không có hóa đơn nên không tính.
- Doanh thu tính theo `PaidAt` (thời điểm thu tiền), không theo lúc gọi món. Xem theo ngày hoặc theo tháng trong khoảng thời gian chọn.
- Món bán chạy: cộng số lượng chi tiết hóa đơn, **nhóm theo món gốc** (`MenuItemId`), tên hiển thị lấy theo bản sao mới nhất.
  Cách này giải quyết câu hỏi để ngỏ ở giữa kỳ: đổi tên món giữa chừng vẫn tính chung một món.

## 9. Tra cứu

- **Hóa đơn**: lọc theo khoảng ngày, xem chi tiết và in lại.
- **Lịch sử phiên**: các phiên Đã đóng / Đã hủy, lọc theo ngày và bàn, mở chi tiết để xem từng dòng món và lịch sử xử lý.
- **Tổng quan**: doanh thu và số hóa đơn hôm nay, số bàn đang có khách, sơ đồ bàn.

## 10. Tài khoản nhân viên

- Quản lý tạo tài khoản (tên đăng nhập, họ tên, vai trò, mật khẩu), sửa họ tên/vai trò, khóa/mở khóa, đặt lại mật khẩu.
- Không xóa tài khoản để giữ liên kết với hóa đơn và lịch sử xử lý.
- Không tự khóa mình và không tự bỏ quyền quản lý của mình.
- Khóa hoặc đổi vai trò thì phiên đăng nhập cũ hết hiệu lực trong khoảng 1 phút.
