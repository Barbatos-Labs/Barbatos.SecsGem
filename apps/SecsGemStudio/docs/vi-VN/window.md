# Cửa sổ Studio

![Cửa sổ Studio: project ở bên trái, mặt bằng và kịch bản ở giữa, chi tiết ở bên phải, trace ở dưới](window.png)

## Cái gì nằm ở đâu?

| Ở đâu | Có gì |
| --- | --- |
| Trên cùng | Mở và lưu, hoàn tác, **Chạy**, tốc độ, xem theo khách hàng nào, ngôn ngữ, và trợ giúp sau nút **?** |
| Bên trái | **Project**: các kịch bản, máy và link. **Các bước**: những gì ghép thành kịch bản. **Bản tin**: đủ 514 bản tin của các tiêu chuẩn |
| Ở giữa, phía trên | Mặt bằng: nhà máy nhìn từ trên xuống, có các bản tin đang chạy |
| Ở giữa, phía dưới | **Kịch bản**: bản vẽ. **Máy**: máy có những gì. **Khách hàng**: mỗi khách khác nhau ở đâu |
| Bên phải | **Chi tiết** của thứ đang chọn, với mọi chỗ sửa được |
| Dưới cùng | **Trace**: những gì đã xảy ra. **Vấn đề**: project đang sai chỗ nào. **AI agent**: ai đang kết nối và đã làm gì |

Chọn một thứ ở nơi này thì nó cũng được chọn ở mọi nơi khác: bản tin trên mặt bằng, dòng của nó trong trace,
và bước đã gửi nó.

## Phím tắt

| Phím | Tác dụng |
| --- | --- |
| F1 | Tài liệu này |
| F5 | Chạy kịch bản đang hiện |
| F6 | Dừng đồng hồ, rồi cho chạy tiếp |
| F10 | Một bước |
| Shift+F5 | Kết thúc lần chạy |
| Ctrl+S, Ctrl+Shift+S | Lưu, lưu sang chỗ khác |
| Ctrl+Z, Ctrl+Y | Hoàn tác, làm lại |
| Space trong bản vẽ | Tìm một bước theo tên hoặc theo bản tin |
| Delete, Ctrl+A, Ctrl+C, Ctrl+V | Xóa, chọn hết, chép và dán các bước |
| Ctrl+G, Ctrl+Shift+G | Tạo khung quanh các bước đang chọn, bỏ khung |
| F | Hiện cả kịch bản |
| Home trên mặt bằng | Hiện cả mặt bằng |

## Mặt bằng

Lăn chuột để phóng to, thu nhỏ. Kéo chuột giữa để di chuyển, kéo chuột phải để nghiêng. Bấm đúp vào một máy để
tới gần nó. Kéo một máy để đặt sang chỗ khác.

Đèn của máy cho biết máy đang thế nào, bằng cả màu lẫn hình:

| Đèn | Ý nghĩa |
| --- | --- |
| xám | chưa kết nối |
| vàng | đã nối, chưa giao tiếp |
| trắng | off-line |
| xanh dương | on-line, người đứng máy đang điều khiển |
| xanh lá | on-line, HOST đang điều khiển |
| đỏ | đang có alarm |

Những gì bạn thấy là một lần chiếu lại: bản tin nào cũng chạy đủ chậm để nhìn kịp, dù thật ra nhanh tới đâu.
Nút có hình mũi tên chiếu lại cả lần chạy, từng bản tin một. **Bám theo bản tin** giữ cho bản tin đang chạy
luôn trong tầm nhìn.

## Trace

- **Điều khiển HSMS** ẩn hoặc hiện những bản tin chỉ dùng để giữ link, như Select và Linktest.
- **Các bước** cho thấy thêm mỗi bước bắt đầu và kết thúc lúc nào.
- **Cuộn theo** luôn hiện dòng mới nhất.
- **Tìm** giúp tìm một máy, một bản tin hoặc một chữ.

Thời gian là của đồng hồ mô phỏng. Với tốc độ 20×, một phút trôi qua trong ba giây, và các timer của giao thức
cũng nhanh theo như vậy.

## Lưu và mở

Một project là một thư mục: mỗi máy, mỗi kịch bản, mỗi khách hàng là một tệp riêng. Đưa vào Git thì ai cũng
thấy ai đã sửa gì. Nếu có người đã sửa một tệp sau khi bạn mở project, Studio cho biết là tệp nào trước khi
ghi đè lên.
