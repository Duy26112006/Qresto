# Kiểm thử

## 1. Kiểm thử tự động (`tests/Qresto.Tests`)

Chạy: `dotnet test` ở thư mục gốc repo. Mỗi test tạo một file SQLite tạm riêng, nên mở được nhiều kết nối cùng lúc
để giả lập hai điện thoại hoặc hai nhân viên thao tác đồng thời.

| File | Test | Kiểm tra quy tắc |
| --- | --- | --- |
| PhienTests | QuetQr_KhongTaoPhien | Quét QR chưa tạo phiên |
| | QrSai_BaoLoi | QR không hợp lệ |
| | BanNgungSuDung_KhongMoDuocThucDon | Bàn ngừng dùng không nhận khách |
| GuiDonTests | GuiDonDauTien_TaoPhienVaDon_DongChoXacNhan | Đơn đầu tiên tạo phiên, dòng Chờ xác nhận, lưu giá |
| | GoiBoSung_TaoDonMoiTrongCungPhien | Gọi bổ sung tạo đơn mới cùng phiên |
| | HaiDienThoaiGuiGanNhuCungLuc_MotPhienHaiDon | Hai máy gửi đồng thời: 1 phiên, 2 đơn; gửi lại cùng mã không tạo đơn thứ ba |
| | CungMaGuiNhungKhacNoiDung_TuChoi | Cùng mã khác nội dung |
| | SoLuongNgoaiKhoang_InvalidInput (0, 51) | Số lượng 1..50 |
| | GhiChuQua300KyTu_InvalidInput | Ghi chú <= 300 |
| | MonVuaHet_KhongLuuGi | Món hết: không lưu đơn, không có phiên rỗng |
| | GiaVuaDoi_BaoKhach_GuiLaiVoiGiaMoiThiLuuGiaMoi | Đổi giá |
| | SuaGiaThucDon_KhongDoiGiaDonCu | Giá đã lưu không đổi |
| | DienThoaiThuHai_MoTrangLucBanTrong_VanVaoDuocPhienDangPhucVu | Máy thứ hai vào chung phiên |
| XuLyMonTests | LuongChinh_XacNhan_CheBien_SanSang_DaPhucVu | Luồng trạng thái chính |
| | TrongMotDon_MonNayXacNhan_MonKiaTuChoi | Xử lý theo từng dòng |
| | TuChoiKhongCoLyDo_BaoLoi | Bắt buộc lý do |
| | BepKhongDuocXacNhanMon, BepKhongDuocXacNhanGiaoMon | Phân quyền ở server |
| | VersionCu_BaoDaBiNguoiKhacCapNhat | Kiểm tra phiên bản dòng |
| | KhachYeuCauHuyMonCuaNguoiKhac_BiTuChoi_VanXemDuocDanhSachChung | Hủy món người khác |
| | YeuCauHuyChoDuyet_ChanXacNhan_DuyetThiThanhDaHuy | Yêu cầu hủy chặn xác nhận |
| | KhongDuyetHuy_MonTiepTucXuLy | Không duyệt hủy |
| | KhachKhongDuocYeuCauHuyKhiMonDaCheBien | Điều kiện yêu cầu hủy |
| | MonDangCheBien_PhucVuKhongDuocHuy_QuanLyDuocHuy | Hủy ngoại lệ chỉ quản lý |
| | MonDaPhucVu_KhongHuyDuoc | Món đã giao không hủy |
| | BepBamNhamSanSang_HoanTacVeDangCheBien | Hoàn tác, giữ giờ xác nhận, có lịch sử |
| | SuCo_ChanSanSang_GiaiQuyetXongThiLamTiep | Sự cố là cờ, chặn chuyển trạng thái |
| | GoiHoTro_KhongTaoTrungKhiYeuCauTruocConMo | Hỗ trợ không trùng loại |
| ThanhToanTests | TamTinh_ChiCongDongDaXacNhan | Cách tính tạm tính |
| | BatDauThanhToanKhiConMonChuaGiao_KhoaGoiThem_ChuaChoThuTien | Khóa gọi thêm, báo lý do, chưa cho thu |
| | KhachYeuCauThanhToan_ChoGoiThemThiNhanVienMoLai | Mở lại phục vụ |
| | TongTienHoacPhienBanThayDoi_KhongChoXacNhan | PaymentVersion |
| | HaiNhanVienCungXacNhan_ChiMotHoaDon | Chốt trùng |
| | SauKhiDongPhien_TrangCuKhongGuiDuoc_QuetLaiThiTaoPhienMoi | Trang cũ không vào lượt mới, bàn dùng lại được |
| | HuyPhienKhongThuTien_ChiKhiMoiMonDaHuyHoacTuChoi | Hủy phiên không thu tiền |
| | KhongDuocThuTienKhiChuaCoMonDaPhucVu | Ít nhất một dòng Đã phục vụ |
| | DoanhThu_KhopHoaDon_SuaGiaSauKhongDoiHoaDon | Doanh thu, món bán chạy |

## 2. Kiểm thử thủ công trước khi bàn giao

Chuẩn bị: một điện thoại (hoặc Chrome chế độ thiết bị di động) cho khách, một trình duyệt đăng nhập `phucvu1`,
một trình duyệt ẩn danh đăng nhập `bep1`. Thử trong cùng Wi-Fi, QR trỏ tới IP máy chạy web.

| # | Thao tác | Kết quả phải đạt | Đạt |
| --- | --- | --- | --- |
| 1 | Cuộn xuống giữa thực đơn, thêm cùng một món hai lần, mở rồi đóng giỏ | Thẻ món hiện − 2 +, giỏ đúng món, đóng giỏ không nhảy lên đầu trang. Chưa gửi thì phục vụ chưa thấy món | |
| 2 | Hai điện thoại gửi đơn đầu tiên gần như cùng lúc | Một phiên, hai đơn. Gửi lại cùng mã không tạo đơn thứ ba | |
| 3 | Khách B thử yêu cầu hủy món của khách A | Không có nút hủy trên món của A; gọi API trực tiếp bị từ chối; vẫn xem được danh sách chung | |
| 4 | Phục vụ bắt đầu thanh toán khi còn món chưa giao | Bàn Chờ thanh toán, khách không gửi thêm được, màn hình tính tiền báo lý do, không có nút xác nhận | |
| 5 | Hai nhân viên cùng bấm xác nhận thu tiền sau khi giao đủ món | Chỉ một hóa đơn, tổng đúng, phiên Đã đóng | |
| 6 | Quét lại QR sau khi phiên kết thúc | Khách mới gửi đơn đầu tiên tạo phiên mới. Trang cũ báo lượt đã kết thúc, không gửi được | |
| 7 | Bếp báo Tạm hết một món khi khách đang để món đó trong giỏ | Thẻ món đổi "Tạm hết"; gửi đơn báo món vừa hết | |
| 8 | Quản lý đổi giá món khi khách đang để món đó trong giỏ | Gửi đơn báo giá đổi, giỏ cập nhật giá mới, gửi lại thành công | |
| 9 | Tắt Wi-Fi điện thoại rồi bấm Gửi đơn, bật lại rồi gửi lại | Lần đầu báo mất kết nối, giỏ còn nguyên; lần sau chỉ tạo một đơn | |
| 10 | Bếp bấm Xong nhầm rồi hoàn tác | Món về Đang chế biến, lịch sử có lý do | |
| 11 | Bếp báo sự cố, phục vụ giải quyết | Món có viền cam, không báo xong được tới khi giải quyết | |
| 12 | Khóa tài khoản `phucvu2` khi đang đăng nhập | Khoảng 1 phút sau bị đăng xuất, không đăng nhập lại được | |
