# SecsGemStudio là gì?

SecsGemStudio dựng một nhà máy ngay trên máy tính của bạn: một bên là HOST (MES), bên kia là các máy, ở giữa
là các bản tin SECS/GEM. Bạn vẽ những gì cần xảy ra, cho chạy, rồi đọc từng bản tin đã đi trên đường truyền.
Giao thức là thật, chỉ có sợi cáp nằm trong bộ nhớ, nên không bản tin nào ra khỏi máy tính này nếu bạn chưa
cho phép.

![Cửa sổ Studio, với một kịch bản vừa chạy đạt](run.png)

## Dùng để làm gì?

- Cho khách hàng hoặc đồng nghiệp thấy HOST và máy nói chuyện với nhau thế nào.
- Thử kịch bản khi máy chưa về, hoặc khi chưa ai được phép đụng vào máy.
- Xem cả dây chuyền làm việc với nhiều lô, hàng giờ sản xuất chỉ mất vài phút.
- Xem HOST làm gì khi câu trả lời tới muộn, bị hỏng hoặc không bao giờ tới.
- Kiểm tra trên build server rằng mọi kịch bản vẫn chạy đạt.

## Bắt đầu từ đâu?

| Bạn muốn | Trang |
| --- | --- |
| Cài lên một máy tính | [Cài đặt, cập nhật, gỡ bỏ](install.md) |
| Xem Studio chạy, trong mười phút | [Mười phút đầu tiên](first-lot.md) |
| Biết cái gì nằm ở đâu, và các phím tắt | [Cửa sổ Studio](window.md) |
| Tự vẽ một kịch bản từ đầu | [Tự vẽ một kịch bản](draw.md) |
| Khai báo máy có gì: biến, event, alarm | [Khai báo một máy](machine.md) |
| Cho cả dây chuyền chạy, hết lô này tới lô khác | [Dây chuyền chạy hết lô này tới lô khác](line.md) |
| Xem chuyện gì xảy ra khi đường truyền hỏng | [Khi đường truyền có sự cố](faults.md) |
| Quản lý điểm khác nhau giữa các khách hàng | [Khách hàng và gói](customers.md) |
| Làm việc với máy thật | [Máy thật](real-machines.md) |
| Chạy mọi kịch bản mà không cần cửa sổ | [Trên build server](build-server.md) |
| Để AI agent vẽ và chạy | [AI agent](agent.md) |
| Biết một mã như SGS2003 nghĩa là gì | [Ý nghĩa các mã lỗi](errors.md) |
| Tra một từ của SECS/GEM | [Từ ngữ](words.md) |

## Nên biết

- Phím F1 mở tài liệu này. Tài liệu nằm sẵn trên máy tính của bạn, không cần mạng.
- Mọi thay đổi đều hoàn tác được bằng Ctrl+Z, kể cả thay đổi do AI agent làm.
- Mỗi ngày một lần, Studio hỏi GitHub xem đã có bản mới chưa, và không nói gì về bạn hay công việc của bạn. Việc
  này [tắt được](install.md#cập-nhật).
- Studio có tiếng Việt và tiếng Anh. Đổi ở danh sách phía trên bên phải, có hiệu lực ngay.
- Không có gì được gửi tới máy thật trước khi bạn bật **Máy thật** và đồng ý với từng địa chỉ.
