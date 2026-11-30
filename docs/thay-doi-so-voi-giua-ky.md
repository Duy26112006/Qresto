# Những điểm đã sửa so với bản thiết kế giữa kỳ

Bản giữa kỳ nằm ở các nhánh `docs/*`, `feature/*`, `sodo/*`. Khi triển khai, nhóm rà lại và sửa các điểm sau.

## Tên gọi thống nhất

| Giữa kỳ | Bản cuối | Lý do |
| --- | --- | --- |
| `BillingVersion` (ERD thực đơn) / `PaymentVersion` | `PaymentVersion` | Hai tên cho một cột |
| `SessionAccesses`, `GuestSessionAccess`, `GuestIdentity` | `GuestSessionAccess` với cột `GuestKey` | Bỏ lớp `GuestIdentity` riêng, định danh trình duyệt chỉ là một chuỗi trong cookie |
| `HoaDon.PhienPhucVuId`, `DongMonId`, `ThoiDiemThanhToan` (đặc tả thanh toán) | `Invoices.DiningSessionId`, `InvoiceItems.OrderItemId`, `Invoices.PaidAt` | Đặc tả dùng tên tiếng Việt, lược đồ lớp dùng tiếng Anh |
| `BillingController`, `BillingService` (tuần tự thanh toán) | `ThanhToanController`, `PaymentService` | Khớp code |
| `OrdersController`, `cart.js` (tuần tự gửi đơn) | `GoiMonController`, `goimon.js` | Khớp code |
| `StaffAccount` | `AppUser : IdentityUser` | Dùng Identity |

## Sơ đồ

- **Use case tổng thể**: đường nối Bếp - Đăng nhập cắt qua Khách, nhìn như khách phải đăng nhập. Đã vẽ lại, thêm tác nhân "Nhân viên"
  và quan hệ tổng quát hóa: Quản lý kế thừa Phục vụ và Bếp (đúng với nghiệp vụ "quản lý hỗ trợ công việc của phục vụ và bếp").
- **Use case phục vụ/bếp**: bỏ quan hệ «extend» sai giữa "Duyệt yêu cầu hủy" và "Xác nhận dòng món" (hai việc độc lập).
  Thay các đường nối chồng chéo từ Quản lý bằng tổng quát hóa.
- **Lược đồ lớp tổng thể**: bổ sung thuộc tính đúng với code (`TurnVersion`, `ContentHash`, `Version`, các cột sự cố, `CashierName`...),
  `Order` - `OrderItem` và `Invoice` - `InvoiceItem` là quan hệ hợp thành.
- **ERD**: gộp ERD từng phần thành một ERD chung, ghi rõ ràng buộc unique có điều kiện, check constraint, khóa ngoại.
- **Hoạt động xử lý món**: chữ trong ô "Hoàn tác" bị đè lên nhãn mũi tên, đã vẽ lại.
- **Tuần tự thanh toán**: thêm điều kiện "có ít nhất một dòng Đã phục vụ" và "phương thức hợp lệ".
- **Kiến trúc**: thêm ghi chú màn hình khách lấy trạng thái định kỳ, không dùng SignalR.
- Các file sơ đồ được gom về `docs/so-do`, đặt tên theo số thứ tự, sửa tên file sai chính tả.

## Nghiệp vụ

- **Trang cũ vào lượt khách mới.** Quy tắc giữa kỳ "PageSessionId = null và bàn đang phục vụ thì cho vào phiên" có kẽ hở: trang mở lúc bàn trống
  của lượt trước vẫn gửi được vào phiên của khách sau. Thêm `DiningTable.TurnVersion` (tăng khi đóng/hủy phiên) và `PageTurn` trên trang để chặn.
- **Hủy phiên "chưa có dòng món"**: điều kiện này không xảy ra vì phiên chỉ tạo cùng đơn đầu tiên. Bỏ khỏi đặc tả.
- **Đặc tả thanh toán** thiếu hai điều kiện so với tài liệu nghiệp vụ: có ít nhất một dòng Đã phục vụ, phương thức thanh toán hợp lệ. Đã bổ sung.
- **Món bán chạy**: chốt nhóm theo món gốc (`MenuItemId`).
- **Báo sự cố**: giữa kỳ ghi chỉ áp dụng cho Đang chế biến và Sẵn sàng. Bản cuối cho báo cả ở Chờ chế biến (hết nguyên liệu trước khi làm),
  và chặn luôn thao tác Bắt đầu làm khi còn sự cố.
- **Quét QR khi bàn đã có phiên**: cấp quyền xem phiên ngay khi quét, để người ngồi cùng bàn xem được món chung như mục 4 tài liệu nghiệp vụ.
- Bổ sung mục "Quy tắc bổ sung" vào `nghiep-vu.md`: người ngồi cùng bàn, số lượt của bàn, mất cookie, ba tình trạng món, phiên bản thanh toán, khi nào được đổi QR, khóa tài khoản, cách tính món bán chạy, cảnh báo chờ lâu.
- Thêm ảnh cho 18 món mẫu.
