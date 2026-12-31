# Khi đường truyền có sự cố

HOST chỉ chạy đúng vào ngày đẹp trời thì mới xong một nửa. Studio cố ý làm hỏng đường truyền được, để bạn thấy
chuyện gì xảy ra trước khi nó xảy ra trong nhà máy. Mẫu **Khi đường truyền có sự cố** có sẵn ba tình huống,
kèm hướng dẫn.

![Mặt bằng sau khi một bản tin bị giữ lại](faults.png)

## Các bước gây lỗi

Chúng nằm ở trang **Các bước**, mục **Gây lỗi**. Đặt bước này trước bản tin cần làm hỏng.

| Bước | Tác dụng | Đầu bên kia thấy gì |
| --- | --- | --- |
| **Không trả lời** | Giữ lại một câu trả lời | Chờ hết T3, và không biết việc đã được làm hay chưa |
| **Trả lời muộn** | Gửi câu trả lời sau vài giây | Nếu lâu hơn T3 thì bên hỏi đã thôi chờ |
| **Làm hỏng nội dung** | Làm hỏng nội dung bản tin | S9F7: không đọc được |
| **Dừng giữa bản tin** | Chỉ gửi nửa bản tin | Chờ hết T8 rồi ngắt kết nối |
| **Cắt cáp** | Cắt cáp | Biết ngay, hoặc chỉ biết khi Linktest hay T3 báo |

Ô **Bản tin** cho biết bước này nhắm vào bản tin nào, ví dụ S2F42. Để trống thì là bản tin kế tiếp.

Lỗi do kịch bản cố ý gây ra có một dấu đỏ trên mặt bằng và một dòng riêng trong trace, nên không ai nhầm nó
với lỗi của phần mềm.

## HOST nên làm gì?

- **Không có trả lời không phải là từ chối.** Máy có thể đã nhận lệnh và đang chạy. Hãy hỏi máy bằng **Đọc
  trạng thái** trước khi gửi lại START, nếu không máy có thể chạy thêm một lô.
- **S9F7 nghĩa là máy chưa làm gì cả.** Máy không đọc được bản tin. Gửi lại đúng lệnh đó là được.
- **Sau khi đứt cáp thì phải hỏi lại.** Những gì xảy ra trong lúc đó đã qua rồi, event của nó không tới lần
  nữa, trừ khi máy có lưu lại để gửi sau. Hãy kết nối, **Thiết lập giao tiếp**, rồi đọc tình trạng hiện tại.
- **Chỗ nào chờ thì cũng cần một lối ra.** Bước nào phải chờ đều có cổng **Hết giờ**. Nếu cổng này không nối
  đi đâu, Studio báo [SGS2003](errors.md#sgs2003).

## Các timer

| Timer | Dùng để làm gì | Trong nhà máy thường là |
| --- | --- | --- |
| T3 | Chờ câu trả lời trong bao lâu | 45 giây |
| T5 | Nghỉ giữa hai lần thử kết nối | 10 giây |
| T6 | Chờ câu trả lời cho bản tin điều khiển, ví dụ Select | 5 giây |
| T7 | Kết nối mà chưa Select thì được giữ bao lâu | 10 giây |
| T8 | Quãng ngắt dài nhất bên trong một bản tin | 5 giây |

Các timer thuộc về link: chọn link để sửa.
